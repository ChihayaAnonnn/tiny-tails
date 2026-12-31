using static M;

sealed class DogRig : AnimalRig
{
    public override float MovementRate => 43;
    public override WindowProfile Window { get; } = new(Reach: 54, Height: 30, Spring: 39,
        Stride: 42, Stance: .58f, Width: 9, Spread: 9);
    protected override PawShape Forepaw => new(5, 4.8f, 3, Travel: 12);

    protected override void BraceSide(ref Pose p, float phase, WindowPose contact)
    {
        // Drive with the chest on short strides. Backpedalling drops the rump,
        // chin up, with the floppy ears trailing the rebound of the head.
        float push = max(0, contact.Load), pull = max(0, -contact.Load);
        float hit = contact.Impact, effort = abs(contact.Load), beat = phase * 2 * PI;
        float wag = sin(beat) * contact.Step, bounce = sin(2 * beat - .7f) * contact.Step;
        float lean = 11 * push - 10 * pull + 4 * hit;
        p.hip = new V3(-15, 3 * wag, 27 + 3 * bounce - 8 * pull);
        p.chest = new V3(7 + lean, -2 * wag, 42 - 13 * push + 4 * pull + 2 * bounce - 5 * hit);
        p.head = new V3(9 + .75f * lean, -2 * wag, 67 - 9 * push + 6 * pull + 3 * bounce - 6 * hit);
        p.headYaw = -.36f * contact.Side;
        p.headPitch = .13f - .2f * push + .29f * pull - .16f * hit;
        p.headRoll = .13f * wag;
        p.earBack = .25f + .46f * push + .2f * pull - .24f * bounce + .36f * hit;
        p.eyeOpen = 1 - .18f * effort - .48f * max(0, hit);
        p.mouth = .12f + .55f * effort + .09f * bounce;
        p.tailUp = .86f + .36f * push - .43f * pull + .14f * bounce;
        p.tailSide = -.48f * wag;
        p.tailCurl = .2f + .12f * effort;
        p.squash = -.058f * hit;
        p.hl = new V3(-17, 10, 5) + Window.Footfall(phase, 12) * contact.Step;
        p.hr = new V3(-17, -10, 5) + Window.Footfall(phase + .5f, 12) * contact.Step;
    }

    public override Pose Rest(float time) => new Pose
    {
        hip = new V3(-19, 0, 32), chest = new V3(13, 0, 35), head = new V3(25, 0, 55),
        fl = new V3(16, 8, 5), fr = new V3(16, -8, 5),
        hl = new V3(-22, 9, 5), hr = new V3(-22, -9, 5),
        hipR = 13, chestR = 15, eyeOpen = 1, headPitch = .17f,
        headRoll = .08f * sin(time * 2), tailBase = new V3(-10, 0, 6), tailUp = .52f
    };

    public override void Move(ref Pose p, float phase, Act act)
    {
        float w = phase * 2 * PI;
        if (act == Act.run)
        {
            // Gallop: the leading paw lands just after its partner. Gather
            // under the belly, then extend the back in the suspension phase.
            p.fl += Pose.Stride(phase, 19, 14, .31f);
            p.fr += Pose.Stride(phase - .09f, 19, 14, .31f);
            p.hl += Pose.Stride(phase - .41f, 19, 12, .31f);
            p.hr += Pose.Stride(phase - .50f, 19, 12, .31f);
            float extend = cos(w + .7f), spring = sin(w);
            p.hip = new V3(-18 - 4 * extend, 0, 30 + 4 * spring);
            p.chest = new V3(13 + 4 * extend, 0, 32 - 4 * spring);
            p.head = new V3(29 + 4 * extend, 0, 49 - 3 * sin(w - .5f));
            p.headPitch = .1f - .12f * spring;
            p.earBack = .6f + .25f * extend;
            p.tailUp = .25f + .15f * spring;
            p.squash = -.045f * extend;
        }
        else
        {
            // A light diagonal trot.
            p.fl += Pose.Stride(phase, 12, 10, .54f);
            p.fr += Pose.Stride(phase + .5f, 12, 10, .54f);
            p.hl += Pose.Stride(phase + .52f, 12, 8, .54f);
            p.hr += Pose.Stride(phase + .02f, 12, 8, .54f);
            p.hip.z -= 1.8f * sin(2 * w);
            p.chest.z -= 2.2f * sin(2 * w);
            p.head.z -= 1.5f * sin(2 * w - .65f);
            p.headRoll = .06f * sin(w);
            p.earBack = .2f - .16f * sin(2 * w - .8f);
            if (act == Act.drag)
            {
                Bow(ref p);
                p.fl = new V3(32, 6, 6); p.fr = new V3(32, -6, 6);
            }
        }
    }

    public override void Sit(ref Pose p, float time)
    {
        float breath = sin(time * 2.6f);
        p.hip = new V3(-12, 0, 15); p.chest = new V3(6, 0, 37 + .6f * breath);
        p.head = new V3(12, 0, 60 + breath);
        p.headRoll = .14f * sin(time * 1.7f);
        p.fl = new V3(14, 8, 5); p.fr = new V3(14, -8, 5);
        p.hl = new V3(-3, 13, 5); p.hr = new V3(-3, -13, 5);
        p.tailBase = new V3(-10, 0, -6); p.tailUp = -.09f;
        p.tailSide = .76f; p.tailSideCurl = .12f;
    }

    public override void Loaf(ref Pose p, float time)
    {
        p.hip = new V3(-16, 0, 13); p.chest = new V3(9, 0, 14 + .6f * sin(time * 1.8f));
        p.head = new V3(26, 2, 23); p.headPitch = -.13f; p.headRoll = .16f;
        p.fl = new V3(31, 9, 5); p.fr = new V3(29, -9, 5);
        p.hl = new V3(-10, 11, 5); p.hr = new V3(-10, -11, 5);
        p.tailBase = new V3(-10, 0, -5); p.tailUp = -.1f; p.tailSide = .9f; p.tailSideCurl = .32f;
    }

    public override void Bow(ref Pose p)
    {
        p.hip.z = 36; p.chest = new V3(13, 0, 17); p.head = new V3(27, 0, 36);
        p.fl = new V3(37, 9, 5); p.fr = new V3(37, -9, 5);
        p.tailUp = .92f;
    }

    public override void FinishPose(ref Pose p, Act act, float time)
    {
        p.earSwing = p.earBack + p.squash * 2;
        if (act is Act.sleep or Act.roll or Act.fall || p.rollX > 0) return;
        // The base leads the wag. The tip curves back as the base reverses.
        float wag = act switch
        {
            Act.play or Act.stretch or Act.purr => .65f,
            Act.idle or Act.walk => .48f,
            Act.sit or Act.loading => .27f,
            _ => .22f
        };
        float angle = time * 10 + .45f * sin(time * 2);
        p.tailSide += wag * sin(angle);
        p.tailSideCurl -= wag * .18f * cos(angle);
    }

    public override void Muzzle(Rig rig) => rig.Muzzle(10, 19, -7, 7, 5);

    public override void Legs(Rig rig)
    {
        ref readonly var pose = ref rig.pose;
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            float side = i % 2 == 0 ? 1 : -1;
            var pad = i switch { 0 => pose.fl, 1 => pose.fr, 2 => pose.hl, _ => pose.hr };
            float fold = Forepaw.Fold(pad.z);
            if (front)
            {
                var shoulder = pose.chest + new V3(1, side * 8, -2);
                var elbow = V3.Mix(shoulder, pad, .42f) + new V3(-5 - 2 * fold, side, 0);
                var wrist = V3.Mix(shoulder, pad, .78f) + new V3(1 + 4 * fold, 0, 0);
                var toe = pad + Forepaw.Offset(fold, side);
                rig.JointedLeg(shoulder, elbow, wrist, pad, toe, true, 8, 6.2f, 4.5f, 5.5f, Forepaw.Radius);
            }
            else
            {
                // The stifle points forward and the hock trails the pad.
                var hip = pose.hip + new V3(0, side * 8, 0);
                var knee = V3.Mix(hip, pad, .4f) + new V3(7 + 2 * fold, side, -1);
                var hock = V3.Mix(hip, pad, .73f) + new V3(-5, 0, 1 + 2 * fold);
                var toe = pad + new V3(5 - 2 * fold, 0, -3 * fold);
                rig.JointedLeg(hip, knee, hock, pad, toe, false, 10, 7.5f, 4.9f, 5.6f, 5);
            }
        }
    }

    public override void Ear(Rig rig, float side, float size, float time)
    {
        ref readonly var pose = ref rig.pose;
        float back = clamp01(pose.earBack + pose.tuck);
        float swing = clamp(pose.earSwing - pose.headRoll * side, -.3f, 1);
        float angle = swing * 1.22f;
        var root = rig.H(-2, side * 12, 12);
        var fold = rig.H(-3 - 4 * back, side * 19, 10 + 3 * back);
        var mid = fold + (rig.Left * (3 * side) - rig.Forward * (8 * back) - rig.Up * (10 - 4 * back)) * (size * rig.HeadScale);
        var tip = mid - (rig.Forward * sin(angle) + rig.Up * cos(angle)) * (11 * size * rig.HeadScale);
        rig.Add(root, 6, fold, 7 * size, Part.ear, 3, rig.Forward, 0, .3f, side);
        rig.Add(fold, 7 * size, mid, 8 * size, Part.ear, 2, rig.Forward, .3f, .65f, side);
        rig.Add(mid, 8 * size, tip, 5.6f * size, Part.ear, 2, rig.Forward, .65f, 1, side);
    }

    public override V2[] Tail(Rig rig, Style style, float time)
    {
        const int count = 12;
        ref readonly var pose = ref rig.pose;
        var root = pose.hip + pose.tailBase;
        var guide = new V2[count + 2];
        guide[0] = rig.Flat(pose.hip); guide[1] = rig.Flat(root);
        float length = 41 * style.tail * (1 - .65f * pose.tuck) / count;
        float thickness = 6.5f + (style.fluff - 1) * 2.5f, radius = thickness;
        for (int i = 0; i < count; i++)
        {
            float u = (float)i / count, v = (float)(i + 1) / count;
            float up = pose.tailUp + (.42f + 3 * pose.tailCurl) * u - .36f * sin(u * PI);
            up = rig.TailUnderCape(up, i * length);
            float side = pose.tailSide + pose.tailSideCurl * u * 5;
            var next = root + new V3(-cos(up) * cos(side), cos(up) * sin(side), sin(up)) * length;
            if (!rig.rolling) next.z = max(next.z, 5);
            float r = thickness - 3.8f * v * v;
            rig.Add(root, radius, next, r, Part.tail, i == 0 ? 5 : 1, t0: u, t1: v);
            root = next; radius = r;
            guide[i + 2] = rig.Flat(root);
        }
        return guide;
    }
}
