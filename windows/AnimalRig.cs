using System.Collections.Frozen;
using System.Collections.Generic;
using static M;

/// One stateless strategy per species, shared by the desktop, Studio and exports.
/// Only Animator owns the current pose, velocities and animation clocks.
static class RigRegistry
{
    static readonly FrozenDictionary<Animal, AnimalRig> rigs = new Dictionary<Animal, AnimalRig>
    {
        [Animal.cat] = new CatRig(),
        [Animal.fox] = new FoxRig(),
        [Animal.bunny] = new RabbitRig(),
        [Animal.bear] = new BearRig(),
        [Animal.dog] = new DogRig(),
        // Stickers use the default motion and effect anchors but draw their own image.
        [Animal.picture] = new PictureRig()
    }.ToFrozenDictionary();

    public static AnimalRig For(Animal species) => rigs[species];
}

// Use the same toe geometry when drawing a bent wrist and solving for contact.
readonly record struct PawShape(float Radius, float Length, float Shorten, float Travel = 11,
    float Drop = 3, float Splay = 0, float Ground = 5)
{
    public float Fold(float z) => clamp01((z - Ground) / Travel);
    public V3 Offset(float fold, float side) => new(Length - Shorten * fold, Splay * side, -Drop * fold);

    public V3 Wrist(V3 tip, float side)
    {
        // Invert the same linear toe fold even when landing on a low sill.
        float fold = clamp01((tip.z - Ground) / (Travel - Drop));
        return tip - Offset(fold, side);
    }
}

/// The shared four-legged gait and poses. Each animal overrides only the
/// motions and body parts that differ from these defaults.
abstract class AnimalRig
{
    public virtual float CadenceScale => 1;
    public virtual float MovementRate => 34;
    public virtual float EarResponse => .5f;
    public virtual TailMotion CreateTailMotion() => null;
    public virtual bool ShouldResetPhase(Act previous, Act next, bool restart) => false;
    public virtual bool ShouldMirrorTail(Act act) => act is Act.sit or Act.loading or Act.sleep;

    public virtual Pose Rest(float time) => Pose.Rest;
    public virtual void FinishPose(ref Pose p, Act act, float time) { }
    public virtual WindowProfile Window => null;
    public bool CanBrace => Window != null;
    protected virtual PawShape Forepaw => default;
    protected virtual void BraceSide(ref Pose p, float phase, WindowPose contact) { }

    public void Brace(ref Pose p, float phase, WindowPose contact)
    {
        float x = contact.X * contact.Side - 7;
        p.fl = new V3(x, Window.Width, contact.Y + 10 + 6 * contact.Side);
        p.fr = new V3(x, -Window.Width, contact.Y + 10 - 6 * contact.Side);
        BraceSide(ref p, phase, contact);
    }

    public void Plant(ref Pose p, ref Pose velocity, Pose goal, float heading, WindowPose contact)
    {
        float grip = contact.Grip;
        if (contact.Side == 0)
        {
            // Keep the pointer drag's gait and body springs. Only the two
            // leading paws need to meet the window instead of a single point.
            var projection = new Rig.Projection(p, heading);
            float sign = contact.Edge == WindowEdge.Top ? 1 : -1;
            V3 Wrist(V3 pad, float side)
            {
                var toe = pad + Forepaw.Offset(Forepaw.Fold(pad.z), side);
                float x = contact.X + sign * side * (Window.Width + 1);
                float y = contact.Y + sign * Forepaw.Radius;
                return Forepaw.Wrist(projection.Pin(toe, x, y), side);
            }
            p.fl = V3.Mix(p.fl, Wrist(goal.fl, 1), grip);
            p.fr = V3.Mix(p.fr, Wrist(goal.fr, -1), grip);
        }
        else
        {
            ReachSide(ref p, heading, contact, grip);
            p.hl = V3.Mix(p.hl, goal.hl, grip);
            p.hr = V3.Mix(p.hr, goal.hr, grip);
            velocity.hl *= 1 - grip; velocity.hr *= 1 - grip;
        }
        velocity.fl *= 1 - grip; velocity.fr *= 1 - grip;
    }
    void ReachSide(ref Pose p, float heading, WindowPose contact, float grip)
    {
        float scale = 1 - p.squash * .5f, c = cos(heading), s = sin(heading);
        if (abs(c) < .8f) return;
        float stretch = 1 + p.squash, lift = p.lift;
        V3 Wrist(float side)
        {
            float y = side * (Window.Width + Forepaw.Splay);
            float x = (contact.X * contact.Side - Forepaw.Radius) / (scale * abs(c)) + y * s / c;
            float depth = scale * (x * s + y * c);
            float height = contact.Y + side * contact.Side * Window.Spread;
            float z = (Rig.HeightAt(height, depth) - lift) / stretch;
            return Forepaw.Wrist(new V3(x, y, z), side);
        }
        p.fl = V3.Mix(p.fl, Wrist(1), grip);
        p.fr = V3.Mix(p.fr, Wrist(-1), grip);
    }

    public virtual void Sleep(ref Pose p, float time, float elapsed)
    {
        if (elapsed < .45f) Sit(ref p, time);
        else Loaf(ref p, time);
    }

    public virtual void Move(ref Pose p, float phase, Act act)
    {
        if (act == Act.run) { Run(ref p, phase); return; }
        Walk(ref p, phase);
        if (act != Act.drag) return;
        Bow(ref p);
        p.hip = new V3(-13, 0, 35); p.chest = new V3(15, 0, 24); p.head = new V3(25, 0, 41);
        p.fl = new V3(32, 5, 7); p.fr = new V3(32, -5, 7);
    }

    protected virtual void Walk(ref Pose p, float phase)
    {
        float a = 11, w = phase * 2 * PI;
        p.fl += Pose.Stride(phase, a, 8); p.hr += Pose.Stride(phase + 0.08f, a, 7); p.fr += Pose.Stride(phase + 0.5f, a, 8); p.hl += Pose.Stride(phase + 0.58f, a, 7);
        float bob = sin(w * 2) * 1.6f;
        p.hip.z += bob; p.chest.z -= bob * 0.6f; p.head.z -= bob * 0.5f; p.head.x += sin(w * 2 + 0.6f) * 0.9f;
        p.hip.y = sin(w) * 1.2f; p.chest.y = -sin(w) * 1;
        p.tailUp = 0.95f + sin(w * 2) * 0.07f; p.tailSide = sin(w) * 0.32f; p.tailCurl = 0.15f; p.tailWave = 0.14f; p.squash = sin(w * 2 + 0.5f) * 0.022f; p.headRoll = sin(w) * 0.045f;
    }

    protected virtual void Run(ref Pose p, float phase)
    {
        float w = phase * 2 * PI, s = sin(w), c = cos(w);
        p.hip = new V3(-18 - s * 4, 0, 29 + c * 4); p.chest = new V3(12 + s * 4, 0, 30 - c * 3); p.head = new V3(27 + s * 3, 0, 50 - c * 2.5f);
        p.lift = max(0, s) * 7;
        p.fl = new V3(14 + s * 20, 6, 5 + max(0, c) * 9); p.fr = new V3(14 + sin(w - 0.5f) * 20, -6, 5 + max(0, cos(w - 0.5f)) * 9);
        p.hl = new V3(-17 - s * 19, 6.5f, 5 + max(0, -c) * 7); p.hr = new V3(-17 - sin(w - 0.4f) * 19, -6.5f, 5 + max(0, -cos(w - 0.4f)) * 7);
        p.squash = s * 0.05f; p.tailUp = 0.6f + c * 0.2f; p.tailCurl = 0.07f + s * 0.05f; p.tailWave = 0.16f; p.earBack = 0.35f; p.hipR = 13.5f; p.chestR = 12.5f;
    }

    public virtual void Sit(ref Pose p, float time)
    {
        float b = sin(time * 2.1f);
        p.hip = new V3(-8, 0, 17); p.chest = new V3(4, 0, 38 + b * 0.5f); p.head = new V3(9, 0, 63 + b * 0.8f); p.hipR = 18.5f + b * 0.2f; p.chestR = 14.5f;
        p.fl = new V3(12, 5, 5); p.fr = new V3(12, -5, 5); p.hl = new V3(5, 11, 5); p.hr = new V3(5, -11, 5);
        p.tailBase = new V3(-13, 0, -10); p.tailUp = -0.1f; p.tailCurl = 0.07f + max(0, sin(time * 1.3f)) * 0.09f;
        p.tailSide = 0.85f + sin(time * 0.9f) * 0.12f; p.tailSideCurl = 0.25f + sin(time * 0.9f - 0.8f) * 0.07f; p.tailWave = 0;
    }

    public virtual void Loaf(ref Pose p, float time)
    {
        float b = sin(time * 1.6f);
        p.hip = new V3(-12, 0, 15 + b * 0.5f); p.chest = new V3(6, 0, 14); p.head = new V3(17, 3, 20 + b * 0.5f); p.hipR = 16 + b * 0.5f; p.chestR = 14;
        p.fl = new V3(14, 7, 5); p.fr = new V3(14, -7, 5); p.hl = new V3(-6, 11, 5); p.hr = new V3(-6, -11, 5);
        p.headPitch = 0.1f; p.headRoll = 0.13f; p.tailBase = new V3(-13, 0, -9); p.tailUp = 0; p.tailCurl = 0; p.tailSide = 1; p.tailSideCurl = 0.42f; p.tailWave = 0;
    }

    public virtual void Bow(ref Pose p)
    {
        p.hip = new V3(-14, 0, 37); p.chest = new V3(15, 0, 19); p.head = new V3(24, 0, 34); p.headPitch = 0.2f;
        p.fl = new V3(35, 6, 5); p.fr = new V3(35, -6, 5); p.tailUp = 1.2f; p.tailCurl = 0.1f;
    }

    public virtual void Tap(ref Pose p, Act act, float elapsed)
    {
        bool both = act == Act.bothPaws;
        if (elapsed < .07f)
        {
            p.squash = .07f;
            if (both)
            {
                p.lift = 9; p.fl = new V3(29, 6, 26); p.fr = new V3(29, -6, 26);
                p.chest.z += 6; p.head.z += 5;
            }
            else
            {
                p.chest.z += 4; p.head += new V3(-2, 0, 4);
                if (act == Act.leftPaw) p.fl = new V3(25, 7, 32);
                else p.fr = new V3(25, -7, 32);
            }
        }
        else if (elapsed < .3f)
        {
            p.chest = new V3(16, 0, 26); p.head = new V3(28, 0, 45); p.headPitch = .05f;
            if (both || act == Act.leftPaw) p.fl = new V3(32, 4, 5);
            if (both || act == Act.rightPaw) p.fr = new V3(32, -4, 5);
            p.tailUp = 1.5f; p.squash = both ? -.12f : -.07f;
        }
    }

    public virtual void Purr(ref Pose p, float time, float phase)
    {
        p.head.y = sin(time * 40) * .5f; p.hip.y = -sin(time * 40) * .5f; p.headPitch = .22f;
        p.fl += Pose.Stride(phase, 3, 4); p.hr += Pose.Stride(phase, 3, 4);
        p.fr += Pose.Stride(phase + .5f, 3, 4); p.hl += Pose.Stride(phase + .5f, 3, 4);
    }

    public virtual void Tumble(ref Pose p, float time, float side)
    {
        float k = sin(time * 9) * 1.5f;
        p.rollX = PI * .9f; p.lift = 2;
        p.hip = new V3(-16, 0, 33); p.chest = new V3(12, 0, 34); p.head = new V3(34, 0, 37);
        p.headPitch = -.85f; p.headYaw = .35f * side;
        p.fl = new V3(14 + k, 8, 1); p.fr = new V3(10 - k, -8, 1);
        p.hl = new V3(-20 - k, 8, 1); p.hr = new V3(-16 + k, -8, 1);
        p.tailUp = 0; p.tailCurl = .02f;
    }

    // Return the waist point used by the Studio spine guide.
    public virtual V3 Torso(Rig rig, float hipRadius, float chestRadius, V3 dorsal)
    {
        rig.Add(rig.pose.hip, hipRadius, rig.pose.chest, chestRadius, Part.body, 0, dorsal);
        return V3.Mix(rig.pose.hip, rig.pose.chest, .5f);
    }

    public virtual void Muzzle(Rig rig) { }
    public virtual void Ear(Rig rig, float side, float size, float time) => rig.PointedEar(side, size);
    public virtual void Legs(Rig rig) => rig.StandardLegs();
    public virtual V2[] Tail(Rig rig, Style style, float time) => rig.LongTail(style, time);
    public virtual float ShadowScale(in Pose pose) => 1;
}

sealed class PictureRig : AnimalRig { }
