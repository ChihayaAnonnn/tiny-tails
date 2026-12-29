using static M;

sealed class CatRig : AnimalRig
{
    public override float MovementRate => 46;
    public override TailMotion CreateTailMotion() => new TailMotion(28, 19);

    protected override void Walk(ref Pose p, float phase)
    {
        // Four beats. Each hind paw follows the front paw on the same track.
        p.fl += Pose.Stride(phase, 15, 8, .61f);
        p.fr += Pose.Stride(phase + .5f, 15, 8, .61f);
        p.hl += Pose.Stride(phase + .22f, 15, 7, .61f);
        p.hr += Pose.Stride(phase + .72f, 15, 7, .61f);
        float w = phase * 2 * PI;
        p.chest.y = -1.6f * sin(w); p.hip.y = 1.6f * sin(w + .7f);
        p.chest.z += 1.3f * cos(2 * w); p.hip.z -= 1.5f * cos(2 * w - .4f);
        p.head += new V3(1 + sin(2 * w), 0, .7f * cos(2 * w - .6f) - 2);
        p.headRoll = .045f * sin(w);
        p.tailSide = .24f * sin(w - .6f); p.tailUp += .06f * cos(2 * w);
        p.tailWave = .12f;
    }

    protected override void Run(ref Pose p, float phase)
    {
        // The hind pair passes outside the tucked wrists before pushing off.
        p.fl += Pose.Stride(phase, 19, 13, .29f);
        p.fr += Pose.Stride(phase - .065f, 19, 13, .29f);
        p.hl += Pose.Stride(phase - .47f, 20, 12, .29f);
        p.hr += Pose.Stride(phase - .53f, 20, 12, .29f);
        float w = (phase - .9f) * 2 * PI, reach = cos(w), pitch = sin(w);
        float gather = (1 - reach) * .5f;
        p.hl.y += 3 * gather; p.hr.y -= 3 * gather;
        p.hip = new V3(-17 - 6 * reach, 0, 32 + 4 * pitch);
        p.chest = new V3(12 + 5 * reach, 0, 31 - 4 * pitch);
        p.head = new V3(27 + 5 * reach, 0, 50 - 3 * sin(w - .35f));
        p.hipR = 13.5f; p.chestR = 12.5f;
        p.headPitch = .14f - .11f * pitch; p.earBack = .4f + .16f * reach;
        p.tailUp = .52f - .18f * pitch; p.tailCurl = .065f + .05f * gather;
        p.squash = -.04f * reach;
    }

    public override void Purr(ref Pose p, float time, float phase)
    {
        // Knead with alternating forepaws and keep the hind feet planted.
        float knead = sin(time * 12);
        p.fl += new V3(4 - 2 * knead, 0, 9 * max(0, knead));
        p.fr += new V3(4 + 2 * knead, 0, 9 * max(0, -knead));
        p.chest += new V3(1, -2 * knead, -4);
        p.head.z -= 5; p.headPitch = .15f; p.headRoll = .11f * knead;
    }

    public override void Tap(ref Pose p, Act act, float elapsed)
    {
        base.Tap(ref p, act, elapsed);
        if (elapsed >= .3f || act == Act.bothPaws) return;
        float side = act == Act.leftPaw ? 1 : -1;
        p.chest.y = side * (elapsed < .07f ? -2 : 2);
        p.headRoll = -.1f * side;
        p.tailSide -= .2f * side;
    }

    public override void FinishPose(ref Pose p, Act act, float time) => p.earSwing = p.earBack;

    public override V3 Torso(Rig rig, float hipRadius, float chestRadius, V3 dorsal)
    {
        ref readonly var p = ref rig.pose;
        float flex = smooth((38 - (p.chest.x - p.hip.x)) / 20) * smooth((min(p.chest.z, p.hip.z) - 23) / 7);
        return rig.ArchedTorso(hipRadius, chestRadius, dorsal, 1 + 5.5f * flex, .46f);
    }

    public override void Legs(Rig rig)
    {
        ref readonly var p = ref rig.pose;
        for (int i = 0; i < 4; i++)
        {
            var pad = i switch { 0 => p.fl, 1 => p.fr, 2 => p.hl, _ => p.hr };
            float side = i % 2 == 0 ? 1 : -1;
            float fold = clamp01((pad.z - 5) / 11);
            var toe = pad + new V3(4 - 2 * fold, 0, -3 * fold);
            if (i < 2)
            {
                // The shoulder blade slides over the ribs as the paw reaches.
                float reach = clamp((pad.x - p.chest.x) / 18, -1, 1);
                var shoulder = p.chest + new V3(3 * reach, side * 6, -2 + 2 * fold);
                var elbow = V3.Mix(shoulder, pad, .43f) + new V3(-4 - 3 * fold, side, 0);
                var wrist = V3.Mix(shoulder, pad, .78f) + new V3(1 + 4 * fold, 0, .5f);
                rig.JointedLeg(shoulder, elbow, wrist, pad, toe, true, 8, 6.4f, 4.7f, 5.9f, 5.4f);
            }
            else
            {
                var hip = p.hip + new V3(0, side * 7, -1);
                float extend = clamp01((hip.x - pad.x) / 17);
                var knee = V3.Mix(hip, pad, .4f) + new V3(7 + 2 * fold - 3 * extend, side, -1);
                var hock = V3.Mix(hip, pad, .74f) + new V3(-5 - fold + 3 * extend, 0, 1 + 3 * fold);
                rig.JointedLeg(hip, knee, hock, pad, toe, false, 9.8f, 7.4f, 4.9f, 6, 5.5f);
            }
        }
    }
}
