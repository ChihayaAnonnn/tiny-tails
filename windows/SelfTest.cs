using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

/// Logic tests use a scripted mouse. Only --screentest sends real desktop input.
static class SelfTest
{
    static readonly StringBuilder log = new StringBuilder(); static bool ok = true;
    static void Check(string n, bool b, object note = null) { log.AppendLine((b ? "PASS " : "FAIL ") + n + "  " + note); ok &= b; }
    static MouseSample At(double x, double y) => new MouseSample { p = new P2(x, y) };
    static HashSet<Act> Go(double secs, Follower f, Func<double, int, MouseSample> g) { var s = new HashSet<Act>(); for (int i = 0; i < (int)(secs * 60); i++) { f.step(1 / 60.0, g(i / 60.0, i)); s.Add(f.anim.act); } return s; }
    static Follower Fresh() { var f = new Follower { size = 0.72 }; f.jump(new P2(500, 500)); Go(1.5, f, (t, i) => At(500, 500)); return f; }
    static List<Act> Cues(double secs, Func<double, int, MouseSample> g) { var f = Fresh(); var l = new List<Act>(); for (int i = 0; i < (int)(secs * 60); i++) { f.step(1 / 60.0, g(i / 60.0, i)); if (f.cue is Act a) l.Add(a); } return l; }

    static void FrameTests()
    {
        var clock = new FrameClock();
        int draws = 0;
        for (int i = 0; i < 1000; i++) if (clock.Due(i / 1000.0, 60)) draws++;
        Check("60 Hz cap with frequent input", draws == 60, draws);
        Check("hidden skips rendering, wake draws immediately", !clock.Due(1, 0) && clock.Due(1.001, 60));
        Check("no catch-up burst after stall", clock.Due(4, 60) && !clock.Due(4.001, 60));
        var follower = Fresh();
        Check("quiet lowers refresh, input wakes it", FrameClock.Rate(follower, true, false, 144) == 15 && FrameClock.Rate(follower, false, false, 144) == 144);
        follower.anim.play(Act.sleep); follower.anim.seek(4);
        Check("sleep and fade rates", FrameClock.Rate(follower, true, false, 30) == 5 && FrameClock.Rate(follower, true, true, 30) == 30);
        foreach (int fps in FrameClock.Limits)
        {
            var pacer = new FrameClock();
            int frames = 0;
            for (int i = 0; i < 1000; i++) if (pacer.Due(i / 1000.0, fps)) frames++;
            Check($"desktop pacing at {fps} FPS", frames == fps, frames);
        }
        Check("switching active caps takes effect immediately", clock.Due(4.002, 30) && clock.Due(4.003, 120));
        int PreviewFrames(int hz, int limit, bool active, Act move)
        {
            var pacer = new FrameClock();
            return Enumerable.Range(0, hz).Count(i => pacer.PreviewDue((double)i / hz, active, move, limit));
        }
        Check("foreground preview follows display by default", PreviewFrames(165, 0, true, Act.idle) == 165);
        Check("preview limits on different displays", PreviewFrames(144, 120, true, Act.run) == 120 &&
            PreviewFrames(60, 144, true, Act.walk) == 60 && PreviewFrames(120, 30, true, Act.run) == 30);
        Check("background preview preserves lower limits", PreviewFrames(144, 0, false, Act.run) == 60 &&
            PreviewFrames(144, 144, false, Act.idle) == 30 && PreviewFrames(144, 30, false, Act.walk) == 30);

        var cache = new FrameCache();
        var style = Style.Builtins[0];
        RigFrame Frame(float x) { var p = Pose.Rest; p.head.x += x; return Rig.Build(p, style, 0, EyeMode.open, -1, 0); }
        bool Hit(float x) => cache.Reuse(Frame(x), style, 1, 0, 0);
        Check("reuse identical projected pose", !Hit(0) && Hit(0));
        Check("redraw significant movement", !Hit(3));
        var blink = Frame(3); blink.u.p1.w = 0;
        Check("blink invalidates cached face", !cache.Reuse(blink, style, 1, 0, 0));
        Check("eyes open again", !Hit(3));
        Check("invalidate for subpixel origin", !cache.Reuse(Frame(3), style, 1, .5f, 0));
        Check("invalidate for changed scale", !cache.Reuse(Frame(3), style, 2, .5f, 0));
        Check("invalidate for changed style", !cache.Reuse(Frame(3), Style.Builtins[1], 2, .5f, 0));
        bool Offset(float x)
        {
            var frame = Frame(0);
            frame.u.headC.x += x;
            return cache.Reuse(frame, style, 1, 0, 0);
        }
        Check("small movements accumulate against last displayed image", !Offset(0) && Offset(.12f) && !Offset(.24f));
        cache.Clear();
        Check("invalidate after effects", !Offset(.24f));

        // Sample the same sit cycle every run, independent of random blink timers.
        var sitting = new Animator(); sitting.play(Act.sit);
        int reused = 0;
        for (int tick = 0; tick < 150; tick++)
        {
            sitting.seek(tick / 15f);
            var f = Still.Build(sitting, style);
            if (cache.Reuse(f, style, .72f, 0, 0)) reused++;
        }
        Check("seated animation redraws and reuses frames", reused > 0 && reused < 150, reused + " of 150");
    }

    static unsafe void RigDrawTests()
    {
        var a = new Animator();
        bool Ink(Act move, float t)
        {
            a.play(move);
            a.seek(t);
            return Effects.Active(a);
        }
        Check("tap ink only uploads while the marks are visible",
            !Ink(Act.leftPaw, .06f) && Ink(Act.bothPaws, .2f) && !Ink(Act.rightPaw, .41f));
        Check("wait for the first sleep letter or star",
            !Ink(Act.sleep, 1) && Ink(Act.sleep, 1.21f) && !Ink(Act.fall, .8f) && Ink(Act.fall, .81f));
        a.toyShow = .5f;
        Check("a fading toy keeps its layer across actions", Effects.Active(a));

        const int w = 205, h = 189;
        const float scale = .85f, ox = -.43f, oy = .39f;
        var f = Rig.Build(Pose.Rest, Style.Builtins[0], -.6f, EyeMode.open, -1, 0);
        var bounds = Renderer.RigBounds(f, w, h, scale, ox, oy);
        Check("the pet viewport skips transparent margins and keeps derivative quads",
            bounds.Width > 0 && bounds.Height > 0 && bounds.Width * bounds.Height < w * h / 2 &&
            (bounds.Left | bounds.Top | bounds.Right | bounds.Bottom) % 2 == 0, bounds);
        Check("a clipped viewport stays on the canvas",
            Renderer.RigBounds(f, w, h, scale, 90, 0).Left == 0 &&
            Renderer.RigBounds(f, w, h, scale, 400, 0).IsEmpty);

        using var image = new Surface(w, h);
        var pixels = new ReadOnlySpan<int>((void*)image.bits, w * h);
        Renderer.Shared.Draw(f, image, scale, ox, oy);
        var original = pixels.ToArray();
        // Push the visible rig to the end of the 100-entry buffer. It must
        // produce the same edge samples even in the last mask word.
        var far = new Prim { a = new(-500, -500, 0, 1), b = new(-501, -501, 0, 1),
            sh = new(-500, -500, -501, -501) };
        f.prims.InsertRange(0, Enumerable.Repeat(far, 100 - f.prims.Count));
        Renderer.Shared.Draw(f, image, scale, ox, oy);
        Check("all four coverage mask words preserve the rendered pet",
            original.Any(p => p != 0) && pixels.SequenceEqual(original));
        Renderer.Shared.Draw(f, image, scale, 400, 0);
        Check("empty viewport clears the previous pet", !pixels.ContainsAnyExcept(0));
    }

    static void RigStrategyTests()
    {
        var desktop = new Animator();
        var studio = new Animator();
        foreach (var species in Enum.GetValues<Animal>())
        {
            desktop.Species = studio.Species = species;
            var strategy = RigRegistry.For(species);
            Check(species + " shares the registered strategy", ReferenceEquals(desktop.Strategy, strategy) &&
                ReferenceEquals(studio.Strategy, strategy));
            desktop.play(Act.run, true);
            desktop.seek(.17f);
            var pose = desktop.pose;
            studio.play(Act.sit, true);
            studio.seek(.62f);
            Check(species + " keeps desktop and preview motion independent",
                desktop.pose.Equals(pose) && desktop.t == .17f && desktop.act == Act.run);
        }

        var cat = new Animator();
        var fox = new Animator { Species = Animal.fox };
        cat.play(Act.run); fox.play(Act.run);
        cat.seek(.23f); fox.seek(.23f);
        var foxFrame = Still.Build(fox, Style.Builtins.Single(s => s.id == "fox"));
        Check("fox runs lower than the cat and keeps its pointed muzzle", fox.pose.head.z < cat.pose.head.z &&
            foxFrame.prims.Count(p => p.info.x == (int)Part.muzzle) == 1 &&
            Still.Build(cat, Style.Builtins[0]).prims.All(p => p.info.x != (int)Part.muzzle));

        var rabbit = new Animator { Species = Animal.bunny };
        rabbit.play(Act.sleep); rabbit.seek(.05f);
        Check("rabbit sleeps without the seated transition", rabbit.pose.earBack == 1 && rabbit.pose.chest.z == 16);
        rabbit.play(Act.wake); rabbit.seek(.05f);
        Check("rabbit wakes from its own loaf with ears folded", rabbit.pose.chest.z == 16 &&
            rabbit.pose.head.x == 21 && rabbit.pose.earBack == 1);
        rabbit.play(Act.walk);
        Check("rabbit starts a hop at takeoff", rabbit.phase == 0);
        rabbit.step(.03f);
        float phase = rabbit.phase;
        rabbit.play(Act.run);
        Check("rabbit preserves hop phase between gaits", phase > 0 && rabbit.phase == phase);
    }

    static void RigTests()
    {
        static Animator Sample(Style style, Act act, float time)
        {
            var a = new Animator { Species = style.animal, heading = -.68f, gait = 1 };
            a.play(act); a.seek(time);
            return a;
        }
        static bool Matches(V2 point, V4 joint) => M.hypot(point.x - joint.x, point.y - joint.y) < .001f;
        foreach (var s in Style.Builtins.Where(s => s.animal != Animal.picture))
        {
            var frame = Still.Build(Sample(s, Act.run, .28f), s);
            bool aligned = true;
            for (int i = 0; i < 2; i++)
            {
                var ear = frame.prims.Where(p => p.info.x == (int)Part.ear && p.info.w == (i == 0 ? 1 : -1)).ToArray();
                var guide = frame.bones[6 + i];
                aligned &= guide.Length == ear.Length + 2 && Matches(guide[1], ear[0].a) &&
                    ear.Select((part, j) => Matches(guide[j + 2], part.b)).All(match => match);
            }
            Check(s.name + " guides follow both ears", aligned);
            if (s.animal is Animal.bear or Animal.bunny)
                Check(s.name + " short tail guide ends on tail", Matches(frame.bones[4][^1],
                    frame.prims.Last(p => p.info.x == (int)(s.animal == Animal.bunny ? Part.white : Part.tail)).b));
        }
        var switched = Sample(Style.Builtins.Single(s => s.id == "frostbun"), Act.idle, 0);
        switched.Species = Animal.cat;
        switched.step(1f / 60);
        Check("first cat frame clears the rabbit pose", Math.Abs(switched.pose.hip.z - Pose.Rest.hip.z) < .01f);

        var dog = Style.Builtins.Single(s => s.id == "puppy");
        var bear = Style.Builtins.Single(s => s.id == "bear");
        var pup = Sample(dog, Act.idle, 0);
        var cub = Sample(bear, Act.idle, 0);
        Check("bear stands lower and wider than puppy", cub.pose.chest.z < pup.pose.chest.z && cub.pose.fl.y > pup.pose.fl.y);
        Check("dog bends wrists and hocks", Still.Build(pup, dog).bones.Take(4).All(leg => leg.Length >= 5));
        Check("bear has heel and toe joints", Still.Build(cub, bear).bones.Take(4).All(leg => leg.Length >= 5));
        Check("puppy sits on front paws while bear lifts them", Sample(dog, Act.sit, .6f).pose.fl.z < 6 &&
            Sample(bear, Act.sit, .6f).pose.fl.z > 18);
        var moving = Sample(dog, Act.run, .2f);
        moving.step(.03f);
        var previous = moving.pose;
        moving.Species = Animal.dog;
        Check("changing only the outfit keeps the gait", moving.pose.Equals(previous) && moving.phase > .2f);
        moving.Species = Animal.bear;
        var fresh = Sample(bear, Act.run, 0);
        fresh.time = moving.time;
        moving.step(.016f); fresh.step(.016f);
        Check("switching mid-gallop resets limb velocity and keeps the action",
            moving.act == Act.run && moving.pose.fl.Equals(fresh.pose.fl) && moving.pose.hip.Equals(fresh.pose.hip));

        foreach (var (id, original) in new[] { ("voltpaw", "midnight"), ("duskclaw", "midnight"),
            ("emberfox", "fox"), ("frostbun", "bunny"), ("bouldor", "bear"), ("novahound", "puppy") })
        {
            var hero = Style.Builtins.Single(s => s.id == id);
            var pet = Style.Builtins.Single(s => s.id == original);
            bool matched = hero.animal == pet.animal;
            foreach (Act act in Enum.GetValues<Act>())
            {
                var normal = Still.Build(Sample(pet, act, .19f), pet);
                var dressed = Still.Build(Sample(hero, act, .19f), hero);
                // The signature strike moves joints but keeps the host skeleton.
                matched &= dressed.prims.Count <= 100 && dressed.bones.Select(b => b.Length)
                    .SequenceEqual(normal.bones.Select(b => b.Length));
                bool same = dressed.bones.Take(4).SelectMany(b => b).SequenceEqual(normal.bones.Take(4).SelectMany(b => b));
                matched &= act == Act.bothPaws ? !same : same;
            }
            Check(hero.name + " uses " + pet.name + " limbs across all actions", matched);
        }
    }

    static void WindowMotionTests()
    {
        var rect = new Native.RECT { l = -960, t = -90, r = -360, b = 450 };
        var moved = rect; moved.l += 15; moved.r += 15;
        var resized = moved; resized.b += 5;
        Check("window tracking rejects stationary frames and resizing",
            WindowTracker.IsTranslation(rect, moved) && !WindowTracker.IsTranslation(rect, resized) &&
            !WindowTracker.IsTranslation(rect, rect));
        Check("window bounds use the pet scale on negative monitors",
            WindowSample.FromPixels(1, rect, 1.5) == new WindowSample(1, -640, -300, -240, 60));

        var area = new WorkArea(0, 0, 1600, 900);
        var impacts = new Dictionary<Animal, double>();
        foreach (var animal in Enum.GetValues<Animal>().Where(a => a != Animal.picture))
        foreach (int hz in new[] { 30, 60, 180 })
        foreach (int side in new[] { 1, -1 })
        {
            var style = Style.Builtins.First(s => s.animal == animal).Copy();
            style.outlineWidth = side > 0 ? .65f : 1.35f;
            double dt = 1.0 / hz, k = side > 0 ? .72 : 1.25;
            var pet = new AutonomousController(new P2(800 - side * 440, 220)) { size = k, outlineWidth = style.outlineWidth };
            pet.anim.Species = animal;
            var profile = pet.anim.Strategy.Window;
            double worst = 0, braking = 0, first = 0, slide = 0, separation = 100;
            int frames = 0, planted = 0;
            float push = 0, pull = 0;
            bool reversed = false;
            var neutral = Braced(animal, 0, 0);
            V2? last = null;
            for (int i = 0; i < 3 * hz; i++)
            {
                double t = i * dt;
                double x = 800 + side * (Math.Min(t, 1.5) - Math.Max(0, t - 1.75)) * 128 * k;
                var window = new WindowSample(1, x - 180, 200 + 18 * t, x + 180, 600 + 18 * t);
                pet.step(dt, window, area);
                if (pet.anim.brace is not WindowPose p || p.Grip < .999f) continue;
                if (++frames == 1) first = t;
                double edge = side > 0 ? window.Left : window.Right;
                var frame = Still.Build(pet.anim, style);
                float radius = frame.prims.First(x => x.info.x == (int)Part.paw).b.w;
                separation = Math.Min(separation, Math.Abs(frame.Paw(Act.leftPaw).y - frame.Paw(Act.rightPaw).y));
                foreach (var paw in new[] { Act.leftPaw, Act.rightPaw })
                {
                    double toe = frame.Paw(paw).x - Rig.OriginX;
                    double gap = (edge - pet.pos.x) * side / k - (toe * side + radius + frame.u.p1.y);
                    worst = Math.Max(worst, Math.Abs(gap));
                }
                // The rabbit rolls its long toes as it bends. Measure its pad.
                var foot = animal == Animal.bunny ? frame.bones[2][^2] : frame.bones[2][^1];
                foot.x += (float)(pet.pos.x / k);
                bool support = pet.anim.phase > .03 && pet.anim.phase < profile.Stance - .03 && t > .9 && t < 1.45;
                if (support && last is V2 prev) { planted++; slide = Math.Max(slide, Math.Abs(foot.x - prev.x)); }
                last = support ? foot : null;
                // Compare to this species' neutral brace. An upright bear's
                // head is further back than a cat's even at the same load.
                var pose = pet.anim.pose;
                if (t > 1.25 && t < 1.5 && p.Load > .5)
                    push = Math.Min(pose.head.x - neutral.head.x, pose.chest.x - neutral.chest.x);
                if (t > 2.5 && p.Load < -.5)
                    pull = Math.Min(neutral.head.x - pose.head.x, neutral.chest.x - pose.chest.x);
                if (t > 1.48 && t < 1.7) braking = Math.Max(braking, p.Impact);
                if (t > 2.2) reversed |= M.cos(pet.anim.heading) * side > .9 && pet.anim.gait < 0;
            }
            string label = $"{animal} side {side} at {hz} Hz";
            Check("both front paws stay on the moving edge " + label,
                frames > 2 * hz && first > .1 && worst < .05 && separation >= 2 * profile.Spread - .1,
                $"first {first:F3}s, {frames} frames, gap {worst:F4}, separation {separation:F1}");
            Check("hind foot stays planted " + label, planted > 1 && slide < .28, $"{planted} samples, slip {slide:F3}");
            Check("brakes and pulls backwards on the same side " + label,
                push > 2.5 && pull > 3 && reversed && braking > .04,
                $"lean +{push:F2}/-{pull:F2}, impact {braking:F3}");
            if (hz == 60 && side == 1) impacts[animal] = braking;
            for (int i = 0; i < hz; i++) pet.step(dt, null, area);
            Check("lets go and settles after release " + label, pet.anim.brace == null &&
                pet.anim.act == Act.idle && pet.anim.pose.fl.z < 7);
        }
        Check("the bear carries more momentum into a stop than the cat and fox",
            impacts[Animal.bear] > 1.2 * impacts[Animal.cat] && impacts[Animal.cat] > impacts[Animal.fox]);

        // Inspect the actual rig strategies at the same effort, independent of
        // approach distance and the animation phase at first contact.
        Pose Braced(Animal animal, float phase, float load)
        {
            var rig = RigRegistry.For(animal);
            var p = rig.Rest(0);
            rig.Brace(ref p, phase, new WindowPose(48, 32, load, 0, 1, 1, WindowEdge.Left));
            rig.FinishPose(ref p, Act.walk, 0);
            return p;
        }
        var hop = Braced(Animal.bunny, .73f, .8f);
        var coil = Braced(Animal.bunny, .23f, .8f);
        Check("rabbit kicks with both feet and folds its ears", hop.hl.z == hop.hr.z && hop.hl.z > 16 &&
            coil.hl.z == 5 && coil.hr.z == 5 && hop.hip.z > coil.hip.z + 12 && hop.earBack > coil.earBack);
        var fox = Braced(Animal.fox, .25f, .8f);
        Check("fox crouches and counterbalances with its brush",
            fox.chest.z < 32 && fox.hip.y * fox.tailSide < 0 &&
            Braced(Animal.fox, .25f, -.8f).tailUp > fox.tailUp + .5f);
        var dog = Braced(Animal.dog, .25f, .8f);
        Check("dog drives with alternating high steps and sits back to pull",
            dog.hr.z > dog.hl.z + 9 && dog.mouth > .4f && dog.hip.z > Braced(Animal.dog, .25f, -.8f).hip.z + 5);
        var bear = Braced(Animal.bear, .09f, .8f);
        Check("bear transfers weight with both feet grounded and a broad stance",
            bear.hl.z == 6 && bear.hr.z == 6 && bear.hl.y - bear.hr.y > 24);

        var diagonal = new AutonomousController(new P2(442, 400));
        bool stable = true;
        for (int i = 0; i < 120; i++)
        {
            double x = 500 + i * 2, y = 280 - i * 2 + (i % 2 == 0 ? .5 : -.5);
            diagonal.step(1.0 / 60, new WindowSample(1, x, y, x + 400, y + 460), area);
            if (i > 50) stable &= diagonal.anim.brace is { Load: > .4f } && diagonal.anim.gait > 0;
        }
        Check("diagonal movement keeps the same stride direction", stable);
        var still = new WindowSample(2, 500, 220, 950, 560);
        var runner = new AutonomousController(new P2(378, 220));
        for (int i = 0; i < 60; i++) runner.step(1.0 / 60, still, area);
        runner.step(1.0 / 60, null, area);
        runner.step(1.0 / 60, still, area);
        bool freshContact = runner.anim.brace == null;
        for (int i = 0; i < 17; i++) runner.step(1.0 / 60, still, area);
        Check("a second drag interrupts release on the same window", freshContact && runner.anim.brace is { Grip: 1 });
        var before = runner.pos;
        bool attached = runner.anim.brace.HasValue;
        runner.step(.016, new WindowSample(2, 880, 220, 1330, 560), area);
        Check("a snapped window breaks contact without teleporting", attached && runner.anim.brace == null &&
            Math.Abs(runner.pos.x - before.x) < 20);
        runner.Rescale(2.0 / 3);
        Check("DPI change preserves physical position", Math.Abs(runner.pos.x * 1.5 - before.x) < .1);
        foreach (var style in Style.Builtins.Where(s => s.hero != Power.none))
        {
            runner.anim.Species = style.animal;
            runner.step(1.0 / 60, still, area);
            bool reset = runner.anim.brace == null;
            for (int i = 0; i < 60; i++) runner.step(1.0 / 60, still, area);
            var frame = Still.Build(runner.anim, style);
            Check($"switching to {style.id} regrips the same window with a cape", reset &&
                runner.anim.brace is { Grip: 1 } && frame.cape != null && frame.prims.Count <= 100, frame.prims.Count);
        }
        runner.anim.Species = Animal.picture;
        bool walked = false;
        for (int i = 0; i < 360; i++)
        {
            runner.step(1.0 / 60, still, area);
            walked |= runner.anim.act == Act.walk;
        }
        Check("stickers roam without gripping windows", walked && runner.anim.brace == null);
        VerticalWindowTests();
    }

    static void VerticalWindowTests()
    {
        var area = new WorkArea(0, 0, 1600, 960);
        foreach (var animal in Enum.GetValues<Animal>().Where(a => a != Animal.picture))
        foreach (var edge in new[] { WindowEdge.Top, WindowEdge.Bottom })
        foreach (int hz in new[] { 30, 60, 180 })
        {
            bool top = edge == WindowEdge.Top;
            var style = Style.Builtins.First(s => s.animal == animal && (s.hero != Power.none) == (hz == 60)).Copy();
            style.outlineWidth = hz == 30 ? .6f : 1.4f;
            int inward = top ? -1 : 1;
            double k = top ? .72 : 1.25, dt = 1.0 / hz;
            var pet = new AutonomousController(new P2(800, top ? 735 : 150)) { size = k, outlineWidth = style.outlineWidth };
            pet.anim.Species = animal;
            int held = 0, pushing = 0, pulling = 0;
            double gap = 0, brake = 0;
            bool stable = true;
            for (int i = 0; i < 3 * hz; i++)
            {
                double t = i * dt, x = 520 + 30 * k * t;
                double y = 330 + inward * (Math.Min(t, 1.4) - Math.Max(0, t - 1.7)) * 132 * k;
                var window = new WindowSample(1, x, y, x + 550, y + 290);
                pet.step(dt, window, area);
                if (pet.anim.brace is not WindowPose p || p.Grip < 1) continue;
                held++;
                var frame = Still.Build(pet.anim, style);
                stable &= p.Edge == edge && pet.anim.act == Act.drag && frame.prims.Count <= 100 &&
                    (top || frame.u.p3.x == 0) &&
                    Math.Abs(frame.Paw(Act.leftPaw).x - frame.Paw(Act.rightPaw).x) > 12;
                // Measure the outermost painted point of both palm and toe.
                double rim = ((top ? window.Top : window.Bottom) - pet.pos.y) * inward / k;
                foreach (var paw in frame.prims.Where(b => b.info.x == (int)Part.paw).Take(2))
                {
                    double Extent(V4 v) => (v.y - Rig.OriginY) * inward + v.w + frame.u.p1.y;
                    gap = Math.Max(gap, Math.Abs(rim - Math.Max(Extent(paw.a), Extent(paw.b))));
                }
                if (t > .9 && t < 1.4 && p.Load > .5) pushing++;
                if (t > 2.4 && p.Load < -.5) pulling++;
                if (t >= 1.4 && t < 1.65) brake = Math.Max(brake, p.Impact);
            }
            string label = $"{style.id} {edge} at {hz} Hz";
            Check("holds the horizontal edge " + label, stable && held > 2 * hz && gap < .05,
                $"{held} frames, gap {gap:F4}");
            Check("keeps dragging through braking and reversal " + label,
                pushing > hz / 3 && pulling > hz / 3 && brake > .04, brake);
            if (hz == 60)
            {
                // Compare local joints over a complete stride. Only the front paws
                // and the orientation of the whole rig adapt to the window.
                var pointer = new Animator { Species = animal, heading = pet.anim.heading };
                var grip = new Animator { Species = animal, heading = pet.anim.heading, brace = pet.anim.brace };
                pointer.play(Act.drag);
                grip.play(Act.drag);
                bool same = grip.brace.HasValue;
                for (int i = 0; i < hz; i++)
                {
                    pointer.gait = grip.gait = Animator.WalkGait(i * 3);
                    pointer.step((float)dt);
                    grip.step((float)dt);
                    var a = pointer.pose;
                    var b = grip.pose;
                    same &= pointer.phase == grip.phase && a.head.Equals(b.head) && a.chest.Equals(b.chest) &&
                        a.hip.Equals(b.hip) && a.hl.Equals(b.hl) && a.hr.Equals(b.hr);
                }
                Check("uses the pointer drag pose and cadence " + label, same);
            }
            for (int i = 0; i < hz; i++) pet.step(dt, null, area);
            Check("lowers both paws on release " + label, pet.anim.brace == null &&
                Math.Abs(pet.anim.pose.rollY) < .01 && pet.anim.pose.fl.z < 7 && pet.anim.pose.fr.z < 7);
        }

        var profile = RigRegistry.For(Animal.cat).Window;
        WindowEdge? Pick(WindowSample w, P2 feet, P2 drift = default) =>
            WindowAnchor.Choose(w, area, feet, 1, profile, drift)?.Edge;
        var wide = new WindowSample(1, 30, 400, 1580, 426);
        Check("wide short windows accept either horizontal edge",
            Pick(wide, new P2(450, 410)) == WindowEdge.Top && Pick(wide, new P2(450, 292)) == WindowEdge.Bottom);
        Check("rejects covered edges and falls back to a visible one",
            Pick(new WindowSample(1, 30, 60, 1580, 880), new P2(400, 500)) == null &&
            Pick(new WindowSample(1, 30, 260, 1580, 880), new P2(400, 800)) == WindowEdge.Bottom);
        var square = new WindowSample(1, 500, 280, 900, 680);
        var corner = new P2(540, 630);
        Check("initial drag intent breaks a tie near a corner",
            Pick(square, corner, new P2(0, 100)) == WindowEdge.Top &&
            Pick(square, corner, new P2(100, 0)) == WindowEdge.Left);
        var waiting = new AutonomousController(new P2(700, square.Bottom - WindowAnchor.Below - 1));
        var facing = new WindowAnchor(WindowEdge.Bottom, 0).Facing;
        waiting.anim.heading = facing;
        waiting.step(1.0 / 60, square, area);
        Check("a nearby overhead grip avoids a full turn", Math.Abs(waiting.anim.heading - facing) < .01);
        var traveller = new AutonomousController(new P2(800, 430));
        for (int i = 0; i < 60; i++) traveller.step(1.0 / 60, wide, area);
        for (int i = 1; i <= 60; i++)
            traveller.step(1.0 / 60, wide with { Left = 30 + i, Right = 1580 + i }, area);
        Check("sliding along a sill keeps the grip without adding vertical load",
            traveller.anim.brace is { Edge: WindowEdge.Top, Grip: 1, Load: 0 } && traveller.pos.x > 855);
        for (int i = 1; i <= 145; i++)
            traveller.step(1.0 / 60, new WindowSample(1, 90, 400 + 3 * i, 1640, 426 + 3 * i), area);
        Check("lets go before the ears run off screen", traveller.anim.brace == null && area.Contains(traveller.pos));
    }

    static void GaitTests()
    {
        foreach (int hz in new[] { 30, 60, 180 })
        {
            var dog = new Animator { Species = Animal.dog, gait = 2.7f };
            var bear = new Animator { Species = Animal.bear, gait = 2.7f };
            dog.play(Act.run); bear.play(Act.run);
            int jumps = 0;
            bool airborne = false, planted = true, lag = false;
            float left = 0, right = 0;
            for (int i = 0; i < hz * 2; i++)
            {
                dog.step(1f / hz); bear.step(1f / hz);
                var d = dog.pose; var b = bear.pose;
                bool up = Math.Min(Math.Min(d.fl.z, d.fr.z), Math.Min(d.hl.z, d.hr.z)) > 7;
                if (up && !airborne) jumps++;
                airborne = up;
                lag |= Math.Abs(d.earSwing - d.earBack) > .08f;
                planted &= Math.Min(Math.Min(b.fl.z, b.fr.z), Math.Min(b.hl.z, b.hr.z)) < 7;
                left = Math.Max(left, b.chest.y); right = Math.Min(right, b.chest.y);
            }
            Check($"dog gallops with trailing ears at {hz} Hz", jumps >= 4 && lag, jumps);
            Check($"bear shifts weight with a paw planted at {hz} Hz", planted && left > 2 && right < -2);
        }
    }

    static void FoxTests()
    {
        var style = Style.Builtins.Single(s => s.id == "fox");
        var hero = Style.Builtins.Single(s => s.id == "emberfox");
        var fox = new Animator { Species = Animal.fox, heading = 0, gait = 1 };
        Pose Sample(Act act, float time)
        {
            fox.play(act); fox.seek(time);
            return fox.pose;
        }
        var stand = Sample(Act.idle, 0);
        var frame = Still.Build(fox, style);
        Check("fox has a long back, articulated legs and flexible ear tips",
            stand.chest.x - stand.hip.x > 32 && frame.bones.Take(4).All(b => b.Length >= 5) && frame.bones[6].Length >= 5);
        var left = Sample(Act.walk, .22f);
        var right = Sample(Act.walk, .72f);
        Check("fox trots on alternating narrow diagonals", left.fl.z == 5 && left.hr.z == 5 && left.fr.z > 9 && left.hl.z > 9 &&
            right.fr.z == 5 && right.hl.z == 5 && right.fl.z > 9 && right.hr.z > 9 && left.fl.y < Pose.Rest.fl.y);
        var land = Sample(Act.run, .03f);
        var gather = Sample(Act.run, .4f);
        var reach = Sample(Act.run, .9f);
        Check("fox lands one forepaw first and gathers under its chest", land.fl.z == 5 && land.fr.z > 5 &&
            gather.fl.x - gather.hl.x < 16 && reach.fl.x - reach.hl.x > 58 && reach.head.z < stand.head.z - 9);
        float Arch(Pose p)
        {
            var spine = Rig.Build(p, style, 0, EyeMode.open, -1, 0).bones[5];
            return spine[1].y - .5f * (spine[0].y + spine[2].y);
        }
        Check("fox arches its waist during gathering", Arch(gather) > Arch(reach) + 1);
        Check("Emberfox shares the entire fox skeleton", Still.Build(fox, hero).bones.SelectMany(b => b)
            .SequenceEqual(Still.Build(fox, style).bones.SelectMany(b => b)));

        foreach (float heading in new[] { 0f, M.PI })
        {
            fox.heading = heading;
            var sleep = Sample(Act.sleep, 1);
            var awake = Sample(Act.wake, .05f);
            Check($"fox wakes with its tail on the visible side at heading {heading}", sleep.tailSide == awake.tailSide &&
                sleep.tailSideCurl == awake.tailSideCurl && sleep.tailSide * M.cos(heading) < 0);
        }
        var custom = style.Copy();
        custom.fluff = 3;
        foreach (float length in new[] { .4f, 1.3f })
        {
            custom.tail = length;
            var curled = Still.Build(fox, custom);
            var tail = curled.prims.Where(p => p.info.x == (int)Part.tail).ToArray();
            // Undo the camera tilt to check the lower edge of each joint.
            bool clear = tail.All(p => (p.b.y - Rig.OriginY) * .9075f + p.b.z * .42f >= p.b.w - .01f);
            Check($"fox brush clears the floor at length {length}", clear && tail.Max(p => p.b.w) > tail[0].a.w &&
                tail[^1].b.w < tail[0].a.w && curled.bones[4].Length == tail.Length + 2);
        }

        foreach (int hz in new[] { 30, 60, 180 })
        {
            var a = new Animator { Species = Animal.fox, heading = 0, gait = 2.7f };
            a.play(Act.run);
            int flights = 0;
            bool airborne = false;
            for (int i = 0; i < 2 * hz; i++)
            {
                a.step(1f / hz);
                var p = a.pose;
                bool up = Math.Min(Math.Min(p.fl.z, p.fr.z), Math.Min(p.hl.z, p.hr.z)) > 6;
                if (up && !airborne) flights++;
                airborne = up;
            }
            Check($"fox gallop has suspension at {hz} Hz", flights >= 4, flights);
            V2 Tip() => Still.Build(a, style).bones[4][^1];
            V2 StaticTip() => Rig.Build(a.pose, style, a.heading, a.eyes, -1, a.time).bones[4][^1];
            float Lag()
            {
                var actual = Tip();
                var rest = StaticTip();
                return M.hypot(actual.x - rest.x, actual.y - rest.y);
            }
            a.play(Act.idle); a.push = -1;
            for (int i = 0; i < hz / 6; i++) a.step(1f / hz);
            float braking = Tip().y - StaticTip().y;
            a.push = 0;
            for (int i = 0; i < hz / 3; i++) a.step(1f / hz);
            Check($"fox tail lags then rebounds when braking at {hz} Hz", braking < -2 && Tip().y > StaticTip().y, braking);
            a.play(Act.sit); a.seek(0);
            a.heading = -.45f;
            a.step(1f / hz);
            float lag = Lag();
            var tip = Tip();
            fox.step(.03f);
            Check($"fox brush trails a turn independently at {hz} Hz", lag > 3 && Tip().Equals(tip), lag);
            for (int i = 0; i < hz; i++) a.step(1f / hz);
            float settled = Lag();
            Check($"fox brush settles at {hz} Hz", settled < 1, settled);
            a.heading = 0; a.step(1f / hz); a.seek(0);
            Check($"seeking clears fox tail inertia at {hz} Hz", Lag() == 0);
        }
        fox.heading = M.PI - .01f; Sample(Act.sit, 0);
        fox.heading = -M.PI + .01f; fox.step(1f / 60);
        var turned = Still.Build(fox, style).bones[4][^1];
        var resting = Rig.Build(fox.pose, style, fox.heading, fox.eyes, -1, fox.time).bones[4][^1];
        Check("fox tail takes the short turn across the heading boundary", M.hypot(turned.x - resting.x, turned.y - resting.y) < 1);
        fox.Species = Animal.cat; fox.Species = Animal.fox;
        Check("switching back to fox clears tail velocities", Still.Build(fox, style).bones[4]
            .SequenceEqual(Rig.Build(fox.pose, style, fox.heading, fox.eyes, -1, fox.time).bones[4]));
    }

    static void CatTests()
    {
        var style = Style.Builtins[0];
        var cat = new Animator { heading = 0, gait = 1 };
        Pose Sample(Act act, float t)
        {
            cat.play(act); cat.seek(t);
            return cat.pose;
        }
        var walk = Sample(Act.walk, .1f);
        var frame = Still.Build(cat, style);
        Check("cat has articulated wrists and hocks", frame.bones.Take(4).All(leg => leg.Length == 5));
        Check("cat walks with three paws supporting the weight", walk.fl.z == 5 && walk.fr.z == 5 && walk.hl.z == 5 && walk.hr.z > 10);
        var gather = Sample(Act.run, .4f);
        var spine = Still.Build(cat, style).bones[5];
        var reach = Sample(Act.run, .9f);
        Check("cat arches then lengthens its spine in flight", spine[1].y > (spine[0].y + spine[2].y) / 2 + 4 &&
            reach.chest.x - reach.hip.x > gather.chest.x - gather.hip.x + 15 && reach.fl.x - reach.hl.x > 60);
        var left = Sample(Act.purr, .13f); var right = Sample(Act.purr, .39f);
        Check("cat kneads with alternate forepaws", left.fl.z > 12 && left.fr.z == 5 && right.fr.z > 12 && right.fl.z == 5 &&
            left.hl.Equals(right.hl) && left.hr.Equals(right.hr));
        foreach (int hz in new[] { 30, 60, 180 })
        {
            var a = new Animator { gait = 2.7f };
            a.play(Act.run);
            int flights = 0;
            bool airborne = false, front = false, rear = false;
            for (int i = 0; i < 2 * hz; i++)
            {
                a.step(1f / hz);
                float f = Math.Min(a.pose.fl.z, a.pose.fr.z), h = Math.Min(a.pose.hl.z, a.pose.hr.z);
                bool up = Math.Min(f, h) > 6;
                if (up && !airborne) flights++;
                airborne = up;
                front |= f < 5.5f && h > 8;
                rear |= h < 5.5f && f > 8;
            }
            Check($"cat alternates support and flight at {hz} Hz", flights >= 4 && front && rear, flights);
            a.play(Act.idle);
            for (int i = 0; i < hz; i++) a.step(1f / hz);
            Check($"cat lands softly after running at {hz} Hz", Math.Abs(a.pose.fl.z - 5) < .05f && Math.Abs(a.pose.hr.z - 5) < .05f);
        }
    }

    static void RabbitTests()
    {
        var bunny = Style.Builtins.First(x => x.animal == Animal.bunny);
        Pose AtPhase(Act act, float phase)
        {
            var a = new Animator { Species = Animal.bunny, gait = 1 };
            a.play(act); a.seek(phase);
            return a.pose;
        }
        var start = AtPhase(Act.run, .16f);
        var peak = AtPhase(Act.run, .48f);
        var land = AtPhase(Act.run, .79f);
        Check("rabbit pushes off with both hind feet", start.hl.z == 5 && start.hr.z == 5 && start.fl.z > 5);
        Check("rabbit clears the ground in pairs", peak.fl.z == peak.fr.z && peak.hl.z == peak.hr.z && peak.hl.z > 15 && peak.fl.z > 15);
        Check("rabbit lands forepaws first", land.fl.z == 5 && land.fr.z == 5 && land.hl.z > 5);
        Check("fast bounds are higher and longer", peak.hip.z > AtPhase(Act.walk, .48f).hip.z && peak.hl.x < AtPhase(Act.walk, .48f).hl.x);
        var rig = Rig.Build(peak, bunny, -.5f, EyeMode.open, -1, .48f);
        Check("rabbit has wrists, hocks and flexible ear tips", rig.bones.Count == 8 && rig.bones.All(b => b.Length >= 3) &&
            rig.bones.Take(4).All(b => b.Length == 5) && rig.bones[6].Length == 5 && rig.bones[7].Length == 5);
        var punch = AtPhase(Act.leftPaw, .04f); var tap = AtPhase(Act.rightPaw, .16f);
        Check("rabbit boxes with one paw while the other braces", punch.fl.z > 20 && punch.fr.z == 5 && tap.fr.x == 32 && tap.fl.x == 16);
        var stretch = AtPhase(Act.stretch, .4f); var wake = AtPhase(Act.wake, .4f);
        Check("rabbit stretches both hind feet on waking", stretch.hl.x < -25 && wake.hl.x == stretch.hl.x && wake.hr.x == stretch.hr.x);
        var happy = AtPhase(Act.purr, .25f);
        Check("happy rabbit kicks sideways during its hop", happy.lift > 10 && happy.hl.y > 14 && happy.fl.z == happy.fr.z);
        var flop = AtPhase(Act.fall, 1.2f);
        Check("rabbit flops on its side with ears tucked", Math.Abs(flop.rollX) > 1.5f && Math.Abs(flop.rollX) < 2 && flop.earBack == 1);
        var large = bunny.Copy();
        large.head = 1.25f; large.ears = 1.5f; large.hero = Power.quake;
        var tall = new Animator { Species = Animal.bunny };
        bool visible = true;
        foreach (var act in new[] { Act.sit, Act.loading, Act.leftPaw, Act.bothPaws, Act.meow })
        {
            tall.play(act);
            for (int i = 0; i < 12; i++)
            {
                tall.heading = i * M.PI / 6; tall.seek(.05f);
                var preview = Still.Build(tall, large);
                visible &= preview.earTop.y + preview.u.p1.y < Rig.CanvasH - 25;
            }
        }
        Check("large rabbit ears stay inside the preview during special moves", visible);
        foreach (int hz in new[] { 30, 60, 180 })
        {
            var f = new Follower { size = .72 };
            f.anim.Species = Animal.bunny; f.jump(new P2(500, 500));
            int jumps = 0; bool inAir = false;
            for (int i = 0; i < hz * 2; i++)
            {
                f.step(1.0 / hz, At(500 + 300.0 * i / hz, 500));
                var p = f.anim.pose;
                bool airborne = p.fl.z > 12 && p.hl.z > 12;
                if (airborne && !inAir) jumps++;
                inAir = airborne;
            }
            Check("rabbit bounds while following at " + hz + " Hz", jumps >= 4, jumps);
            Go(1.4, f, (t, i) => At(1100, 500));
            Check("rabbit settles on all feet at " + hz + " Hz", f.anim.act == Act.idle && Math.Abs(f.anim.pose.hl.z - 5) < .1 && Math.Abs(f.anim.pose.fl.z - 5) < .1);
            f.anim.Species = Animal.cat;
            Go(1.2, f, (t, i) => At(1100, 500));
            Check("switching back restores cat posture at " + hz + " Hz", Math.Abs(f.anim.pose.hip.z - Pose.Rest.hip.z) < .1);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetProp(IntPtr hwnd, string key);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern nint GetWindowDpiAwarenessContext(nint hwnd);
    [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(nint first, nint second);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string title);
    [DllImport("user32.dll")]
    static extern int GetRegisteredRawInputDevices([Out] Native.RAWDEVICE[] devices, ref int count, int size);

    static Native.RAWDEVICE[] RegisteredDevices()
    {
        int count = 0, size = Marshal.SizeOf<Native.RAWDEVICE>();
        if (GetRegisteredRawInputDevices(null, ref count, size) < 0) throw new InvalidOperationException("Cannot count raw input devices");
        var devices = new Native.RAWDEVICE[count];
        if (count > 0 && GetRegisteredRawInputDevices(devices, ref count, size) != count)
            throw new InvalidOperationException("Cannot read raw input devices");
        return devices;
    }

    static bool IsMouseWindow(nint target)
    {
        nint found = 0;
        while ((found = FindWindowEx(-3, found, "TinyTails.Overlay", null)) != 0)
            if (found == target) return true;
        return false;
    }

    // Exercise the actual window procedures with hidden HWNDs. No desktop input is injected.
    static void WindowTests()
    {
        using var layer = new Layer();
        using var ball = new Yarn.Ball();
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
            Check("overlay uses per-monitor DPI v2", PerMonitorV2(layer.Handle));
        var screen = PrimaryScreenBounds();
        Check("primary screen bounds use desktop pixels", screen == new Rectangle(0, 0,
            Native.GetSystemMetrics(0), Native.GetSystemMetrics(1)), screen);
        const int shared = 0x00200000 | 0x80000 | 0x8 | 0x80 | 0x08000000;
        int petStyle = GetWindowLong(layer.Handle, -20), ballStyle = GetWindowLong(ball.Handle, -20);
        Check("composition windows stay topmost without activation", (petStyle & shared) == shared && (ballStyle & shared) == shared);
        Check("only yarn accepts mouse hits", (petStyle & 0x20) != 0 && (ballStyle & 0x20) == 0);
        int grabs = 0, drops = 0;
        ball.grab = () => grabs++;
        ball.away = () => drops++;
        SendMessage(layer.Handle, 0x201, 0, 0);
        PostMessage(ball.Handle, 0x201, 0, 0);
        PostMessage(ball.Handle, 0x204, 0, 0);
        OverlayWindow.Pump();
        Check("left grabs and right dismisses just the yarn", grabs == 1 && drops == 1);
        Check("yarn clicks do not activate a window", SendMessage(ball.Handle, 0x21, 0, 0) == 3);
        ball.grab = () => throw new InvalidOperationException("test callback");
        PostMessage(ball.Handle, 0x201, 0, 0);
        bool caught = false;
        try { OverlayWindow.Pump(); }
        catch (InvalidOperationException e) when (e.Message == "test callback") { caught = true; }
        Check("callback errors return to the managed loop", caught);
        var hwnd = layer.Handle;
        layer.Dispose();
        layer.Dispose();
        Check("layer teardown releases the HWND exactly once", layer.Handle == 0 && !IsWindow(hwnd));

        Check("raw mouse packet matches the native layout", Marshal.SizeOf<Native.MOUSEPACKET>() == 32 + 2 * IntPtr.Size);
        using (var ears = new Ears())
        {
            var target = ears.Handle;
            Check("mouse sink has a message-only HWND", IsMouseWindow(target));
            var devices = RegisteredDevices().Where(d => d.target == target).ToArray();
            Check("mouse sink registers only background mouse input", devices.Length == 1 &&
                devices[0].page == 1 && devices[0].usage == 2 && devices[0].flags == 0x100);
            byte[] raw = new byte[24];
            raw[4] = 0x15; raw[5] = 4; raw[6] = 0x88; raw[7] = 0xff; // three presses and -120
            ears.Receive(MemoryMarshal.Read<Native.RAWMOUSE>(raw));
            ears.Receive(new Native.RAWMOUSE { buttons = 0x2A }); // releases
            ears.Receive(new Native.RAWMOUSE { buttons = 0x800, wheel = 30 });
            ears.Receive(default); // motion only
            Check("presses count once and motion counts as activity", ears.events == 4 &&
                ears.left == 1 && ears.right == 1 && ears.other == 1);
            Check("signed vertical and fractional horizontal wheel input", ears.scroll == -4.5);
            using var next = new Ears();
            ears.Dispose();
            Check("disposing an old sink preserves the new registration", !IsWindow(target) &&
                RegisteredDevices().Any(d => d.target == next.Handle && d.page == 1 && d.usage == 2));
        }
        Check("mouse registration removed on stop", !RegisteredDevices().Any(d => d.page == 1 && d.usage == 2));

        // End each session before the first visible frame. Its STA must register
        // and destroy the real composition and input windows on every restart.
        var overlay = new Overlay(new Model());
        using var ready = new ManualResetEventSlim();
        nint sink = 0;
        overlay.script = _ =>
        {
            sink = RegisteredDevices().Single(d => d.page == 1 && d.usage == 2).target;
            ready.Set();
            return null;
        };
        for (int i = 0; i < 3; i++)
        {
            ready.Reset();
            overlay.Start();
            bool started = ready.Wait(5000);
            overlay.Stop();
            Check($"overlay session {i + 1} releases mouse input", started && sink != 0 && !IsWindow(sink) &&
                overlay.failed == null && !RegisteredDevices().Any(d => d.page == 1 && d.usage == 2), overlay.failed);
        }

        var settings = new Model();
        settings.set.hidePointer = false;
        var modes = new Overlay(settings);
        int passes = 0;
        bool correct = true;
        ready.Reset();
        modes.modeStarted = pet =>
        {
            bool free = passes == 1;
            bool mouse = RegisteredDevices().Any(d => d.page == 1 && d.usage == 2);
            correct &= (pet is AutonomousController) == free && mouse != free;
            if (++passes == 3) { ready.Set(); return false; }
            settings.set.mode = free ? PetMode.Pointer : PetMode.Autonomous;
            return true;
        };
        modes.Start();
        bool complete = ready.Wait(5000);
        modes.Stop();
        Check("live mode switches register mouse input only for the pointer", complete && correct && passes == 3 &&
            modes.failed == null && !RegisteredDevices().Any(d => d.page == 1 && d.usage == 2), modes.failed);
    }

    static void HeroTests()
    {
        const float dt = 1f / 60, scale = .72f;
        var feet = new System.Numerics.Vector2(-120, 84);
        var signatures = new HashSet<Pose>();
        foreach (var s in Style.Builtins.Where(s => s.hero != Power.none))
        {
            var a = new Animator { Species = s.animal, heading = -.72f, gait = 2.7f };
            var powers = new Powers();
            a.play(Act.run); a.seek(.18f);
            var run = Still.Build(a, s);
            var strips = run.prims.Where(p => p.info.x == (int)Part.acc).ToArray();
            bool attached = strips.TakeLast(10).Any(p => run.cape[0].Equals(new V2(p.b.x, p.b.y)));
            for (int i = 1; i < run.cape.Length; i++)
                attached &= strips.Any(p => run.cape[i - 1].Equals(new V2(p.a.x, p.a.y)) &&
                    run.cape[i].Equals(new V2(p.b.x, p.b.y)));
            Check(s.name + " cape guide follows collar and hem", attached);
            var bare = s.Copy();
            bare.accessory = Accessory.none;
            var uncovered = Still.Build(a, bare);
            Check(s.name + " trail follows the outfit or falls back to the animal",
                uncovered.Hem.Equals(uncovered.TailTip) && (s.hero switch
                {
                    Power.lightning or Power.stars => HeroMoves.Trail(s.hero, run).Equals(run.Hem),
                    Power.fire => HeroMoves.Trail(s.hero, run).Equals(run.TailTip),
                    Power.ice => HeroMoves.Trail(s.hero, run).Equals(run.HindFeet),
                    Power.quake => HeroMoves.Trail(s.hero, run).Equals(run.footing),
                    _ => HeroMoves.Trail(s.hero, run).Equals(run.Hip)
                }));
            a.heading += .3f; a.step(dt); a.heading += .3f; a.step(dt);
            var turning = Still.Build(a, s);
            Check(s.name + " cape swings through turns without advancing on redraw", a.cape.Bend.x > .1f &&
                turning.Hem.Equals(Still.Build(a, s).Hem));
            a.seek(.18f);
            Check(s.name + " seeking resets the cape", a.cape.Bend.Equals(default(V2)));
            a.play(Act.sleep); a.seek(1.2f);
            bool Clear(V4 v) => (v.y - Rig.OriginY) * .9075f + v.z * .42f >= v.w - .01f;
            Check(s.name + " collar and draped hem clear the floor", Still.Build(a, s).prims
                .Where(p => p.info.x == (int)Part.acc).All(p => Clear(p.a) && Clear(p.b)));

            bool anchored = true, once = true;
            foreach (var action in new[] { Act.leftPaw, Act.rightPaw, Act.bothPaws })
            {
                powers.Clear(); a.play(action); a.seek(0); a.held = true;
                for (int i = 0; i < 12; i++)
                {
                    a.step(dt);
                    var frame = powers.Step(dt, s, feet, scale, a, i == 0 ? action : null);
                    if (frame == null) continue;
                    var paw = frame.Paw(action);
                    var first = powers.Sparks(s, scale)[0].ab;
                    anchored &= a.t >= .12f && Math.Abs(first.x - feet.X - (paw.x - Rig.OriginX) * scale) < .001f &&
                        Math.Abs(first.y - feet.Y - (paw.y - Rig.OriginY) * scale) < .001f;
                }
                anchored &= !powers.Empty;
                for (int i = 0; i < 90; i++) { a.step(dt); powers.Step(dt, s, feet, scale, a, null); }
                once &= powers.Empty && a.t == .16f;
            }
            Check(s.name + " impacts start at the projected paw", anchored);
            Check(s.name + " holding the button emits only once", once);

            var basePose = a.pose;
            var signature = Pose.Rest;
            HeroMoves.Strike(ref signature, s.hero, .16f, a.viewSide);
            signatures.Add(signature);
            var custom = s.Copy(); custom.hero = Power.none;
            var plain = Still.Build(a, custom);
            var strike = Still.Build(a, s);
            Check(s.name + " signature leaves the animal pose intact", basePose.Equals(a.pose) &&
                !plain.bones[5].SequenceEqual(strike.bones[5]));
        }
        Check("six distinct gestures on the same skeleton", signatures.Count == 6);
    }

    static void PowerTests()
    {
        // Query the real HWND before its first Show without changing the user's notification mode.
        using (var layer = new Layer())
            Check("composition HWND opts out before first show", GetProp(layer.Handle, "NonRudeHWND") == (IntPtr)1);

        const float dt = 1f / 60;
        var powers = new Powers();
        var a = new Animator();
        foreach (var s in Style.Builtins)
        {
            bool hero = s.hero != Power.none;
            powers.Clear(); a.Species = s.animal; a.play(Act.run); a.seek(0);
            for (int i = 0; i < 34; i++)
            {
                a.step(dt);
                powers.Step(dt, s, new(i * 12, 30), 1, a, null);
            }
            int trail = powers.Sparks(s, 1).Count;
            powers.Clear(); a.play(Act.leftPaw); a.seek(.04f);
            powers.Step(dt, s, new(100, 80), .72f, a, Act.leftPaw);
            Check(s.name + " wind-up has no impact", powers.Sparks(s, .72f).Count == 0);
            a.seek(.16f);
            powers.Step(dt, s, new(100, 80), .72f, a, null);
            int tap = powers.Sparks(s, 1).Count;
            Check(s.name + " trail and tap", hero ? trail > 15 && tap > 3 : trail == 0 && tap == 0, $"{trail} / {tap}");
            if (!hero) continue;
            powers.Clear(); a.play(Act.bothPaws); a.seek(.16f);
            powers.Step(dt, s, default, 1, a, Act.bothPaws);
            Check(s.name + " stronger double tap", powers.Sparks(s, 1).Count > tap);
            for (int i = 0; i < 120; i++) powers.Step(dt, s, default, 1, a, null, quiet: true);
            Check(s.name + " particles expire", powers.Empty);
            a.play(Act.meow); a.seek(.15f);
            powers.Step(dt, s, default, 1, a, Act.meow);
            Check(s.name + " voice burst", !powers.Empty);
            powers.Step(dt, Style.Builtins[0], default, 1, a, null);
            Check(s.name + " no trail after switching", powers.Empty);
        }
        var ice = Style.Builtins.First(s => s.hero == Power.ice).Copy();
        ice.animal = Animal.picture;
        powers.Step(dt, ice, default, 1, a, Act.leftPaw);
        Check("stickers do not emit particles", powers.Empty);
    }

    // Exercise the desktop effect path on a hidden HWND without injecting input.
    static void CompositionTests()
    {
        using var desktop = new PowerLayer();
        using var bitmap = new Surface(96, 96);
        using var trace = new FrameTrace();
        int i = 0;
        foreach (var style in Style.Builtins.Where(s => s.hero != Power.none))
        {
            var powers = new Powers();
            var a = new Animator { Species = style.animal };
            a.play(Act.leftPaw); a.seek(.16f);
            powers.Step(1f / 60, style, new(48, 24), 1, a, Act.leftPaw);
            var sparks = powers.Sparks(style, 1);
            int w = i++ < 3 ? 96 : 128;
            var bounds = new Native.RECT { t = -96, r = w };
            trace.Begin(0);
            bool sent = false;
            for (int retry = 0; !sent && retry < 20; retry++)
            {
                if (retry > 0) Thread.Sleep(5);
                sent = desktop.Submit(bounds, 1, i % 2 == 0 ? .5f : 1, sparks, trace);
            }
            Check(style.name + " composition submits without readback", sent && trace.ReadbackBytes == 0 && sparks.Count > 0);
            Renderer.Shared.DrawPowersBitmap(sparks, bitmap, new(0, 0, 96, 96));
            Check(style.name + " image export reads BGRA", trace.ReadbackBytes == 96 * 96 * 4);
        }
    }

    static void PetCompositionTests()
    {
        using var pet = new PetLayer();
        var cat = Style.Builtins[0];
        var rabbit = Style.Builtins.First(s => s.id == "bunny");
        var sticker = new Style { animal = Animal.picture };
        var a = new Animator();
        PetFrame Draw(Style style, Act act, float time, float opacity = 1, int width = 174)
        {
            a.Species = style.animal;
            a.play(act); a.seek(time);
            // Present is nonblocking. Give a busy compositor time to drain its queue.
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                var result = pet.Draw(a, style, width, 160, .72f, -.25f, -.5f, opacity);
                if (result != PetFrame.Dropped) return result;
                Thread.Sleep(20);
            } while (timeout.ElapsedMilliseconds < 2000);
            return PetFrame.Dropped;
        }

        long before = Renderer.ReadbackBytes;
        Check("pet is marked before show", GetProp(pet.Handle, "NonRudeHWND") == (IntPtr)1);
        Check("first pet frame reaches composition", Draw(cat, Act.idle, 0) == PetFrame.Presented);
        Check("opacity alone reuses the pet frame", Draw(cat, Act.idle, 0, .5f) == PetFrame.Reused);
        Check("resizing invalidates cached pixels", Draw(cat, Act.idle, 0, .5f, 200) == PetFrame.Presented);
        Check("rabbit hop reaches composition", Draw(rabbit, Act.run, .16f) == PetFrame.Presented);
        foreach (var petStyle in Style.Builtins.Where(s => s.animal is Animal.bear or Animal.dog or Animal.fox))
            Check(petStyle.name + " gait reaches composition", Draw(petStyle, Act.run, .28f) == PetFrame.Presented);
        Check("speech over pet", Draw(cat, Act.meow, .4f) == PetFrame.Presented);
        Check("sticker replaces the rig", Draw(sticker, Act.run, .2f) == PetFrame.Presented);
        Check("sticker with speech", Draw(sticker, Act.meow, .4f) == PetFrame.Presented);
        Check("clean pet after extras", Draw(cat, Act.idle, 0) == PetFrame.Presented);
        Check("no desktop pet pixel readback", Renderer.ReadbackBytes == before);
        using var preview = new Surface(174, 160);
        Still.Snapshot(preview, a, cat, .72f);
        Check("bitmap export reads the pet once", Renderer.ReadbackBytes - before == 174 * 160 * 4);
    }

    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr region, int x, int y);
    [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr hwnd, IntPtr region);

    static void YarnCompositionTests()
    {
        using var ball = new Yarn.Ball();
        long before = Renderer.ReadbackBytes;
        foreach (int n in new[] { 64, 96, 128 })
        {
            ball.Draw(n, 0);
            bool sent = false;
            for (int i = 0; i < 10 && !sent; i++)
            {
                Thread.Sleep(5);
                sent = ball.Draw(n, 1.2f);
            }
            Check($"yarn {n}px rotates and stops submitting", sent && !ball.NeedsRedraw);
            var region = CreateRectRgn(0, 0, 0, 0);
            try
            {
                Check($"yarn {n}px center is clickable and corners pass through",
                    GetWindowRgn(ball.Handle, region) > 0 && PtInRegion(region, n/2, n/2) &&
                    !PtInRegion(region, 2, 2) && !PtInRegion(region, n-3, n-3));
            }
            finally { Native.DeleteObject(region); }
        }
        Check("no yarn pixel readback", Renderer.ReadbackBytes == before);
    }

    static void ProfileTests()
    {
        var root = Directory.CreateTempSubdirectory("TinyTails-test-");
        try
        {
            string old = Path.Combine(root.FullName, "Cat Cursor");
            Directory.CreateDirectory(Path.Combine(old, "Languages"));
            string[] files = { "settings.json", "styles.json", Guid.NewGuid() + ".png", Path.Combine("Languages", "example.json") };
            foreach (var file in files) File.WriteAllText(Path.Combine(old, file), file);
            string folder = Store.DefaultFolder(root.FullName);
            Check("imports the Cat Cursor profile into TinyTails", folder == Path.Combine(root.FullName, "TinyTails") &&
                files.All(file => File.ReadAllText(Path.Combine(folder, file)) == file));
            File.WriteAllText(Path.Combine(folder, "settings.json"), "updated");
            Check("keeps both profiles independent", File.ReadAllText(Path.Combine(Store.DefaultFolder(root.FullName), "settings.json")) == "updated" &&
                File.ReadAllText(Path.Combine(old, "settings.json")) == "settings.json");
        }
        finally { root.Delete(true); }
    }

    public static bool Logic(string path)
    {
        ProfileTests();
        WindowTests();
        PowerTests();
        HeroTests();
        CompositionTests();
        PetCompositionTests();
        YarnCompositionTests();
        var heroes = Style.Builtins.Where(s => s.hero != Power.none).ToArray();
        Check("six heroes and twelve original styles", heroes.Length == 6 && Style.Builtins.Length == 18 && heroes.Select(s => s.hero).Distinct().Count() == 6);
        Check("hero styles round trip", heroes.All(s => Style.FromJson(JsonSerializer.SerializeToElement(s.ToJson())).Key == s.Key));
        Check("old styles omit hero", !Style.Builtins[0].ToJson().ContainsKey("hero") && Style.FromJson(JsonSerializer.SerializeToElement(new { pattern = 2 })).hero == Power.none);
        var savedHero = Style.FromJson(JsonSerializer.SerializeToElement(new { hero = "ice", accessory = "cape", pattern = 6 }));
        Check("Mac hero fields", savedHero.hero == Power.ice && savedHero.pattern == Pattern.suit && savedHero.accessory == Accessory.cape && (int)Pattern.hood == 7);
        foreach (var hero in heroes)
        {
            var a = new Animator { Species = hero.animal };
            a.play(Act.run); a.seek(.16f);
            var rig = Still.Build(a, hero);
            Check(hero.name + " cape fits shader", rig.prims.Count <= 100 &&
                rig.prims.Count(p => p.info.x == (int)Part.acc) == 35 && rig.cape.Length == 6 && a.wind == 1);
            if (hero.id == "frostbun") Check("Frostbun uses articulated rabbit legs and ears", rig.bones[2].Length == 5 && rig.bones[6].Length == 5);
        }
        FrameTests();
        RigDrawTests();
        RigStrategyTests();
        CatTests();
        RabbitTests();
        FoxTests();
        RigTests();
        GaitTests();
        WindowMotionTests();
        var f = Fresh(); Check("settles to idle", f.anim.act == Act.idle, f.anim.act);
        var paw = Rig.ProjectGround(M.cos(f.anim.heading) * 33, M.sin(f.anim.heading) * 33);
        Check("paws rest on the pointer", M.hypot(f.pos.x + paw.x * 0.72 - 500, f.pos.y + paw.y * 0.72 - 501) < 2);
        foreach (var (n, x, y) in new[] { ("right", 900.0, 500.0), ("left", 100, 500), ("up", 500, 900), ("down", 500, 100) }) { f = Fresh(); var r = Go(0.6, f, (t, i) => At(x, y)); Check("runs " + n, r.Contains(Act.run)); Check("catches up " + n, M.hypot(f.pos.x - x, f.pos.y - y) < 45, f.gap); }
        foreach (var (n, a) in new[] { ("right", 0f), ("left", M.PI), ("up", M.PI / 2), ("down", -M.PI / 2) }) foreach (var v in new[] { 60.0, 150, 400 })
            { f = Fresh(); Go(1, f, (t, i) => At(500 + Math.Cos(a) * v * t, 500 + Math.Sin(a) * v * t)); Check($"faces {n} when going {n} at {v}", M.abs(M.wrapAngle(f.anim.heading - a)) < 0.3f, f.anim.heading); }
        f = Fresh(); float worst = 0; Go(20, f, (t, i) =>
        {
            var m = At(500 + 380 * Math.Sin(t * 3.1) * Math.Cos(t * 1.7), 500 + 300 * Math.Sin(t * 2.3)); m.leftClicks = i % 47 == 0 ? 1 : 0; m.scroll = i % 200 < 30 ? 6 : 0;
            var p = f.anim.pose; worst = new[] { worst, p.head.Length, p.hip.Length, p.chest.Length, p.fl.Length }.Max(); if (float.IsNaN(worst)) worst = 999; return m;
        }); Check("body holds together", worst < 95, worst);
        f = Fresh(); for (int i = 0; i < 40; i++) { var m = At(900, 500); m.leftClicks = 1; f.step(0.5, m); } Check("survives a slow computer", f.anim.pose.head.Length < 95);
        f = Fresh(); Check("slow move walks", Go(1, f, (t, i) => At(500 + 90 * t, 500)).Contains(Act.walk));
        MouseSample Still500(Action<int, Box> c, int i) { var b = new Box { m = At(500, 500) }; c(i, b); return b.m; }
        bool Does(double secs, Act a, Action<int, Box> c) { f = Fresh(); return Go(secs, f, (t, i) => Still500(c, i)).Contains(a); }
        Check("left click", Does(0.1, Act.leftPaw, (i, b) => b.m.leftClicks = i == 2 ? 1 : 0)); Check("right click", Does(0.1, Act.rightPaw, (i, b) => b.m.rightClicks = i == 2 ? 1 : 0)); Check("middle click", Does(0.1, Act.bothPaws, (i, b) => b.m.otherClicks = i == 2 ? 1 : 0));
        f = Fresh(); Check("drag", Go(0.5, f, (t, i) => { var m = At(500 + 100 * t, 500); m.left = true; m.leftClicks = i == 0 ? 1 : 0; return m; }).Contains(Act.drag));
        Go(1, f, (t, i) => At(550, 500)); Check("drag ends", f.anim.act == Act.idle, f.anim.act);
        Check("scroll rolls", Does(0.4, Act.roll, (i, b) => b.m.scroll = 4)); Go(1, f, (t, i) => At(500, 500)); Check("roll ends", f.anim.act == Act.idle, f.anim.act);
        Check("volume talks", Does(0.1, Act.meow, (i, b) => b.m.volume = i == 1 ? 0.5f : (float?)null)); Check("busy waits", Does(0.2, Act.loading, (i, b) => b.m.busy = true));
        f = Fresh(); var s = Go(1.6, f, (t, i) => At(500 + 35 * Math.Sin(t * 2 * Math.PI * 3), 500)); Check("gentle shake purrs", s.Contains(Act.purr) && !s.Contains(Act.fall));
        f = Fresh(); s = Go(1.6, f, (t, i) => At(500 + 150 * Math.Sin(t * 2 * Math.PI * 4), 500)); Check("hard shake falls", s.Contains(Act.fall) && !s.Contains(Act.purr));
        foreach (var (n, wide, fast, a) in new[] { ("spinning", 150.0, 4.0, Act.fall), ("purring", 35.0, 3.0, Act.purr) })
        {
            f = Fresh(); for (int i = 0; i < 200 && f.anim.act != a; i++) f.step(1 / 60.0, At(500 + wide * Math.Sin(i / 60.0 * 2 * Math.PI * fast), 500));
            int stalls = 0, busy = 0; double far = 0; for (int i = 0; i < 100; i++) { double q = i / 60.0 * 2.2; var p = f.pos; f.step(1 / 60.0, At(500 + 400 * Math.Sin(q), 900 - 400 * Math.Cos(q))); if (f.anim.act == a) busy++; if (i > 30) { far = Math.Max(far, f.gap); if (M.hypot(f.pos.x - p.x, f.pos.y - p.y) < 2) stalls++; } }
            Check("glides along while " + n, stalls == 0 && busy == 100 && far < 260, $"{stalls} stalls, {busy} frames, {far:0} away");
        }
        f = Fresh(); s = Go(60, f, (t, i) => At(500, 500)); Check("sits, then sleeps", s.Contains(Act.sit) && f.anim.act == Act.sleep); Check("wakes", Go(0.3, f, (t, i) => At(530, 500)).Contains(Act.wake));
        f = Fresh(); f.allowSleep = false; Check("no nap when off", !Go(60, f, (t, i) => At(500, 500)).Contains(Act.sleep));
        Follower Left(Plaything toy) { var q = Fresh(); q.toy = toy; return q; }
        f = Left(Plaything.yarn); Check("does not play too soon", !Go(8, f, (t, i) => At(500, 500)).Contains(Act.play)); s = Go(40, f, (t, i) => At(500, 500));
        Check("plays when left alone, with breaks", s.Contains(Act.play) && s.Contains(Act.sit) && !s.Contains(Act.sleep)); Go(40, f, (t, i) => At(500, 500)); Check("sleeps after playing", f.anim.act == Act.sleep);
        f = Left(Plaything.fish); Check("plays nothing while you type", !Go(60, f, (t, i) => { var m = At(500, 500); m.typed = i % 60 == 0; return m; }).Contains(Act.play));
        foreach (var toy in Toys.Real)
        {
            f = Left(toy); Go(18, f, (t, i) => At(500, 500)); Check("plays with " + toy, f.anim.act == Act.play && f.anim.toy == toy && f.anim.toyShow > 0.95f);
            float jump = 0, body = 0; var old = toy.At(0).p; for (int i = 1; i < 3000; i++) { var here = toy.At(i / 120f).p; jump = Math.Max(jump, (here - old).Length); old = here; }
            var a = new Animator { toys = toy }; a.play(Act.play); for (int i = 0; i < 1500; i++) { a.step(1 / 60f); body = new[] { body, a.pose.head.Length, a.pose.fl.Length, a.pose.hl.Length }.Max(); }
            Check(toy + " moves smoothly", jump < 5 && body < 95, jump + " " + body);
            Go(0.1, f, (t, i) => At(560, 500)); Check("drops the " + toy + " when the mouse moves", f.anim.act != Act.play); Go(0.4, f, (t, i) => At(560, 500)); Check("and it is gone", f.anim.toyShow < 0.02f);
        }
        f = Left(Plaything.none); Check("no toy, no play", !Go(39, f, (t, i) => At(500, 500)).Contains(Act.play)); f = Left(Plaything.any); Go(18, f, (t, i) => At(500, 500)); Check("surprise picks a real toy", Toys.Real.Contains(f.anim.toy) && f.anim.act == Act.play);
        Check("one sound per click", Cues(1, (t, i) => Still500((n, b) => b.m.leftClicks = n == 2 ? 1 : 0, i)).SequenceEqual(new[] { Act.leftPaw })); Check("one sound per scroll", Cues(1, (t, i) => Still500((n, b) => b.m.scroll = 4, i)).SequenceEqual(new[] { Act.roll }));
        Check("one sound per volume change", Cues(1, (t, i) => Still500((n, b) => b.m.volume = n == 1 ? 0.5f : (float?)null, i)).SequenceEqual(new[] { Act.meow }));
        Check("hard shake sounds once", Cues(1.6, (t, i) => At(500 + 150 * Math.Sin(t * 2 * Math.PI * 4), 500)).SequenceEqual(new[] { Act.fall })); Check("moving and resting are silent", Cues(60, (t, i) => At(500 + Math.Min(400, 300 * t), 500)).Count == 0);
        var broken = Sounds.Broken(); Check("every sound is there", broken.Length == 0, string.Join(" ", broken));
        f = Fresh(); Go(0.6, f, (t, i) => At(900, 500)); Go(1.5, f, (t, i) => At(900, 500)); Check("turns back to face you", M.abs(M.wrapAngle(f.anim.heading + 0.8f)) < 0.1f, f.anim.heading);
        int lost = 0;
        for (int i = 0; i < 200; i++) { var r = Style.Surprise(); if (Style.FromJson(JsonSerializer.SerializeToElement(r.ToJson(), Store.Json)).Key != r.Key) lost++; } Check("styles survive saving", lost == 0, lost);
        var mac = Style.FromJson(JsonSerializer.Deserialize<JsonElement>("{\"id\":\"X\",\"name\":\"From a Mac\",\"animal\":\"fox\",\"pattern\":2,\"accessory\":\"bow\",\"fluff\":2.4000000953674316,\"nose\":true,\"emoji\":\"\U0001F438\"}")); Check("opens a style made on a Mac", mac.animal == Animal.fox && mac.pattern == Pattern.tuxedo && mac.accessory == Accessory.bow && mac.nose);
        var legacy = JsonSerializer.Deserialize<Settings>("""{"sounds":true,"soundVolume":0.35,"size":88,"language":"zh-Hans"}""", Store.Json);
        Check("reads existing Windows settings and keeps defaults for omitted fields", legacy.sounds && legacy.soundVolume == .35 && legacy.size == 88 && legacy.language == "zh-Hans" && legacy.hidePointer);
        Check("old profiles keep prior frame rates", legacy.desktopFps == 60 && legacy.previewFps == 0);
        var saved = JsonSerializer.SerializeToElement(mac.ToJson(), Store.Json);
        Check("preserves cross-platform style encoding", saved.GetProperty("pattern").GetInt32() == 2 && saved.GetProperty("animal").GetString() == "fox" && saved.GetProperty("accessory").GetString() == "bow");
        Check("new settings start muted", !new Settings().sounds);
        var a1 = new Model(); a1.SetSounds(false);
        Check("old profiles start in pointer mode", legacy.mode == PetMode.Pointer);
        a1.SetMode(PetMode.Autonomous); a1.Save();
        Check("autonomous mode survives restart", new Model().set.mode == PetMode.Autonomous);
        a1.SetMode(PetMode.Pointer);
        a1.set.desktopFps = -5; a1.set.previewFps = 9999; a1.Save();
        var fallback = new Model().set;
        Check("unsupported limits fall back safely", fallback.desktopFps == 60 && fallback.previewFps == 0);
        a1.set.desktopFps = 120; a1.set.previewFps = 30; a1.Save();
        var rates = new Model().set;
        Check("independent frame rate limits survive restart", rates.desktopFps == 120 && rates.previewFps == 30);
        int changes = 0; a1.Changed += () => changes++;
        a1.SetSounds(true); a1.Save();
        Check("sound can be restored and remembered", new Model().set.sounds && changes == 1);
        var oldSound = a1.SoundToken;
        a1.SetSounds(false); a1.SetSounds(false);
        Check("muting notifies open controls once", !a1.set.sounds && changes == 2);
        a1.SetSounds(true);
        Check("unmuting keeps old audio cancelled", oldSound.IsCancellationRequested && !a1.SoundToken.IsCancellationRequested);
        a1.SetSounds(false);
        a1.set.soundVolume = 0.3; a1.Select("marmalade"); a1.Edit(x => x.fur = "3366FF"); a1.Edit(x => x.name = "Blue"); Check("editing a built-in makes one copy", a1.custom.Count == 1 && a1.Current.name == "Blue" && Style.Builtins[1].fur == "F08C2E");
        a1.Save(); var b1 = new Model(); Check("settings and styles survive a restart", b1.custom.Count == 1 && b1.Current.Key == a1.Current.Key && !b1.set.sounds && b1.set.soundVolume == 0.3); b1.Remove(b1.Current); Check("delete falls back to Midnight", b1.custom.Count == 0 && b1.Current.id == "midnight"); b1.Save();
        var en = Lang.English.texts; var ids = Lang.All.Where(l => l.file == null).Select(l => l.id).ToArray(); Check("ships five languages", new[] { "en", "zh-Hans", "fr", "ja", "es" }.All(ids.Contains), string.Join(" ", ids));
        foreach (var l in Lang.All.Where(l => l.file == null && l.id != "en")) { var gone = en.Keys.Where(k => Language.Base(k) == k && !l.texts.ContainsKey(k)).ToArray(); Check(l.code + " is complete", gone.Length == 0, string.Join(" ", gone)); }
        var need = Enum.GetNames(typeof(Act)).Select(x => "move." + x).Concat(Enum.GetNames(typeof(Plaything)).Select(x => "toy." + x)).Concat(Enum.GetNames(typeof(Animal)).Select(x => "animal." + x)).Concat(Enum.GetNames(typeof(Pattern)).Select(x => "pattern." + x)).Concat(Enum.GetNames(typeof(Accessory)).Select(x => "wear." + x)).Concat(Enum.GetNames<Power>().Select(x => "power." + x)).Concat(Style.Builtins.Select(x => "style." + x.id)).Where(k => !en.ContainsKey(k)).ToArray(); Check("every move and style has a text", need.Length == 0, string.Join(" ", need));
        foreach (var id in ids)
        {
            Lang.Use(id);
            Check(id + " shows the Windows app name", new[] { "menu.quit", "menu.hide", "error.stopped" }.All(key => Lang.L(key).Contains("TinyTails")));
        }
        Lang.Use("en"); Check("English stays as it was", Style.Builtins.All(x => x.Title == x.name && x.Says == x.word) && Lang.L("menu.off") == "Turn off" && Lang.L("cursor.login") == "Open when I sign in");
        string Finds(params string[] w) => Lang.Match(w)?.id;
        Check("follows the computer", Finds("fr-CA") == "fr" && Finds("zh-CN") == "zh-Hans" && Finds("es-MX") == "es" && Finds("ja") == "ja" && Finds("xx", "ja-JP") == "ja" && Finds("en-GB", "fr") == "en" && Finds("") == null); Check("Traditional Chinese readers don't get Simplified", Finds("zh-Hant-TW") == null && Finds("zh-HK") == null);
        Lang.Use("fr"); var own = Style.Builtins[8].Copy(); string was = own.Title; own.id = "X"; own.word = "Hello"; Check("built-in styles are translated, own names and words are not", was == "Ours" && own.Title == "Bear" && own.Says == "Hello" && Style.Builtins[8].Says == "GROAR !");
        Check("a copy of a copy keeps its name", Model.CopyName("Ours") == "Ours à moi" && Model.CopyName("Ours à moi") == "Ours à moi"); Check("fills in words", Lang.L("delete.ask", "name", "{name} $1") == "Supprimer « {name} $1 » ?");
        Language Read(string t) { try { return new Language(t, "t", null, en); } catch (Language.Problem) { return null; } }
        var bits = Read("{\"language\":\"Test\",\"code\":\"xx\",\"texts\":{\"tab.style\":\"Look\",\"delete.ask\":\"Gone?\",\"nonsense\":\"x\",\"tab.cursor\":5,\"edit.nose\":\" \"}}"); Check("keeps only the good lines of a file", bits != null && bits.texts.Count == 1 && bits.texts["tab.style"] == "Look");
        Check("rejects invalid Unicode in language text", Read("""{"language":"Test","texts":{"tab.style":"\uD800"}}""") == null);
        Check("rejects invalid Unicode in translation keys", Read("""{"language":"Test","texts":{"\uD800":"Test","tab.style":"Style"}}""") == null);
        Check("refuses broken files", Read("{") == null && Read("[]") == null && Read("{\"texts\":{\"tab.style\":\"x\"}}") == null && Read("{\"language\":\"A\",\"texts\":{}}") == null); Check("the file to translate opens again", Read(Lang.Template())?.texts.Count == en.Count && Lang.Template().Contains("My language"));
        string mineFile = Path.Combine(Store.Folder, "in.txt"); File.WriteAllText(mineFile, "{\"language\":\"Nederlands\",\"code\":\"nl\",\"author\":\"../../An na\",\"texts\":{\"tab.style\":\"Stijl\"}}"); var nl = Lang.Add(mineFile); int had = Lang.All.Count; Lang.Add(mineFile);
        b1.Speak(nl.id); Check("somebody's own language works", Lang.L("tab.style") == "Stijl" && Lang.L("tab.cursor") == "Cursor" && Finds("nl-BE") == nl.id, nl.id); Check("its file stays in its folder", Path.GetFullPath(Path.GetDirectoryName(nl.file)) == Path.GetFullPath(Lang.Folder)); Check("adding it again replaces it", Lang.All.Count == had);
        b1.Save(); Lang.Use("en"); var again = new Model(); Check("the language is remembered", again.set.language == nl.id && Lang.Now.id == nl.id); Lang.Remove(nl); again.Speak(""); Check("a language can be removed", Lang.All.Count == had - 1 && Lang.Now.file == null); again.Speak("en"); again.Save();
        b1.AtLogin = true; bool on = b1.AtLogin; b1.AtLogin = false; Check("opens at sign-in, and can be turned off", on && !b1.AtLogin);
        File.WriteAllText(path, log.ToString()); return ok;
    }
    sealed class Box { public MouseSample m; }

    static bool PerMonitorV2(nint hwnd) =>
        AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(hwnd), -4 /* DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 */);

    // CopyFromScreen and SendInput use physical pixels, including at fractional DPI scales.
    static Rectangle PrimaryScreenBounds()
    {
        var info = new Native.MONITORINFO { size = Marshal.SizeOf<Native.MONITORINFO>() };
        if (!Native.GetMonitorInfo(Native.MonitorFromPoint(default, 1 /* MONITOR_DEFAULTTOPRIMARY */), ref info))
            throw new InvalidOperationException("Cannot read primary monitor bounds");
        return Rectangle.FromLTRB(info.all.l, info.all.t, info.all.r, info.all.b);
    }

    static void Shot(string path)
    {
        var b = PrimaryScreenBounds();
        using var image = new Bitmap(b.Width, b.Height);
        using (var g = Graphics.FromImage(image)) g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size);
        image.Save(path, ImageFormat.Png);
    }

    /// Puts the real overlay on the real screen, first with a scripted pointer, then with simulated mouse input.
    public static bool Screen(string dir)
    {
        var area = PrimaryScreenBounds();
        double cx = area.Width / 2.0, cy = -area.Height / 2.0; var seen = new HashSet<Act>(); int n = 0, frames = 0; double next = 0; var end = new ManualResetEvent(false);
        var model = new Model(); model.set.sounds = false; model.Select("marmalade");
        var o = new Overlay(model) { done = () => end.Set() };
        o.script = t =>
        {
            var m = At(cx, cy);
            if (t < 1.5) m.p = new P2(cx + 300 * Math.Cos(t * 3), cy + 160 * Math.Sin(t * 3));
            else if (t < 3) m.leftClicks = t > 2.2 && !seen.Contains(Act.leftPaw) ? 1 : 0;
            else if (t < 4) m.scroll = 5;
            else if (t < 5.5) m.volume = t > 4.4 && !seen.Contains(Act.meow) ? 0.8f : (float?)null;
            else if (t < 7) m.p = new P2(cx + 160 * Math.Sin(t * 25), cy);
            else if (t > 10) return null;
            return m;
        };
        o.watch = (t, f) =>
        {
            frames++; seen.Add(f.anim.act);
            if (t <= next) return;
            next = t + .5;
            // The live pet stays on the GPU. Render only the snapshots requested by this test.
            float z = (float)(f.size * f.shrink);
            using var snap = new Surface((int)Math.Ceiling(Rig.CanvasW * z) + 1, (int)Math.Ceiling(Rig.CanvasH * z) + 1);
            Still.Snapshot(snap, f.anim, model.Current, z);
            snap.bmp.Save(Path.Combine(dir, $"frame{++n:00}.png"), ImageFormat.Png);
        };
        var w = System.Diagnostics.Stopwatch.StartNew(); o.Start(); Thread.Sleep(4800); Shot(Path.Combine(dir, "screen.png")); end.WaitOne(20000); double secs = w.Elapsed.TotalSeconds; o.Stop();
        Check("the cat runs on screen", o.failed == null && frames > 50, $"{frames} frames in {secs:0.0} s, software drawing: {Renderer.Shared.Software} {o.failed}");
        foreach (var a in new[] { Act.run, Act.leftPaw, Act.roll, Act.meow, Act.fall }) Check("shows " + a, seen.Contains(a));

        // Real input, sent through Windows itself
        long arrow = SystemPointer.Fingerprint(); seen.Clear(); o = new Overlay(model); o.watch = (t, f) => { lock (seen) seen.Add(f.anim.act); };
        o.Start(); Thread.Sleep(1500); long dot = SystemPointer.Fingerprint(); Check("the arrow turns into a dot", dot != arrow);
        void Send(int x, int y, int data, int flags) => Native.SendInput(1, new[] { new Native.MOUSEINPUT { dx = x, dy = y, data = data, flags = flags } }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MOUSEINPUT)));
        void Move(double x, double y) => Send((int)(x * 65535), (int)(y * 65535), 0, 0x8001);
        bool Saw(Act a) { lock (seen) return seen.Contains(a); }
        for (int i = 0; i < 40; i++) { Move(0.3 + i * 0.01, 0.5); Thread.Sleep(15); } Thread.Sleep(900); Native.GetCursorPos(out var at); Check("simulated mouse moves the pointer", Math.Abs(at.x - 0.69 * area.Width) < 5, at.x); Check("follows the real pointer", Saw(Act.run) || Saw(Act.walk)); double S = Native.Scale(at);
        Check("stands at the real pointer", M.hypot(o.follower.pos.x - at.x / S, o.follower.pos.y + at.y / S) < 45, $"{o.follower.pos.x:0},{o.follower.pos.y:0} pointer {at.x},{at.y}"); Shot(Path.Combine(dir, "live.png"));
        Send(0, 0, 0, 0x8); Send(0, 0, 0, 0x10); Thread.Sleep(600); Check("hears a right click", Saw(Act.rightPaw));
        for (int i = 0; i < 6; i++) { Send(0, 0, -120, 0x800); Thread.Sleep(60); } Thread.Sleep(300); Check("hears scrolling", Saw(Act.roll));
        o.ToggleYarn(); Thread.Sleep(500); Check("throws the yarn", o.HasYarn && o.failed == null); Shot(Path.Combine(dir, "yarn.png")); o.ToggleYarn(); Thread.Sleep(300); Check("puts the yarn away", !o.HasYarn);
        model.set.hidePointer = false; Thread.Sleep(500); Check("shows the arrow when asked", SystemPointer.Fingerprint() == arrow); model.set.hidePointer = true; Thread.Sleep(500);
        // Typing hides everything, but clicks in an administrator program must not be mistaken for typing.
        void Key() { foreach (int up in new[] { 0, 2 }) Native.SendInput(1, new[] { new Native.MOUSEINPUT { type = (IntPtr)1, dx = 0x10, dy = up } }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MOUSEINPUT))); }
        bool Soon(Func<bool> f) => SpinWait.SpinUntil(() => { Thread.Sleep(30); return f(); }, 3000);
        Check("asks Windows what it may hear", Reach.Now() == Hearing.all, Reach.Now());
        Key(); Check("typing hides the dot", Soon(() => SystemPointer.Fingerprint() != dot && SystemPointer.Fingerprint() != arrow));
        o.hearing = () => Hearing.administrator; Check("the dot is back in an administrator program", Soon(() => SystemPointer.Fingerprint() == dot));
        Key(); Thread.Sleep(700); Check("and stays there", SystemPointer.Fingerprint() == dot);
        o.hearing = () => Hearing.elsewhere; Check("the permission screen gets the normal arrow", Soon(() => SystemPointer.Fingerprint() == arrow));
        o.hearing = () => Hearing.all; Check("and the dot returns after it", Soon(() => SystemPointer.Fingerprint() == dot));
        o.Stop(); Check("gives the arrow back", SystemPointer.Fingerprint() == arrow); Check("no errors", o.failed == null, o.failed);
        File.WriteAllText(Path.Combine(dir, "screen.txt"), log.ToString()); return ok;
    }

    /// Report the last step and UI thread state if a test times out.
    static volatile string step = "start";
    static void Watch(string file, int seconds)
    {
        var main = Thread.CurrentThread;
        new Thread(() =>
        {
            Thread.Sleep(seconds * 1000);
            string where = $"UI thread {main.ManagedThreadId}: {main.ThreadState}";
            File.WriteAllText(file, log + "FAIL stuck at " + step + "\n" + where); Environment.Exit(4);
        }) { IsBackground = true }.Start();
    }

    static void ColourTests(Studio studio, Model model, string dir, Action<double> wait)
    {
        var pet = model.Current;
        string name = Lang.L("edit.mainColour") + ": " + Lang.L("edit.anyColour");
        ColourPicker Open()
        {
            studio.Dispatcher.BeginInvoke(new Action(() => studio.TestTile(name)));
            wait(.45);
            return (ColourPicker)studio.CurrentDialog.Content;
        }
        void Close(Wpf.Ui.Controls.ContentDialogResult result)
        {
            studio.Dispatcher.BeginInvoke(new Action(() => studio.CurrentDialog.Hide(result)));
            wait(.4);
        }
        Wpf.Ui.Controls.TextBox Field(ColourPicker p, string key) => Studio.Inside(p).OfType<Wpf.Ui.Controls.TextBox>()
            .Single(x => AutomationProperties.GetName(x) == key);
        var first = Open();
        var hex = Field(first, "HEX");
        hex.Text = "#GG";
        Check("invalid hex blocks apply", !studio.CurrentDialog.IsPrimaryButtonEnabled);
        hex.Text = "#00ff00";
        var hue = Studio.Inside(first).OfType<Slider>().Single();
        Check("hex updates HSV and RGB", hue.Value == 120 && Field(first, "G").Text == "255");
        hue.Value = 240;
        Check("hue changes blue without mutating pet", first.Hex == "0000FF" && model.Current == pet);
        Field(first, "R").Text = "256";
        Check("out of range RGB blocks apply", !studio.CurrentDialog.IsPrimaryButtonEnabled);
        Field(first, "R").Text = "64";
        Check("RGB updates hex", hex.Text == "#4000FF" && studio.CurrentDialog.IsPrimaryButtonEnabled);
        Close(Wpf.Ui.Controls.ContentDialogResult.None);
        Check("cancel leaves no custom pet or recent colour", model.Current == pet && model.custom.Count == 0 &&
            model.set.recentColours.Length == 0);
        var second = Open();
        Field(second, "HEX").Text = "#38a5b4";
        Close(Wpf.Ui.Controls.ContentDialogResult.Primary);
        Check("apply makes exactly one copy", model.custom.Count == 1 && model.Current.fur == "38A5B4" && pet.fur != "38A5B4");
        model.Save();
        Check("recent colour survives restart", new Model().set.recentColours.SequenceEqual(new[] { "38A5B4" }));
        var third = Open();
        Field(third, "HEX").Text = "E35D75";
        wait(.25);
        studio.Snap(Path.Combine(dir, "studio-colour.png"));
        var swatch = Studio.Inside(third).OfType<Button>().Single(x => AutomationProperties.GetName(x) == "#38A5B4");
        Check("recent swatch and HSV field are visible", swatch.Content is Border { ActualWidth: >= 20, ActualHeight: >= 20 } &&
            Studio.Inside(third).OfType<Grid>().Any(x => x.Focusable && x.ActualWidth >= 180));
        swatch.RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent));
        Check("recent swatch restores colour", third.Hex == "38A5B4");
        Close(Wpf.Ui.Controls.ContentDialogResult.Primary);
        Check("reapplying a colour does not duplicate history", model.set.recentColours.Length == 1);
        model.Remove(model.Current);
    }

    static void TrayTests(Studio studio, Model model, string dir, Action<double> wait)
    {
        var area = new Native.RECT { l = -1920, t = -200, r = 0, b = 840 };
        var a = TrayPanel.Position(new Native.POINT { x = -5, y = 862 }, area, 528, 768);
        var b = TrayPanel.Position(new Native.POINT { x = -1915, y = -219 }, area, 528, 768);
        Check("tray fits negative monitor coordinates and top/bottom taskbars",
            a.x == -528 && a.y == 72 && b.x == -1920 && b.y == -200);
        model.Speak("zh-Hans"); model.Select("frostbun"); model.Toggle(true); model.SetSize(72);
        studio.OpenTab(5);
        bool opened = false, quit = false;
        var overlay = new Overlay(model);
        var window = new TrayPanel(model, overlay, () => opened = true, () => quit = true)
            { ShowActivated = false, Left = -20000, Top = -20000 };
        window.Show(); wait(.35);
        var root = (System.Windows.FrameworkElement)window.Content;
        Studio.Snap(root, Path.Combine(dir, "tray.png"));
        var controls = Studio.Inside(root).ToList();
        var buttons = controls.OfType<Button>().ToList();
        Button Named(string name) => buttons.First(x => AutomationProperties.GetName(x) == name);
        void Click(ButtonBase button) => button.RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent));
        Check("tray shows current animal on opening", controls.OfType<ScrollViewer>().Single().HorizontalOffset > 0);
        Click(buttons.First(x => (string)x.Tag == model.custom.Last().id));
        Check("tray selects custom pets", model.Current.id == model.custom.Last().id);
        Click(buttons.First(x => (string)x.Tag == "midnight")); wait(.2);
        Check("tray selects built-in pets", model.Current.id == "midnight");
        Click(Named(Lang.L("mode.autonomous"))); wait(.1);
        Check("tray enables autonomous Studio settings", model.set.mode == PetMode.Autonomous &&
            !Studio.Inside(studio).Any(x => AutomationProperties.GetName(x) == Lang.L("cursor.hideArrow")));
        studio.TestTile(Lang.L("mode.previewSide"));
        for (int i = 0; i < 60 && studio.PreviewContact is not { Load: > .3f }; i++) wait(.05);
        Check("window preview pushes with the desktop controller", studio.PreviewContact is { Load: > .3f });
        studio.Snap(Path.Combine(dir, "push-window.png"));
        for (int i = 0; i < 80 && studio.PreviewContact is not { Load: < -.3f }; i++) wait(.05);
        Check("window preview reverses into a pull", studio.PreviewContact is { Load: < -.3f });
        studio.Snap(Path.Combine(dir, "pull-window.png"));
        foreach (var edge in new[] { WindowEdge.Top, WindowEdge.Bottom })
        {
            studio.TestTile(Lang.L("mode.preview" + edge));
            for (int i = 0; i < 70 && studio.PreviewContact is not { Load: > .3f }; i++) wait(.05);
            Check($"preview pushes from {edge}", studio.Preview.move == Act.drag &&
                studio.PreviewContact is { Load: > .3f } p && p.Edge == edge);
            studio.Snap(Path.Combine(dir, $"window-{edge}.png"));
            for (int i = 0; i < 80 && studio.PreviewContact is not { Load: < -.3f }; i++) wait(.05);
            Check($"preview pulls from {edge}", studio.Preview.move == Act.drag &&
                studio.PreviewContact is { Load: < -.3f } q && q.Edge == edge);
        }
        foreach (var id in new[] { "bouldor", "fox", "puppy", "bunny" })
        {
            Click(buttons.First(x => (string)x.Tag == id));
            bool fresh = studio.PreviewContact == null;
            for (int i = 0; i < 60 && studio.PreviewContact is not { Grip: 1 }; i++) wait(.05);
            Check($"tray switch restarts window preview for {id}", fresh && model.Current.id == id &&
                studio.Preview.species == model.Current.animal && studio.PreviewContact is { Grip: 1, Edge: WindowEdge.Bottom });
        }
        Click(buttons.First(x => (string)x.Tag == "frog"));
        Check("switching to a sticker stops the window preview", studio.PreviewContact == null &&
            !Studio.Inside(studio).Any(x => AutomationProperties.GetName(x) == Lang.L("mode.preview")));
        Click(buttons.First(x => (string)x.Tag == "midnight"));
        studio.TestTile(Lang.L("mode.previewSide"));
        for (int i = 0; i < 60 && studio.PreviewContact == null; i++) wait(.05);
        Check("returning from a sticker restores window interaction", studio.PreviewContact != null);
        Click(Studio.Inside(studio).OfType<Button>().Single(x => AutomationProperties.GetName(x) == Lang.L("mode.pointer")));
        Check("Studio switches back to pointer mode", model.set.mode == PetMode.Pointer && studio.PreviewContact == null);
        var pets = Studio.Inside(studio).OfType<Wpf.Ui.Controls.ListView>().Single();
        Check("tray selection updates the Fluent gallery", Equals(pets.SelectedValue, "midnight"));
        pets.SelectedValue = "marmalade";
        Check("gallery updates tray selection", model.Current.id == "marmalade" &&
            buttons.Any(x => Equals(x.Tag, "marmalade") && AutomationProperties.GetItemStatus(x) == Lang.L("state.on")));
        model.Select("midnight");
        Studio.Snap(root, Path.Combine(dir, "tray-dark.png"));
        controls.OfType<PlaySlider>().Single().Value = 115;
        Check("tray updates Studio size", model.set.size == 115 && Studio.Inside(studio).OfType<PlaySlider>()
            .Any(x => AutomationProperties.GetName(x) == Lang.L("cursor.size") && x.Value == 115));
        var yarn = Named(Lang.L("menu.yarnThrow"));
        var power = controls.OfType<PlaySwitch>().First();
        power.IsChecked = false; Click(power);
        Check("tray power disables yarn", !model.set.enabled && !yarn.IsEnabled);
        model.Toggle(true); overlay.HasYarn = true; wait(.35);
        Check("tray follows hotkey and live yarn state", power.IsChecked == true && yarn.IsEnabled &&
            AutomationProperties.GetName(yarn) == Lang.L("menu.yarnAway"));
        var sound = controls.OfType<Wpf.Ui.Controls.ToggleSwitch>().Single();
        Check("shared Fluent buttons and pet controls", yarn is Wpf.Ui.Controls.Button &&
            controls.OfType<PlaySwitch>().Count() == 1 && Studio.Inside(studio).OfType<Wpf.Ui.Controls.ToggleSwitch>().Count() >= 6);
        model.SetSounds(true); bool synced = sound.IsChecked == true;
        sound.IsChecked = false; Click(sound);
        Check("tray sound syncs both ways", synced && !model.set.sounds);
        Click(Named(Lang.L("menu.customize")));
        Check("tray closes before opening Studio", !window.IsVisible && opened && !quit);

        studio.Dress("parts"); model.Speak("en"); model.Select("marmalade");
        var parts = new TrayPanel(model, overlay, () => { }, () => quit = true)
            { ShowActivated = false, Left = -20000, Top = -20000 };
        parts.Show(); wait(.25);
        Check("parts theme reaches new tray panels", Theme.Accent == Toy.B("E5B437") &&
            Studio.Inside(parts).OfType<Wpf.Ui.Controls.Button>().Any(button => button.Background == Theme.Accent));
        Studio.Snap((System.Windows.FrameworkElement)parts.Content, Path.Combine(dir, "tray-parts.png"));
        parts.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, System.Windows.PresentationSource.FromVisual(parts),
            Environment.TickCount, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Check("Escape dismisses the tray without quitting", !parts.IsVisible && !quit);
    }

    public static bool StudioTest(string dir, bool offscreen)
    {
        Directory.CreateDirectory(dir); Watch(Path.Combine(dir, "studio.txt"), 240);
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown }; var model = new Model(); model.set.sounds = false; model.Select("tuxedo");
        Theme.Install(app);
        var s = new Studio(model);
        Check("window title is TinyTails", s.Title == "TinyTails");
        if (offscreen)
        {
            s.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
            s.ShowActivated = s.ShowInTaskbar = false;
            s.Left = s.Top = -20000;
        }
        s.Show(); Exception bad = null; app.DispatcherUnhandledException += (o, e) => { bad = e.Exception; e.Handled = true; };
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
            Check("Studio uses per-monitor DPI v2", PerMonitorV2(new System.Windows.Interop.WindowInteropHelper(s).Handle));
        void Wait(double secs) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(secs) }; t.Tick += (o, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        Wait(1.5); s.Snap(Path.Combine(dir, "studio-style.png")); if (!offscreen) Shot(Path.Combine(dir, "studio-screen.png")); int steps = 0;
        step = "Fluent workspace";
        model.Speak("zh-Hans"); model.SetSounds(false); s.TestMove(Act.idle); s.OpenTab(0);
        model.Select("bunny"); model.Duplicate(); Wait(.1);
        var custom = model.Current.id;
        // Like real button input, async dialogs need the WPF dispatcher synchronization context.
        s.Dispatcher.BeginInvoke(new Action(s.TestDelete)); Wait(.4);
        Check("Fluent delete confirmation opens", s.CurrentDialog != null);
        Check("composition stays behind modal controls", !s.PreviewVisible);
        s.Snap(Path.Combine(dir, "studio-confirm.png"));
        s.Dispatcher.BeginInvoke(new Action(() => s.CurrentDialog?.Hide(Wpf.Ui.Controls.ContentDialogResult.None))); Wait(.5);
        Check("cancel keeps the selected pet", s.CurrentDialog == null && model.custom.Any(x => x.id == custom));
        s.Dispatcher.BeginInvoke(new Action(s.TestDelete)); Wait(.4);
        s.Dispatcher.BeginInvoke(new Action(() => s.CurrentDialog?.Hide(Wpf.Ui.Controls.ContentDialogResult.Primary))); Wait(.5);
        Check("confirm removes only the copied pet", model.custom.Count == 0 && s.CurrentDialog == null);
        step = "colour picker";
        model.Select("bunny");
        ColourTests(s, model, dir, Wait);
        model.Select("bunny"); s.Dress("parts"); s.TestMove(Act.run); Wait(.5);
        s.Snap(Path.Combine(dir, "studio-bunny.png"));
        step = "frame rate pickers";
        s.OpenTab(5); Wait(.2);
        ComboBox Picker(string key) => Studio.Inside(s).OfType<ComboBox>().Single(x => (string)x.Tag == key);
        var editor = Studio.Inside(s).ToList();
        var opacity = editor.OfType<Slider>().Single(x => AutomationProperties.GetName(x) == Lang.L("cursor.opacity"));
        var volume = editor.OfType<Slider>().Single(x => AutomationProperties.GetName(x) == Lang.L("cursor.volume"));
        var switches = editor.OfType<Wpf.Ui.Controls.ToggleSwitch>().ToList();
        var arrow = switches.Single(x => AutomationProperties.GetName(x) == Lang.L("cursor.hideArrow"));
        var dot = switches.Single(x => AutomationProperties.GetName(x) == Lang.L("cursor.dot"));
        var row = editor.OfType<Wpf.Ui.Controls.CardControl>().Single(x => x.Content == arrow);
        void Press(ButtonBase b) => b.RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent));
        Press(row);
        Check("setting label toggles once and disables the dependent control", !model.set.hidePointer && !dot.IsEnabled);
        arrow.IsChecked = true;
        Press(arrow);
        Check("nested Fluent switch does not toggle twice", model.set.hidePointer && dot.IsEnabled);
        opacity.Value = .75;
        Check("standard sliders follow settings and mute status", opacity is not PlaySlider && model.set.opacity == .75 &&
            volume is not PlaySlider && !volume.IsEnabled);
        opacity.Value = 1;
        var desktop = Picker("fps.desktop"); var preview = Picker("fps.preview");
        Check("frame rate pickers show defaults", Equals(desktop.SelectedValue, 60) && Equals(preview.SelectedValue, 0));
        desktop.SelectedValue = 144; preview.SelectedValue = 30; Wait(.3);
        Check("frame rate pickers apply immediately", model.set.desktopFps == 144 && model.set.previewFps == 30);
        s.Snap(Path.Combine(dir, "studio-fps.png"));
        s.Dress("yarn"); Wait(.2);
        Check("global accent follows Studio theme", app.Resources["PetAccent"] == Toy.B("C23A54") &&
            app.Resources["ToggleSwitchFillOn"] == app.Resources["PetAccent"]);
        Check("frame rates survive theme change", Equals(Picker("fps.desktop").SelectedValue, 144) && Equals(Picker("fps.preview").SelectedValue, 30));
        Picker("fps.desktop").SelectedValue = 60; Picker("fps.preview").SelectedValue = 0;
        Check("preview can return to matching the display", model.set.previewFps == 0 && model.set.desktopFps == 60);
        s.Snap(Path.Combine(dir, "studio-fps-default.png"));
        double width = s.Width, height = s.Height;
        s.Width = s.MinWidth; s.Height = s.MinHeight; s.OpenTab(5); Wait(.4);
        s.Snap(Path.Combine(dir, "studio-small.png"));
        s.Width = width; s.Height = height; s.Dress("yarn"); model.Select("tuxedo"); s.OpenTab(0); s.TestMove(Act.idle);
        foreach (var now in s.ClickEverything()) { step = now; Wait(0.06); steps++; if (now == "cursor tab") { Wait(0.4); s.Snap(Path.Combine(dir, "studio-cursor.png")); } if (now == "style Emoji") { Wait(0.4); s.Snap(Path.Combine(dir, "studio-emoji.png")); } if (bad != null) { Check(now, false, bad); break; } }
        Check("every button works", bad == null, steps + " presses");
        foreach (var l in Lang.All)
        {
            step = "language " + l.id; model.Speak(l.id); var on = new[] { "bear", "fox", "marmalade", "santa", "midnight", "smoke" };
            foreach (var look in new[] { "yarn", "parts" })
            {
                s.Dress(look); for (int i = 0; i < 6; i++) { if (l.id != "en" && i != 5 && (look == "yarn") != (i % 2 == 0)) continue; model.Select(on[i]); s.OpenTab(i); Wait(0.2); s.Snap(Path.Combine(dir, l.id + "-" + look + "-" + i + ".png")); }
                Studio.Snap(s.Languages(), Path.Combine(dir, l.id + "-picker-" + look + ".png"));
            }
            s.Dress("yarn"); model.Select("frog"); s.OpenTab(0); Wait(0.2); s.Snap(Path.Combine(dir, l.id + "-emoji.png"));
            foreach (var id in new[] { "midnight", "bunny" }) using (var i = Still.Image(Style.Builtins.First(x => x.id == id), Act.meow, 0.5f)) i.Save(Path.Combine(dir, l.id + "-says-" + id + ".png"), ImageFormat.Png);
        }
        Check("switches languages while open", bad == null && model.custom.Count == 0, bad); step = "language menu"; var menu = s.Languages(); Check("the picker lists every language", Studio.Count(menu, "language") == Lang.All.Count + 1, Studio.Count(menu, "language")); s.OpenLanguages(true); Wait(0.3); Check("the picker opens", s.LanguagesOpen); if (!offscreen) Shot(Path.Combine(dir, "picker-screen.png")); s.OpenLanguages(false); Wait(0.3); Check("the picker closes", !s.LanguagesOpen && bad == null, bad); model.Speak("en");
        step = "hero preview";
        // Parallel Studio instances can miss several WPF render callbacks on software GPUs.
        bool WaitForTrail(float previousTime)
        {
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            Wait(.3);
            while (s.Preview.time == previousTime || !s.PreviewVisible || !s.PreviewLit)
            {
                if (timeout.ElapsedMilliseconds >= 3000) return false;
                Wait(.05);
            }
            return true;
        }
        model.Speak("zh-Hans"); model.Select("frostbun"); s.OpenTab(3); s.TestMove(Act.run);
        Check("Frostbun preview emits ice", WaitForTrail(s.Preview.time));
        long previewBytes = Renderer.ReadbackBytes;
        float previewTime = s.Preview.time;
        bool advanced = WaitForTrail(previewTime);
        Check("animated Studio pet and trail submit without pixel readback",
            advanced && Renderer.ReadbackBytes == previewBytes,
            $"advanced={advanced}, readback={Renderer.ReadbackBytes - previewBytes}");
        foreach (var (id, species) in new[] { ("voltpaw", Animal.cat), ("novahound", Animal.dog),
            ("bouldor", Animal.bear), ("duskclaw", Animal.cat), ("emberfox", Animal.fox), ("frostbun", Animal.bunny) })
        {
            model.Select(id);
            bool lit = WaitForTrail(s.Preview.time);
            Check(id + " keeps running with its own skeleton", s.Preview.species == species &&
                s.Preview.move == Act.run && lit, $"preview={s.Preview}, trail={lit}");
            s.Snap(Path.Combine(dir, $"studio-{id}.png"));
        }
        s.TestMove(Act.bothPaws); Wait(.32);
        Check("Studio plays Frostbun's ice strike", s.Preview.move == Act.bothPaws && s.PreviewVisible && s.PreviewLit);
        s.Snap(Path.Combine(dir, "studio-strike.png"));
        s.TestMove(Act.run);
        void PickPower(Power power) => s.TestTile(Lang.L("edit.power") + ": " + Lang.L("power." + power));
        PickPower(Power.fire);
        s.TestTile(Lang.L("edit.powerColour") + " #D8382E");
        Wait(.4);
        Check("custom power and colour make one copy", model.custom.Count == 1 && model.Current.hero == Power.fire &&
            model.Current.accent == "D8382E" && Style.Builtins.First(x => x.id == "frostbun").hero == Power.ice && s.PreviewLit);
        model.Save();
        var restored = new Model();
        Check("custom hero survives restart", restored.Current.Key == model.Current.Key);
        PickPower(Power.none); Wait(.2);
        Check("disabling powers clears the preview", !s.PreviewLit);
        model.Remove(model.Current); s.TestMove(Act.idle); model.Speak("en");
        step = "own styles"; model.Select("fox"); model.Edit(x => x.fur = "3366FF"); model.Add(Style.Surprise()); Wait(0.6); s.Snap(Path.Combine(dir, "studio-own.png"));
        foreach (bool red in new[] { true, false }) { Model.Red = red; Still.AppIcon(Style.Builtins[1], 256).Save(Path.Combine(dir, red ? "icon-yarn.png" : "icon-parts.png")); }
        step = "every setting"; int pressed = 0; foreach (var look in new[] { "parts", "yarn" }) { s.Dress(look); for (int i = 0; i < 6; i++) { pressed += s.ClickForm(i); Wait(0.05); } } Check("every setting moves", pressed > 100 && bad == null, pressed + " " + bad); Check("the design is remembered", model.set.look == "yarn"); s.Snap(Path.Combine(dir, "studio-after.png")); Check("own styles appear", model.custom.Count == 2 && bad == null, bad);
        step = "preview loop";
        model.SetSounds(false);
        foreach (Act move in Enum.GetValues<Act>())
        {
            if (move.Duration() is not float duration) continue;
            s.TestMove(move);
            bool looped = false;
            for (int i = 0; i < (duration + 1) * 40 && !looped; i++)
            {
                var before = s.Preview; Wait(.05);
                looped = s.Preview.move == move && s.Preview.time < before.time;
            }
            Check(move + " preview repeats without returning to idle", looped);
        }
        s.TestMove(Act.idle); Wait(.6);
        Check("changing the preview ends the loop", s.Preview.move == Act.idle);
        step = "tray";
        TrayTests(s, model, dir, Wait);
        step = "closing"; s.Close(); Wait(0.2); Check("closes", bad == null, bad); File.WriteAllText(Path.Combine(dir, "studio.txt"), log.ToString()); return ok;
    }
}
