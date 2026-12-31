using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static M;

[StructLayout(LayoutKind.Sequential)]
struct Prim             // one rounded bone, already projected to the screen
{
    public V4 a, b;     // x, y, depth, radius
    public V4 sh;       // shadow end points on the ground
    public V4 up;       // "back of the cat" direction in view space, w = blend softness
    public V4 info;     // part, t0, t1, ear side or leg facing
}
[StructLayout(LayoutKind.Sequential)]
struct Uniforms
{
    public V4 view, headC, headF, headL, headU, fur, fur2, eye, pupil, outline, line, inner, acc;
    public V4 p1;       // pattern, outline width, eye mode, eye open
    public V4 p2;       // mouth, spinner (-1 = none), nose, eye size
    public V4 p3;       // shadow alpha, pupil size, animal, unused
    public V4 shadow;   // projected ground shadow bounds, set by the renderer
}
enum Part { body = 0, neck, head, foreleg, forelow, hindleg, hindlow, paw, ear, tail, acc, white, muzzle }

sealed class RigFrame
{
    public List<Prim> prims = new List<Prim>(80);
    public Uniforms u;
    public V2 head, earTop, mouth, footing;
    public List<V2[]> bones = new List<V2[]>();
    public V2[] cape;
    public V2 TailTip => bones[4][^1];
    public V2 Hem => cape == null ? TailTip : cape[^1];
    public V2 Chest => bones[5][2];
    public V2 Hip => bones[5][0];
    public V2 HindFeet => Midpoint(bones[2][^1], bones[3][^1]);
    public V2 EarTip(bool left) => bones[left ? 6 : 7][^1];
    public V2 Paw(Act act) => act switch
    {
        Act.leftPaw => bones[0][^1],
        Act.rightPaw => bones[1][^1],
        _ => Midpoint(bones[0][^1], bones[1][^1])
    };
    static V2 Midpoint(V2 a, V2 b) => new V2((a.x + b.x) * .5f, (a.y + b.y) * .5f);
}

/// Canvas: 240 x 220 units, ground point of the cat at (120, 58), y up.
sealed partial class Rig
{
    public const float CanvasW = 240, CanvasH = 220, OriginX = 120, OriginY = 58;
    const float camS = 0.42f, camC = 0.9075f;       // camera looks down about 25 degrees
    public static V2 ProjectGround(float x, float y) => new V2(x, y * camS);
    internal static float HeightAt(float projectedY, float depth) => (projectedY - depth * camS) / camC;

    readonly RigFrame o = new RigFrame();
    internal readonly Pose pose;
    internal bool rolling => projection.rolling;
    internal readonly TailMotion tailMotion;
    readonly Projection projection;
    internal V3 Forward { get; private set; }
    internal V3 Left { get; private set; }
    internal V3 Up { get; private set; }
    internal float HeadScale { get; private set; }

    Rig(Pose p, float heading, TailMotion tailMotion = null)
    {
        this.tailMotion = tailMotion;
        pose = p;
        projection = new Projection(p, heading);
    }

    // The same transform projects bones and pins the dragged paws to a rim.
    internal readonly struct Projection
    {
        const float Pivot = 23;
        readonly float ch, sh, cx, sx, cy, sy, scale, stretch, lift;
        public readonly bool rolling;

        public Projection(in Pose p, float heading)
        {
            ch = cos(heading); sh = sin(heading);
            cx = cos(p.rollX); sx = sin(p.rollX); cy = cos(p.rollY); sy = sin(p.rollY);
            rolling = abs(p.rollX) > .01f || abs(p.rollY) > .01f;
            scale = 1 - p.squash * .5f; stretch = 1 + p.squash; lift = p.lift;
        }

        V3 Rot(V3 v)
        {
            if (!rolling) return v;
            var a = new V3(v.x * cy + v.z * sy, v.y, -v.x * sy + v.z * cy);
            return new V3(a.x, a.y * cx - a.z * sx, a.y * sx + a.z * cx);
        }

        public V3 World(V3 q)
        {
            q.z -= Pivot; q = Rot(q); q.z += Pivot;
            q.x *= scale; q.y *= scale; q.z = q.z * stretch + lift;
            return new V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z);
        }

        public V3 ViewDir(V3 d)
        {
            var q = Rot(d);
            var w = new V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z);
            return new V3(w.x, w.y * camS + w.z * camC, -w.y * camC + w.z * camS);
        }

        // Move a point in the camera plane without changing its depth.
        public V3 Pin(V3 point, float x, float y)
        {
            var w = World(point);
            float dx = x - w.x, dy = (y - w.y * camS - w.z * camC) / (camS * camS + camC * camC);
            var v = new V3((dx * ch + dy * camS * sh) / scale,
                (-dx * sh + dy * camS * ch) / scale, dy * camC / stretch);
            if (!rolling) return point + v;
            var a = new V3(v.x, v.y * cx + v.z * sx, -v.y * sx + v.z * cx);
            return point + new V3(a.x * cy - a.z * sy, a.y, a.x * sy + a.z * cy);
        }
    }

    V3 World(V3 q) => projection.World(q);
    V3 ViewDir(V3 d) => projection.ViewDir(d);
    static V3 Proj(V3 w) => new V3(w.x + OriginX, w.y * camS + w.z * camC + OriginY, -w.y * camC + w.z * camS);
    static V2 Ground(V3 w) => new V2(w.x + w.z * 0.24f + OriginX, (w.y - w.z * 0.02f) * camS + OriginY - 1);
    internal V2 Flat(V3 p) { var q = Proj(World(p)); return new V2(q.x, q.y); }
    internal V3 H(float f, float l, float u) => pose.head + (Forward * f + Left * l + Up * u) * HeadScale;
    internal void Guide(V2[] points) => o.bones.Add(points);

    internal V3 ArchedTorso(float hipRadius, float chestRadius, V3 dorsal, float arch, float waistScale)
    {
        var waist = V3.Mix(pose.hip, pose.chest, .5f) + dorsal * arch;
        float radius = waistScale * (hipRadius + chestRadius);
        Add(pose.hip, hipRadius, waist, radius, Part.body, 0, dorsal, 0, .5f);
        Add(waist, radius, pose.chest, chestRadius, Part.body, 3, dorsal, .5f, 1);
        return waist;
    }

    internal void Add(V3 a, float ra, V3 b, float rb, Part part, float k, V3? up = null, float t0 = 0, float t1 = 1, float side = 0)
    {
        V3 wa = World(a), wb = World(b); V2 ga = Ground(wa), gb = Ground(wb);
        o.prims.Add(new Prim { a = new V4(Proj(wa), ra), b = new V4(Proj(wb), rb), sh = new V4(ga.x, ga.y, gb.x, gb.y), up = new V4(ViewDir(up ?? new V3(0, 0, 1)), k), info = new V4((float)part, t0, t1, side) });
    }
    void Leg(V3 root, V3 paw, bool front)
    {
        var knee = V3.Mix(root, paw, 0.52f) + new V3(front ? -2 : 4, 0, 0); var foot = paw + new V3(3.2f, 0, 0);
        Add(root, front ? 8 : 9.4f, knee, 6.7f, front ? Part.foreleg : Part.hindleg, 6, t1: 0.5f);
        Add(knee, 6.7f, paw, 6, front ? Part.forelow : Part.hindlow, 4, t0: 0.5f);
        Add(paw, 6.2f, foot, 6, Part.paw, 2);
        o.bones.Add(new[] { Flat(root), Flat(knee), Flat(paw), Flat(foot) });
    }

    // Keep the texture coordinate continuous through the wrist or hock so
    // socks and hero boots wrap around the extra joint.
    internal void JointedLeg(V3 root, V3 joint, V3 ankle, V3 pad, V3 toe, bool front,
        float upper, float middle, float lower, float palm, float tip)
    {
        var shin = front ? Part.forelow : Part.hindlow;
        float facing = ViewDir(new V3(0, root.y > 0 ? 1 : -1, 0)).z;
        Add(root, upper, joint, middle, front ? Part.foreleg : Part.hindleg, 5, t1: .5f, side: facing);
        Add(joint, middle, ankle, lower, shin, 3, t0: .5f, t1: .76f, side: facing);
        Add(ankle, lower, pad, palm, shin, 2, t0: .76f, side: facing);
        Add(pad, palm, toe, tip, Part.paw, 2, side: facing);
        o.bones.Add(new[] { Flat(root), Flat(joint), Flat(ankle), Flat(pad), Flat(toe) });
    }

    // Read back the projected joints from the same segments the shader sees.
    // Drooping ears can sit below the crown, where speech still needs clearance.
    void EarGuide(int start, int end)
    {
        var points = new V2[end - start + 2];
        points[0] = Flat(pose.head);
        var root = o.prims[start].a;
        points[1] = new V2(root.x, root.y);
        o.earTop.y = max(o.earTop.y, root.y + root.w);
        for (int i = start; i < end; i++)
        {
            var joint = o.prims[i].b;
            points[i - start + 2] = new V2(joint.x, joint.y);
            o.earTop.y = max(o.earTop.y, joint.y + joint.w);
        }
        o.bones.Add(points);
    }

    internal void Muzzle(float baseRadius, float reach, float height, float tipRadius, float blend)
    {
        var tip = H(reach, 0, height);
        Add(H(8, 0, -6), baseRadius * HeadScale, tip, tipRadius * HeadScale, Part.muzzle, blend, Up);
        o.mouth = Flat(tip);
    }

    internal void PointedEar(float side, float size)
    {
        // Two bones, wide in the middle, for a leaf shape instead of a spike.
        float back = pose.earBack;
        float tall = (24 - 6 * back) * size * (1 - pose.tuck * .55f);
        var mid = H(-2.5f - 4 * back, side * (11 + 2 * back), 9 + tall * .5f);
        float swing = clamp(pose.earSwing - side * pose.headRoll, -.2f, 1);
        var tip = H(-4 - 4 * back - 7 * swing, side * (13 + 4 * back + 2 * swing), 9 + tall);
        Add(H(-2, side * 9, 7), 10.5f, mid, 6.9f, Part.ear, 6, Forward, 0, .5f, side);
        Add(mid, 6.9f, tip, 1.5f + pose.tuck * 3, Part.ear, 5, Forward, .5f, 1, side);
    }

    internal void StandardLegs()
    {
        Leg(pose.chest + new V3(0, 6, -3), pose.fl, true);
        Leg(pose.chest + new V3(0, -6, -3), pose.fr, true);
        Leg(pose.hip + new V3(-1, 7, -3), pose.hl, false);
        Leg(pose.hip + new V3(-1, -7, -3), pose.hr, false);
    }

    internal V2[] ShortTail(Style style, float height, V3 offset, Part part)
    {
        var root = pose.hip + new V3(-pose.hipR * style.chub * .95f, 0, height);
        var tip = root + offset;
        Add(root, 7 * style.tail, tip, 7 * style.tail, part, 1);
        return [Flat(pose.hip), Flat(root), Flat(tip)];
    }

    internal V2[] LongTail(Style s, float time)
    {
        var tp = pose.hip + pose.tailBase;
        float el = pose.tailUp, sd = pose.tailSide;
        const int n = 18;
        var tail = new V2[n + 2];
        tail[0] = Flat(pose.hip); tail[1] = Flat(tp);
        float seg = 60 * s.tail * (1 - pose.tuck * 0.55f) / n;
        float Rad(float t) => 5.2f - 2.2f * t + (s.fluff - 1) * 4.2f * sin(PI * min(1, 0.12f + t * 0.86f)) + (t == 0 ? 0.8f : 0);
        for (int i = 0; i < n; i++)
        {
            var (sway, rise) = tailMotion?.Bend((i + .5f) / n, max(1, seg * n)) ?? default;
            float up = TailUnderCape(el + rise * .48f, i * seg), side = sd + sway * .72f;
            var q = tp + new V3(-cos(up) * cos(side), cos(up) * sin(side), sin(up)) * seg;
            if (!rolling) q.z = max(q.z, 4.5f);
            float t0 = (float)i / n, t1 = (float)(i + 1) / n;
            Add(tp, Rad(t0), q, Rad(t1), Part.tail, i == 0 ? 7 : 1.5f, new V3(-1, 0, 0), t0, t1);
            tp = q; tail[i + 2] = Flat(q);
            // Curls more towards the tip, with a slow wave running down it.
            float w = (float)i / (n - 1), share = 7f / n * (0.55f + 0.9f * w);
            el += pose.tailCurl * 1.16f * share; sd += (pose.tailSideCurl + pose.tailWave * sin(time * 3.2f - w * 3.4f)) * share;
        }
        return tail;
    }

    public static RigFrame Build(Animator a, Style s, float spinner, float shadow = 1, Func<Pose, Pose> tweak = null)
    {
        System.Diagnostics.Debug.Assert(a.Species == s.animal);
        var pose = a.pose;
        if (a.act == Act.bothPaws && s.animal != Animal.picture)
            HeroMoves.Strike(ref pose, s.hero, a.t, a.viewSide);
        // There is no ground plane under a pet hanging from a window.
        if (a.brace is { Edge: WindowEdge.Bottom } contact) shadow *= 1 - contact.Grip;
        var rig = new Rig(tweak == null ? pose : tweak(pose), a.heading + a.spin, a.Tail);
        return rig.Run(a.Strategy, s, a.eyes, spinner, a.time, shadow, a.wind, a.cape);
    }

    // A manually supplied pose has no Animator to cache the strategy.
    public static RigFrame Build(Pose pose, Style s, float heading, EyeMode eyes, float spinner,
        float time, float shadow = 1, float wind = 0) =>
        new Rig(pose, heading).Run(RigRegistry.For(s.animal), s, eyes, spinner, time, shadow, wind,
            new CapeMotion { phase = time * (4 + 13 * wind) });

    RigFrame Run(AnimalRig strategy, Style s, EyeMode eyes, float spinner, float time, float shadow, float wind, CapeMotion cape)
    {
        // Torso
        var axis = (pose.chest - pose.hip).Unit;
        var dorsal = (new V3(-axis.z, 0, axis.x) + new V3(0, 0, 0.001f)).Unit;
        float hr = pose.hipR * s.chub, cr = pose.chestR * s.chub;
        var waist = strategy.Torso(this, hr, cr, dorsal);

        // Head frame
        float cyaw = cos(pose.headYaw), syaw = sin(pose.headYaw), cp = cos(pose.headPitch), sp = sin(pose.headPitch), cr2 = cos(pose.headRoll), sr = sin(pose.headRoll);
        Forward = new V3(cyaw * cp, syaw * cp, sp);
        V3 L0 = new V3(-syaw, cyaw, 0), U0 = V3.Cross(Forward, L0);
        Left = L0 * cr2 + U0 * sr;
        Up = U0 * cr2 - L0 * sr;
        HeadScale = s.head * 1.1f;
        var neckEnd = V3.Mix(pose.chest, pose.head, 0.6f);
        Add(pose.chest, cr * 0.92f, neckEnd, 13 * HeadScale, Part.neck, 9, dorsal);
        float R = 19 * HeadScale;
        Add(H(-1.5f, 0, 2), 18 * HeadScale, H(3, 0, -3), 16 * HeadScale, Part.head, 8, Up);
        o.mouth = Flat(H(17, 0, -8));
        strategy.Muzzle(this);

        int firstEar = o.prims.Count;
        strategy.Ear(this, 1, s.ears, time);
        int secondEar = o.prims.Count;
        strategy.Ear(this, -1, s.ears, time);
        int afterEars = o.prims.Count;

        strategy.Legs(this);
        var planted = World(pose.hl.z <= pose.hr.z ? pose.hl : pose.hr);
        o.footing = new V2(OriginX + planted.x, OriginY + camS * planted.y);
        capeWind = s.accessory == Accessory.cape ? wind : 0;
        var tail = strategy.Tail(this, s, time);

        // Accessories
        if (s.accessory == Accessory.collar || s.accessory == Accessory.bow)
        {
            V3 n = V3.Mix(pose.chest, pose.head, 0.42f), f = (pose.head - pose.chest).Unit, fw = (new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)).Unit;
            float r = 12.6f * max(s.chub, HeadScale); var prev = n + fw * (r * 0.9f);
            for (int i = 1; i <= 10; i++) { float a = i / 10f * 2 * PI; var q = n + (fw * (cos(a) * 0.9f) + new V3(0, 1, 0) * sin(a)) * r; Add(prev, 2.6f, q, 2.6f, Part.acc, 0); prev = q; }
            var c = n + fw * (r + 2.5f) - f;
            if (s.accessory == Accessory.collar) Add(c - f * 2.5f, 4, c - f * 3, 4, Part.white, 0);
            else
            {
                foreach (float y in new[] { 1f, -1f }) Add(c + new V3(0, y, 0), 1.6f, c + new V3(0, y * 8.5f, 0) + f * 0.5f, 5, Part.acc, 0);
                Add(c + fw * 2, 2.6f, c + fw * 2, 2.5f, Part.white, 0);
            }
        }
        else if (s.accessory == Accessory.cape)
        {
            Cape(s, waist, dorsal, hr, cr, wind, cape);
        }
        else if (s.accessory == Accessory.santa)
        {
            float tilt = sin(time * 2) * 2; var prev = H(1, 12.5f, 14.5f);
            for (int i = 1; i <= 10; i++) { float a = i / 10f * 2 * PI; var q = H(1 + 10 * -sin(a), 12.5f * cos(a), 14.5f); Add(prev, 3.6f, q, 3.6f, Part.white, 0); prev = q; }
            Add(H(0, 0, 17), 11.5f, H(-5, 4, 33), 5.5f, Part.acc, 0);
            Add(H(-5, 4, 33), 5.5f, H(-12, 14 + tilt, 34), 2.6f, Part.acc, 1);
            Add(H(-13, 18 + tilt, 30), 4.8f, H(-13, 18 + tilt, 30.1f), 4.8f, Part.white, 0);
        }

        // Face frame, colours and switches for the shader
        var hc = Proj(World(H(1.2f, 0, 0))); var fur = Style.Vec(s.fur); float lum = fur.x * 0.3f + fur.y * 0.59f + fur.z * 0.11f;
        float Line(float x) => lum < 0.25f ? x + (1 - x) * 0.26f : x * 0.72f;
        o.u.headC = new V4(hc, R); o.u.headF = new V4(ViewDir(Forward), 0); o.u.headL = new V4(ViewDir(Left), 0); o.u.headU = new V4(ViewDir(Up), 0);
        o.u.fur = fur; o.u.fur2 = Style.Vec(s.fur2); o.u.eye = Style.Vec(s.eye); o.u.pupil = Style.Vec(s.pupil);
        o.u.outline = Style.Vec(s.outline); o.u.inner = Style.Vec(s.inner); o.u.acc = Style.Vec(s.accessoryColor);
        o.u.line = new V4(Line(fur.x), Line(fur.y), Line(fur.z), 1);
        o.u.p1 = new V4((int)s.pattern, 3.4f * s.outlineWidth, (int)eyes, pose.eyeOpen);
        o.u.p2 = new V4(pose.mouth, spinner, s.nose ? 1 : 0, s.eyeSize);
        shadow *= strategy.ShadowScale(in pose);
        o.u.p3 = new V4(0.17f * shadow, s.pupilSize, (int)s.animal, 0);
        o.u.view.z = o.prims.Count; o.u.view.w = time;
        o.head = new V2(hc.x, hc.y); o.earTop = new V2(hc.x, hc.y + R);
        o.bones.Add(tail);
        o.bones.Add(new[] { Flat(pose.hip), Flat(waist), Flat(pose.chest), Flat(neckEnd), Flat(pose.head) });
        EarGuide(firstEar, secondEar);
        EarGuide(secondEar, afterEars);
        return o;
    }
}
