using static M;

/// Paired forepaws catch the landing before the hind feet swing underneath the hips.
sealed class RabbitRig : AnimalRig
{
    public override float MovementRate => 46;
    public override float EarResponse => .12f;
    public override WindowProfile Window { get; } = new(Reach: 48, Height: 27, Spring: 43,
        Stride: 58, Stance: .46f, Width: 6, Spread: 8);
    protected override PawShape Forepaw => new(4.7f, 4, 2, Travel: 12);

    protected override void BraceSide(ref Pose p, float phase, WindowPose contact)
    {
        // Both long feet drive together. Keep the forepaws hooked while the
        // haunches spring up, then fold on landing, even in reverse.
        float push = max(0, contact.Load), pull = max(0, -contact.Load);
        float hit = contact.Impact, stance = Window.Stance;
        float hop = Arc(phase, stance, 1) * contact.Step;
        float coil = Arc(phase, 0, stance) * contact.Step;
        float lean = 7 * push - 8 * pull + 3 * hit;
        p.hip = new V3(-12 + 4 * hop, 0, 21 + 12 * hop - 5 * coil - 3 * pull);
        p.chest = new V3(5 + lean, 0, 34 + 5 * hop - 3 * coil - 6 * push + 3 * pull - 3 * hit);
        p.head = new V3(7 + .8f * lean, 0, 58 + 6 * hop - 3 * coil - 5 * push + 5 * pull - 4 * hit);
        p.headYaw = -.34f * contact.Side;
        p.headPitch = .1f - .19f * push + .2f * pull + .09f * hop - .11f * hit;
        p.earBack = .16f + .3f * push + .46f * hop - .11f * coil + .33f * hit;
        p.eyeOpen = 1 - .16f * coil - .5f * abs(hit);
        p.tailUp = .2f + .5f * hop;
        p.squash = -.06f * abs(hit);
        V3 stride = Window.Footfall(phase, 13) * contact.Step;
        p.hl = new V3(-11, 9, 5) + stride;
        p.hr = new V3(-11, -9, 5) + stride;
    }

    public override bool ShouldResetPhase(Act previous, Act next, bool restart) =>
        Hopping(next) && (restart || !Hopping(previous));

    static bool Hopping(Act a) => a == Act.walk || a == Act.run || a == Act.drag;

    public override Pose Rest(float time)
    {
        float breath = sin(time * 2.8f);
        return new Pose {
            hip = new V3(-12, 0, 21), chest = new V3(10, 0, 28 + breath * .55f),
            head = new V3(19, 0, 49 + breath * .8f), headPitch = .17f,
            hipR = 18.5f, chestR = 14, eyeOpen = 1,
            fl = new V3(16, 6, 5), fr = new V3(16, -6, 5),
            hl = new V3(-10, 10, 5), hr = new V3(-10, -10, 5),
            earBack = .07f + .055f * sin(time * 2.1f)
        };
    }

    public override void Sit(ref Pose p, float time)
    {
        float b = sin(time * 2.8f);
        p.chest = new V3(2, 0, 38 + b * .6f);
        p.head = new V3(8, 0, 61 + b);
        p.fl = new V3(15, 6, 21 + b); p.fr = new V3(15, -6, 21 + b);
        p.earBack = .12f + .08f * sin(time * 2);
    }

    public override void Sleep(ref Pose p, float time, float elapsed) => Loaf(ref p, time);

    public override void Loaf(ref Pose p, float time)
    {
        float b = sin(time * 1.7f);
        p.hip = new V3(-11, 0, 17 + .6f * b);
        p.chest = new V3(8, 0, 16); p.head = new V3(21, 1, 20 + .45f * b);
        p.fl.x = p.fr.x = 12; p.headRoll = .12f; p.earBack = 1;
    }

    public override void Bow(ref Pose p)
    {
        // Stretch out of the loaf with the long hind feet trailing together.
        p.hip = new V3(-16, 0, 23); p.chest = new V3(10, 0, 16); p.head = new V3(24, 0, 32);
        p.fl = new V3(35, 6, 5); p.fr = new V3(35, -6, 5);
        p.hl = new V3(-30, 9, 5); p.hr = new V3(-30, -9, 5);
        p.earBack = .76f; p.headPitch = .07f;
    }

    public override void Tap(ref Pose p, Act act, float elapsed)
    {
        if (elapsed >= .3f) return;
        bool both = act == Act.bothPaws, windup = elapsed < .07f;
        float side = both ? 0 : act == Act.leftPaw ? 1 : -1;
        p.hip.z -= windup ? 2 : 4;
        p.chest = windup ? new V3(5, -side, 35) : new V3(15, 2 * side, 21);
        p.head = windup ? new V3(12, 0, 55) : new V3(24, 3 * side, 40);
        p.headRoll = -.11f * side;
        // Bring both ears back before a two-paw leap, especially with long ears.
        p.earBack = !windup ? .67f : both ? .6f : .2f;
        p.squash = windup ? .055f : -.07f;
        if (both && windup) p.lift = 5;
        if (side >= 0) p.fl = windup ? new V3(20, 7, 26) : new V3(32, 5, 5);
        if (side <= 0) p.fr = windup ? new V3(20, -7, 26) : new V3(32, -5, 5);
    }

    public override void Purr(ref Pose p, float time, float phase)
    {
        // A little sideways kick at the top of each happy hop.
        float u = frac(phase * 2), jump = Arc(u, .15f, .85f), twist = sin(phase * 2 * PI) * jump;
        p.lift = jump * 11; p.squash = .06f * jump - .07f * Arc(u, 0, .18f);
        p.hip.y = 5 * twist; p.headRoll = -.2f * twist; p.earBack = .55f * jump;
        p.fl.z += 10 * jump; p.fr.z += 10 * jump;
        p.hl.x -= 10 * jump; p.hr.x -= 10 * jump;
        p.hl.y += 6 * twist; p.hr.y += 6 * twist;
    }

    public override void Tumble(ref Pose p, float time, float side)
    {
        float kick = sin(time * 13);
        p.rollX = side * PI * .58f; p.earBack = 1;
        p.head = new V3(20, 0, 35); p.headPitch = -.4f;
        p.fl = new V3(14, 5, 15); p.fr = new V3(14, -5, 15);
        p.hl = new V3(-14 + 6 * kick, 9, 3); p.hr = new V3(-14 - 6 * kick, -9, 3);
    }

    public override void FinishPose(ref Pose p, Act act, float time)
    {
        if (act == Act.roll)
        {
            p.head = new V3(11, 0, 27); p.headPitch = -.28f;
            p.hl = new V3(1, 9, 11); p.hr = new V3(1, -9, 11);
        }
        if (act == Act.meow)
        {
            float call = p.mouth;
            p.chest.z += 8 * call; p.head.z += 7 * call;
            p.fl.z += 14 * call; p.fr.z += 14 * call;
        }
        if (act == Act.play)
        {
            // Keep toy contact points intact while the hindquarters crouch.
            p.hip.z -= max(0, p.hip.z - 22) * .55f;
            p.earBack += .5f * clamp01((35 - p.chest.z) / 15);
        }
        p.earSwing = p.earBack;
    }

    // Half of a parabola on each side of the apex. Feet have different contact intervals.
    static float Arc(float u, float from, float to)
    {
        float v = clamp01((u - from) / (to - from));
        return 4 * v * (1 - v);
    }

    public override void Move(ref Pose p, float phase, Act act)
    {
        float u = frac(phase);
        bool fast = act == Act.run, drag = act == Act.drag;
        float height = fast ? 23 : drag ? 9 : 14;
        float span = fast ? 1 : .65f;
        float air = Arc(u, .2f, .76f);
        float takeoff = Arc(u, .07f, .48f), land = Arc(u, .50f, .91f);
        float curl = Arc(u, .72f, 1);
        float crouch = Arc(u, 0, .19f) + Arc(u, .76f, 1);
        // The chest leads on takeoff. The hips overtake it on landing.
        p.hip = new V3(-12 - 8 * span * takeoff + 6 * curl, 0, 21 + height * air + 10 * land - 4 * crouch);
        p.chest = new V3(10 + 5 * span * air, 0, 28 + height * air + 8 * takeoff - 5 * crouch);
        p.head = new V3(19 + 7 * span * air, 0, 49 + height * air + 6 * takeoff - 5 * land - 4 * crouch);
        p.headPitch = .17f + .15f * takeoff - .23f * land;
        p.earBack = .08f + .68f * air + .16f * takeoff - .14f * curl;
        // Front paws tuck, then reach forward. The hind pair extend behind and gather late.
        float fx = 16 - 7 * takeoff + 10 * span * air + 15 * span * land;
        float fz = 5 + (height + 2) * Arc(u, .08f, .76f) + 4 * takeoff;
        float hx = -10 - 36 * span * Arc(u, .06f, .73f) + 11 * curl;
        float hz = 5 + (height - 4) * Arc(u, .21f, .88f) + 7 * land;
        p.fl = new V3(fx, 6, fz); p.fr = new V3(fx, -6, fz);
        p.hl = new V3(hx, 10, hz); p.hr = new V3(hx, -10, hz);
        if (drag)
        {
            p.fl = new V3(32, 5, 7); p.fr = new V3(32, -5, 7);
            p.chest.z -= 5; p.head.z -= 6;
        }
    }

    public override V2[] Tail(Rig rig, Style style, float time) =>
        rig.ShortTail(style, 6, new V3(-1, 0, 1), Part.white);

    public override float ShadowScale(in Pose pose)
    {
        float clearance = min(min(pose.fl.z, pose.fr.z), min(pose.hl.z, pose.hr.z)) - 5;
        return 1 - .48f * clamp01(clearance / 18);
    }

    public override void Legs(Rig rig)
    {
        ref readonly var pose = ref rig.pose;
        foreach (float side in new[] { 1f, -1f })
        {
            V3 shoulder = pose.chest + new V3(0, side * 6, -3);
            V3 pad = side > 0 ? pose.fl : pose.fr;
            float fold = Forepaw.Fold(pad.z);
            V3 elbow = V3.Mix(shoulder, pad, .48f) + new V3(-4 - fold, 0, 0);
            V3 wrist = V3.Mix(shoulder, pad, .76f) + new V3(3 * fold, 0, 1);
            V3 tip = pad + Forepaw.Offset(fold, side);
            rig.JointedLeg(shoulder, elbow, wrist, pad, tip, true, 7, 5.2f, 4.2f, 5, Forepaw.Radius);
        }
        foreach (float side in new[] { 1f, -1f })
        {
            // A folded hind limb has a forward knee, a backward hock and a long foot.
            V3 hip = pose.hip + new V3(0, side * 9, 1);
            V3 paw = side > 0 ? pose.hl : pose.hr;
            float extension = clamp01((hip.x - paw.x + 3) / 22);
            V3 knee = V3.Mix(hip, paw, .38f) + new V3(10 - 6 * extension, side, -2);
            V3 hock = paw + new V3(-12 + 17 * extension, 0, 2 + 9 * extension);
            V3 toes = paw + new V3(6 - 12 * extension, 0, 0);
            rig.Add(hip, 12.8f, knee, 10, Part.hindleg, 6, t1:.5f);
            rig.Add(knee, 8, hock, 5.6f, Part.hindlow, 4, t0:.5f);
            rig.Add(hock, 5.6f, paw, 5.4f, Part.paw, 3);
            rig.Add(paw, 5.4f, toes, 5, Part.paw, 2);
            rig.Guide(new[] { rig.Flat(hip), rig.Flat(knee), rig.Flat(hock), rig.Flat(paw), rig.Flat(toes) });
        }
    }

    public override void Ear(Rig rig, float side, float size, float time)
    {
        ref readonly var pose = ref rig.pose;
        float fold = clamp01(pose.earBack + pose.tuck * .8f);
        float sway = .055f * sin(time * 3.7f + side) * (1 - fold);
        float angle = .13f + fold * 1.16f + sway;
        V3 root = rig.H(-2, side * 7, 10);
        V3 mid = rig.H(-2 - 23 * size * sin(angle), side * 10, 10 + 23 * size * cos(angle));
        // The tip catches up after a landing. Shorten the folded ear during a roll.
        float bend = .13f + clamp01(pose.earSwing + pose.tuck) * 1.39f + 2 * sway;
        float length = size * rig.HeadScale * (1 - .66f * pose.tuck);
        V3 upper = mid + (rig.Up * cos(angle) - rig.Forward * sin(angle) + rig.Left * (.19f * side)) * (11 * length);
        V3 tip = upper + (rig.Up * cos(bend) - rig.Forward * sin(bend) + rig.Left * (.19f * side)) * (11 * length);
        // Studio crops the top 25 canvas units. With both size sliders at
        // maximum, keep the same ear curve and leave room for its outline.
        float highest = max(rig.Flat(mid).y, max(rig.Flat(upper).y, rig.Flat(tip).y));
        const float limit = Rig.CanvasH - 25 - 12;
        if (highest > limit)
        {
            float start = rig.Flat(root).y;
            float fit = clamp01((limit - start) / max(1, highest - start));
            mid = V3.Mix(root, mid, fit); upper = V3.Mix(root, upper, fit); tip = V3.Mix(root, tip, fit);
        }
        rig.Add(root, 5.5f, mid, 7.3f, Part.ear, 5, rig.Forward, 0, .5f, side);
        rig.Add(mid, 7.3f, upper, 6.3f, Part.ear, 3, rig.Forward, .5f, .75f, side);
        rig.Add(upper, 6.3f, tip, 4, Part.ear, 2, rig.Forward, .75f, 1, side);
    }
}
