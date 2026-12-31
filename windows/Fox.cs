using System;
using static M;

sealed class FoxRig : AnimalRig
{
    public override float MovementRate => 48;
    public override float EarResponse => .32f;
    public override TailMotion CreateTailMotion() => new TailMotion(22, 14);
    public override bool ShouldMirrorTail(Act act) => base.ShouldMirrorTail(act) || act is Act.wake or Act.fall;
    public override WindowProfile Window { get; } = new(Reach: 56, Height: 28, Spring: 46,
        Stride: 47, Stance: .56f, Width: 6, Spread: 8);
    protected override PawShape Forepaw => new(4.3f, 4.5f, 3, Travel: 10);

    protected override void BraceSide(ref Pose p, float phase, WindowPose contact)
    {
        // A low, long push. The brush sweeps against the hips, then flicks
        // upwards as the shoulders brake and the hind legs take the load.
        float push = max(0, contact.Load), pull = max(0, -contact.Load);
        float hit = contact.Impact, beat = phase * 2 * PI;
        float sway = sin(beat) * contact.Step, dip = cos(2 * beat) * contact.Step;
        float lean = 8 * push - 10 * pull + 3 * hit;
        p.hip = new V3(-18 + 3 * push, 2.5f * sway, 27 - 7 * pull + dip);
        p.chest = new V3(8 + lean, -2 * sway, 37 - 10 * push + 5 * pull - 4 * hit - dip);
        p.head = new V3(9 + .7f * lean, -sway, 62 - 7 * push + 4 * pull - 4 * hit - dip);
        p.headYaw = -.39f * contact.Side + .05f * sway;
        p.headPitch = .12f - .12f * push + .24f * pull - .12f * hit;
        p.headRoll = -.05f * sway;
        p.earBack = .2f + .55f * push + .3f * pull + .23f * hit;
        p.eyeOpen = 1 - .26f * abs(contact.Load) - .4f * max(0, hit);
        p.tailUp = .32f - .28f * push + .51f * pull + .6f * hit;
        p.tailCurl = .17f + .17f * push - .14f * pull;
        p.tailSide = -.62f * sway + .28f * contact.Side * contact.Load;
        p.tailSideCurl = .07f * cos(beat) * contact.Step;
        p.squash = -.04f * hit;
        p.hl = new V3(-20, 6, 5) + Window.Footfall(phase, 7) * contact.Step;
        p.hr = new V3(-20, -6, 5) + Window.Footfall(phase + .5f, 7) * contact.Step;
    }

    public override Pose Rest(float time) => new Pose
    {
        hip = new V3(-21, 0, 33), chest = new V3(14, 0, 35), head = new V3(28, 0, 56),
        fl = new V3(16, 5.5f, 5), fr = new V3(16, -5.5f, 5),
        hl = new V3(-23, 6, 5), hr = new V3(-23, -6, 5),
        hipR = 12, chestR = 13, headPitch = .14f, eyeOpen = 1,
        tailBase = new V3(-10, 0, 3), tailUp = .1f, tailCurl = .28f, tailWave = .18f
    };

    protected override void Walk(ref Pose p, float phase)
    {
        // Narrow tracks, with the hind paw arriving just after its diagonal partner.
        p.fl += Pose.Stride(phase, 13, 8, .5f);
        p.fr += Pose.Stride(phase + .5f, 13, 8, .5f);
        p.hr += Pose.Stride(phase - .035f, 13, 7, .5f);
        p.hl += Pose.Stride(phase + .465f, 13, 7, .5f);
        float w = phase * 2 * PI, bounce = cos(2 * w);
        p.hip.z += 1.6f * cos(2 * w - .4f);
        p.chest.z += 2 * bounce;
        p.head.z += cos(2 * w - .6f) - 3;
        p.head.x += 2;
        p.hip.y = sin(w); p.chest.y = -.8f * sin(w);
        p.headRoll = .04f * sin(w);
        p.earBack = .18f - .1f * bounce;
        p.tailUp = -.04f - .1f * bounce;
        p.tailSide = .14f * sin(w - .5f);
        p.tailCurl = .19f; p.tailWave = .1f;
    }

    protected override void Run(ref Pose p, float phase)
    {
        // Stagger the landing of each pair. Flex the spine as the hind feet
        // pass under the body, then reach forward during the longer flight.
        p.fl += Pose.Stride(phase, 19, 11, .30f);
        p.fr += Pose.Stride(phase - .085f, 19, 11, .30f);
        p.hl += Pose.Stride(phase - .45f, 19, 10, .30f);
        p.hr += Pose.Stride(phase - .535f, 19, 10, .30f);
        float w = (phase - .89f) * 2 * PI, stretch = cos(w), load = sin(w);
        p.hip = new V3(-20 - 5 * stretch, 0, 30 + 3.5f * load);
        p.chest = new V3(14 + 4 * stretch, 0, 30 - 3.5f * load);
        p.head = new V3(33 + 4 * stretch, 0, 44 - 2.5f * sin(w - .4f));
        p.headPitch = .04f - .08f * load;
        p.earBack = .72f + .15f * stretch;
        p.squash = -.028f * stretch;
        p.tailUp = .12f - .19f * load;
        p.tailCurl = .12f + .045f * stretch;
        p.tailWave = .06f;
    }

    public override void Sit(ref Pose p, float time)
    {
        float breath = sin(time * 2.1f);
        p.hip = new V3(-12, 0, 15); p.chest = new V3(5, 0, 37 + .5f * breath);
        p.head = new V3(12, 0, 61 + .8f * breath); p.hipR = 15;
        p.fl = new V3(12, 5, 5); p.fr = new V3(12, -5, 5);
        p.hl = new V3(-2, 11, 5); p.hr = new V3(-2, -11, 5);
        p.tailBase = new V3(-12, 0, -5); p.tailUp = -.15f; p.tailCurl = .065f;
        p.tailSide = 1.14f; p.tailSideCurl = .47f + .025f * sin(time * 1.7f); p.tailWave = 0;
    }

    public override void Loaf(ref Pose p, float time)
    {
        float breath = .5f * sin(time * 1.6f);
        p.hip = new V3(-14, 0, 14); p.chest = new V3(7, 0, 13 + breath);
        p.head = new V3(20, 0, 21 + breath); p.headPitch = -.08f; p.headRoll = .15f;
        p.fl = new V3(23, 7, 5); p.fr = new V3(23, -7, 5);
        p.hl = new V3(-4, 10, 5); p.hr = new V3(-4, -10, 5);
        p.earBack = .68f;
        p.tailBase = new V3(-10, 0, -5); p.tailUp = -.18f; p.tailCurl = .12f;
        p.tailSide = 1.34f; p.tailSideCurl = .49f; p.tailWave = 0;
    }

    public override void Bow(ref Pose p)
    {
        p.hip.z = 37; p.chest = new V3(13, 0, 18); p.head = new V3(30, 0, 34);
        p.fl = new V3(38, 6, 5); p.fr = new V3(38, -6, 5);
        p.tailUp = .7f; p.tailCurl = .23f;
    }

    public override void FinishPose(ref Pose p, Act act, float time)
    {
        p.earSwing = p.earBack + .04f * sin(time * 3);
        if (act is Act.leftPaw or Act.rightPaw or Act.bothPaws)
            p.tailUp = min(p.tailUp, .8f);
    }

    public override V3 Torso(Rig rig, float hipRadius, float chestRadius, V3 dorsal)
    {
        ref readonly var p = ref rig.pose;
        // The back arches as the shoulders and hips draw together in flight.
        float flex = smooth((43 - (p.chest.x - p.hip.x)) / 18) * smooth((min(p.hip.z, p.chest.z) - 16) / 10);
        return rig.ArchedTorso(hipRadius, chestRadius, dorsal, 1 + 3 * flex, .44f);
    }

    public override void Muzzle(Rig rig) => rig.Muzzle(10, 23, -7, 3.2f, 5);

    public override void Ear(Rig rig, float side, float size, float time)
    {
        ref readonly var p = ref rig.pose;
        float back = clamp01(p.earBack + p.tuck);
        float swing = clamp(p.earSwing + p.tuck - side * p.headRoll, -.2f, 1);
        float h = size * (1 - .45f * p.tuck);
        var baseEar = rig.H(-2, side * 9, 8);
        var lower = rig.H(-2 - 4 * back * h, side * (11 + 2 * back), 10 + 9 * h);
        var upper = lower + (rig.Up * (9 - 4 * back) + rig.Left * (3 * side) - rig.Forward * (1 + 7 * back)) * (h * rig.HeadScale);
        var tip = upper + (rig.Up * (9 - 6 * swing) + rig.Left * (2 * side) - rig.Forward * (1 + 9 * swing)) * (h * rig.HeadScale);
        rig.Add(baseEar, 10, lower, 8, Part.ear, 5, rig.Forward, 0, .35f, side);
        rig.Add(lower, 8, upper, 5, Part.ear, 4, rig.Forward, .35f, .7f, side);
        rig.Add(upper, 5, tip, 1.4f + 2 * p.tuck, Part.ear, 3, rig.Forward, .7f, 1, side);
    }

    public override void Legs(Rig rig)
    {
        ref readonly var p = ref rig.pose;
        for (int i = 0; i < 4; i++)
        {
            float side = i % 2 == 0 ? 1 : -1;
            var pad = i switch { 0 => p.fl, 1 => p.fr, 2 => p.hl, _ => p.hr };
            float fold = Forepaw.Fold(pad.z);
            var toe = pad + Forepaw.Offset(fold, side);
            if (i < 2)
            {
                var shoulder = p.chest + new V3(1, side * 6, -2);
                var elbow = V3.Mix(shoulder, pad, .43f) + new V3(-4 - 3 * fold, side, 0);
                var wrist = V3.Mix(shoulder, pad, .78f) + new V3(1 + 4 * fold, 0, 1);
                rig.JointedLeg(shoulder, elbow, wrist, pad, toe, true, 6.8f, 5, 3.6f, 4.9f, Forepaw.Radius);
            }
            else
            {
                var hip = p.hip + new V3(0, side * 6, 0);
                var knee = V3.Mix(hip, pad, .4f) + new V3(7 + 2 * fold, side, -1);
                var hock = V3.Mix(hip, pad, .72f) + new V3(-6, 0, 1 + 2 * fold);
                rig.JointedLeg(hip, knee, hock, pad, toe, false, 8.8f, 6.4f, 4, 5, 4.3f);
            }
        }
    }

    public override V2[] Tail(Rig rig, Style style, float time)
    {
        const int count = 20;
        ref readonly var p = ref rig.pose;
        float length = 56 * clamp(style.tail, .4f, 1.3f) * (1 - .62f * p.tuck);
        float segment = length / count;
        float fullness = (2.9f + 3.6f * (clamp(style.fluff, .8f, 3) - 1)) * min(1, length / 40);
        float Radius(float u) => 5.4f - 3.1f * u * u + fullness * sin(PI * u * (.75f + .25f * u));
        float stretch = 1 + p.squash;
        var root = p.hip + p.tailBase;
        float radius = Radius(0);
        if (!rig.rolling) root.z = max(root.z, (radius - p.lift) / stretch);
        float sag = .74f * smooth((root.z - 12) / 20) * min(1, length / 50);
        var guide = new V2[count + 2];
        guide[0] = rig.Flat(p.hip); guide[1] = rig.Flat(root);
        for (int i = 0; i < count; i++)
        {
            float u = (float)i / count, v = (float)(i + 1) / count, t = (u + v) * .5f;
            var (sway, rise) = rig.tailMotion?.Bend(t, length) ?? default;
            float up = p.tailUp - sag * sin(PI * t) + (2.8f + 3 * p.tuck) * p.tailCurl * smooth(t) + rise;
            float side = p.tailSide + 5 * p.tailSideCurl * smooth(t) + sway + p.tailWave * t * sin(time * 2.3f - 3 * t);
            float r = Radius(v);
            // Slide along the ground without shortening the chain. The thick
            // middle of the brush needs more clearance than the tapered tip.
            float dz = segment * sin(up);
            if (!rig.rolling) dz = max(dz, (r - p.lift) / stretch - root.z);
            float run = MathF.CopySign(MathF.Sqrt(max(0, segment * segment - dz * dz)), cos(up));
            var next = root + new V3(-run * cos(side), run * sin(side), dz);
            rig.Add(root, radius, next, r, Part.tail, i == 0 ? 5 : 1, new V3(-1, 0, 0), u, v);
            guide[i + 2] = rig.Flat(next);
            root = next; radius = r;
        }
        return guide;
    }
}
