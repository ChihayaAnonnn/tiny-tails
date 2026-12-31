using static M;

sealed class BearRig : AnimalRig
{
    public override float MovementRate => 37;
    public override float CadenceScale => .83f;
    public override WindowProfile Window { get; } = new(Reach: 57, Height: 33, Spring: 26,
        Stride: 60, Stance: .68f, Width: 11, Spread: 10);
    protected override PawShape Forepaw => new(6.5f, 5, 0, Travel: 9, Drop: 2, Splay: 1, Ground: 6);

    protected override void BraceSide(ref Pose p, float phase, WindowPose contact)
    {
        // Shift the whole ribcage over a supporting leg. Both feet stay down
        // briefly at each transfer, with a second, deeper sink on a hard stop.
        float push = max(0, contact.Load), pull = max(0, -contact.Load);
        float beat = phase * 2 * PI, hit = contact.Impact;
        float shift = sin(beat - .55f) * contact.Step;
        float sink = (1 + cos(2 * beat - .8f)) * contact.Step + 6 * abs(hit);
        float lean = 8 * push - 11 * pull + 6 * hit;
        p.hip = new V3(-10 + 5 * push, 4 * shift, 26 - 6 * pull - sink);
        p.chest = new V3(5 + lean, 3 * shift, 48 - 8 * push + 4 * pull - 1.3f * sink);
        p.head = new V3(6 + .76f * lean, 2 * shift, 75 - 6 * push + 4 * pull - 1.5f * sink);
        p.headPitch = .09f - .21f * push + .21f * pull - .16f * hit;
        p.headRoll = -.09f * shift;
        p.headYaw = -.35f * contact.Side;
        p.earBack = .1f + .45f * abs(contact.Load) + .35f * abs(hit);
        p.eyeOpen = 1 - .35f * abs(contact.Load) - .58f * abs(hit);
        p.mouth = .38f * smooth((abs(contact.Load) - .35f) * 2);
        p.squash = -.09f * abs(hit);
        p.hl = new V3(-13, 13, 6) + Window.Footfall(phase, 6) * contact.Step;
        p.hr = new V3(-13, -13, 6) + Window.Footfall(phase + .5f, 6) * contact.Step;
    }

    public override Pose Rest(float time) => new Pose
    {
        hip = new V3(-15, 0, 27), chest = new V3(12, 0, 30), head = new V3(24, 0, 49),
        fl = new V3(15, 11, 6), fr = new V3(15, -11, 6),
        hl = new V3(-17, 12, 6), hr = new V3(-17, -12, 6),
        hipR = 16, chestR = 17, eyeOpen = 1, headPitch = .18f,
        headRoll = .045f * sin(time * 1.7f)
    };

    public override void Move(ref Pose p, float phase, Act act)
    {
        // A lateral sequence: each hind foot lands before the front foot
        // on the same side. The shoulders carry most of the weight.
        bool run = act == Act.run;
        float reach = run ? 15 : 9, lift = run ? 9 : 6;
        float contact = run ? .46f : .68f;
        p.fl += Pose.Stride(phase, reach, lift, contact);
        p.fr += Pose.Stride(phase + .5f, reach, lift, contact);
        p.hl += Pose.Stride(phase + .2f, reach, lift - 1, contact);
        p.hr += Pose.Stride(phase + .7f, reach, lift - 1, contact);
        float w = phase * 2 * PI, sway = sin(w), load = sin(2 * w);
        p.chest.y = 3 * sway; p.hip.y = 2.5f * sin(w + 1.25f);
        p.chest.z -= (run ? 3 : 1.6f) * load;
        p.hip.z -= (run ? 2 : 1.2f) * sin(2 * w + 2.5f);
        p.head = new V3(run ? 29 : 26, 2 * sway, (run ? 43 : 48) - 2 * sin(2 * w - .65f));
        p.headRoll = -.11f * sway;
        p.squash = -(run ? .045f : .02f) * load;
        if (act == Act.drag)
        {
            Bow(ref p);
            p.fl = new V3(32, 8, 6); p.fr = new V3(32, -8, 6);
        }
    }

    public override void Sit(ref Pose p, float time)
    {
        // Weight on the rump, hind soles forward, forepaws over the belly.
        float breath = sin(time * 1.9f);
        p.hip = new V3(-6, 0, 19); p.chest = new V3(0, 0, 39 + .6f * breath);
        p.head = new V3(7, 0, 61 + breath);
        p.fl = new V3(20, 12, 23 + breath); p.fr = new V3(20, -12, 23 + breath);
        p.hl = new V3(12, 15, 7); p.hr = new V3(12, -15, 7);
    }

    public override void Loaf(ref Pose p, float time)
    {
        p.hip = new V3(-14, 0, 18); p.chest = new V3(9, 0, 18 + .8f * sin(time * 1.55f));
        p.head = new V3(25, 0, 25); p.headPitch = -.16f; p.headRoll = -.14f;
        p.fl = new V3(26, 9, 6); p.fr = new V3(26, -9, 6);
        p.hl = new V3(-11, 12, 6); p.hr = new V3(-11, -12, 6);
    }

    public override void Bow(ref Pose p)
    {
        p.hip.z = 30; p.chest = new V3(10, 0, 21); p.head = new V3(25, 0, 36);
        p.fl = new V3(33, 11, 6); p.fr = new V3(33, -11, 6);
    }

    public override void FinishPose(ref Pose p, Act act, float time)
    {
        // Keep the broad ribcage through shared actions such as playing
        // with a toy. Let the shoulders sink when a heavy paw lands.
        p.chestR = max(p.chestR, 17);
        p.hipR = max(p.hipR, 16);
        if (act == Act.idle) p.chest.z += .65f * sin(time * 1.9f);
        if (act is Act.leftPaw or Act.rightPaw or Act.bothPaws)
        {
            float load = clamp01(-p.squash * 9);
            p.chest.z -= 3 * load; p.head.z -= 4 * load;
            p.chest.y += act == Act.leftPaw ? 3 * load : act == Act.rightPaw ? -3 * load : 0;
            p.lift *= .55f;
        }
    }

    public override void Muzzle(Rig rig) => rig.Muzzle(9, 15, -6, 7, 3);

    public override V2[] Tail(Rig rig, Style style, float time) =>
        rig.ShortTail(style, 4, new V3(-3, rig.pose.tailSide * 2, 2 + rig.pose.tailUp), Part.tail);

    public override void Legs(Rig rig)
    {
        ref readonly var pose = ref rig.pose;
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            float side = i % 2 == 0 ? 1 : -1;
            var pad = i switch { 0 => pose.fl, 1 => pose.fr, 2 => pose.hl, _ => pose.hr };
            // Heel and toes share the ground. Roll onto the toes before lifting.
            float lift = Forepaw.Fold(pad.z);
            var root = front ? pose.chest + new V3(1, 11 * side, 0) : pose.hip + new V3(-1, 11 * side, 0);
            var joint = V3.Mix(root, pad, .52f) + new V3(front ? -4 : 5, 2 * side, 0);
            var heel = pad + new V3(front ? -3 : -6, 0, (front ? 3 : 1) + lift * 4);
            var toe = pad + Forepaw.Offset(lift, side);
            rig.JointedLeg(root, joint, heel, pad, toe, front, 11, 9.5f, 7, 7.5f, Forepaw.Radius);
        }
    }

    public override void Ear(Rig rig, float side, float size, float time)
    {
        ref readonly var pose = ref rig.pose;
        float tuck = clamp01(pose.earBack + pose.tuck);
        float tilt = .8f * sin(time * 2.4f + side) - 3 * tuck;
        var basePoint = rig.H(-2, side * 12, 12);
        var rim = rig.H(-3 - 4 * tuck, side * (15 - tilt * .3f), 18 + tilt);
        rig.Add(basePoint, 6 * size, rim, 7.6f * size, Part.ear, 2, rig.Forward, side: side);
    }
}
