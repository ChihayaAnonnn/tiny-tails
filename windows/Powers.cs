using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using static M;

// Values match powers.hlsl. Positions are in points with Y up, like Follower.
enum Glow { bolt, flame, flake, star, ring, smoke, rock, core }

[StructLayout(LayoutKind.Sequential)]
struct Spark
{
    public V4 ab, color, shape;
}

sealed class Powers
{
    sealed class Bit
    {
        public Vector2 p, v;
        public float age, life, radius, grow, turn, spin, fall, floor;
        public Glow kind;
        public V4 color;
    }
    sealed class Arc
    {
        public Vector2[] points;
        public float age, life, width;
        public V4 color;
    }

    readonly List<Bit> bits = new();
    readonly List<Arc> arcs = new();
    readonly List<(Vector2 p, double time)> trail = new();
    readonly float[,] strands = new float[4, 64];
    double clock, strandAt, nextIdle = 1.5;
    float owed;
    Power kind;
    Animal species;
    Vector2? previousFeet;
    bool running;
    Act? pending;

    public bool Empty => bits.Count == 0 && arcs.Count == 0 && trail.Count == 0 && pending == null;
    public void Clear()
    {
        bits.Clear(); arcs.Clear(); trail.Clear();
        clock = strandAt = owed = 0; nextIdle = 1.5;
        running = false; previousFeet = null; pending = null;
    }

    static float R(float a, float b) => a + (b - a) * Random.Shared.NextSingle();
    static V4 Color(string hex, float alpha) { var c = Style.Vec(hex); c.w = alpha; return c; }

    // Only resolve geometry on emission ticks. The painter can use that same
    // frame, including the posed toes, cape and dynamically bent tail.
    public RigFrame Step(float dt, Style style, Vector2 feet, float k, Animator anim, Act? cue,
                         Vector2 drift = default, bool quiet = false)
    {
        var power = style.animal == Animal.picture ? Power.none : style.hero;
        if (kind != power || species != style.animal) { Clear(); kind = power; species = style.animal; }
        if (kind == Power.none) return null;
        clock += dt;
        float friction = MathF.Exp(-2.2f * dt);
        foreach (var b in bits)
        {
            b.age += dt;
            b.v.Y -= b.fall * k * dt;
            b.p += (b.v + drift) * dt;
            if (b.fall > 0 && b.p.Y < b.floor)
            {
                b.p.Y = b.floor; b.v.Y *= -.35f; b.v.X *= .6f;
            }
            b.v.X *= friction;
            if (b.fall == 0) b.v.Y *= friction;
            b.radius += b.grow * k * dt; b.turn += b.spin * dt;
        }
        bits.RemoveAll(b => b.age >= b.life || b.radius <= 0);
        foreach (var arc in arcs)
        {
            arc.age += dt;
            for (int i = 0; i < arc.points.Length; i++) arc.points[i] += drift * dt;
        }
        arcs.RemoveAll(a => a.age >= a.life);
        for (int i = 0; i < trail.Count; i++)
        {
            var t = trail[i]; trail[i] = (t.p + drift * dt, t.time);
        }
        trail.RemoveAll(t => clock - t.time > .34);
        var act = anim.act;
        float dist = Vector2.Distance(feet, (previousFeet ?? feet) + drift * dt);
        previousFeet = feet;
        if (quiet) { pending = null; running = false; return null; }

        // A click starts the wind-up. Emit once when the paw comes down,
        // including when the animator holds the contact pose for a long press.
        if (cue is Act.leftPaw or Act.rightPaw or Act.bothPaws) pending = cue;
        if (pending != act) pending = null;
        bool contact = pending != null && anim.t >= .13f;
        bool idle = (act == Act.idle || act == Act.sit) && clock > nextIdle;
        float speed = dist / max(dt, .001f) / k;
        bool fast = dist < 600 && (act == Act.run || (act == Act.drag || act == Act.walk) && speed > 170);
        if (fast && !running) { trail.Clear(); owed = 0; }
        running = fast;
        if (!fast && !contact && !idle && cue is not (Act.meow or Act.fall)) return null;

        var frame = Still.Build(anim, style);
        Vector2 At(V2 point) => feet + new Vector2(point.x - Rig.OriginX, point.y - Rig.OriginY) * k;
        var main = Style.Vec(style.accent);
        var second = Style.Vec(style.accessoryColor);
        var source = At(HeroMoves.Trail(power, frame));
        var last = trail.Count == 0 ? source : trail[^1].p;
        if (fast) trail.Add((source, clock));
        if (fast && power != Power.lightning)
        {
            owed += min(16, dist / k / (power == Power.fire ? 3.2f : power == Power.shadow ? 4.5f : 6) + 15 * dt);
            while (owed >= 1)
            {
                owed--;
                var p = Vector2.Lerp(last, source, R(0, 1)) + new Vector2(R(-3, 3), R(-3, 3)) * k;
                switch (power)
                {
                    case Power.fire: Flame(p, k, main, second); break;
                    case Power.ice:
                        if (R(0, 1) < .55f)
                            Add(Glow.flake, p, main, R(.6f, 1.1f), R(3, 6.5f) * k, -1, new Vector2(R(-20, 20), R(-25, 15)) * k, R(0, 3), R(-2, 2));
                        else Add(Glow.smoke, new(p.X, feet.Y + R(-2, 5) * k), Color("EAF8FF", .55f), .9f, R(4, 8) * k, -4);
                        break;
                    case Power.quake:
                        if (R(0, 1) < .35f)
                            Rock(p, k, new Vector2(R(-60, 60), R(60, 150)) * k, p.Y + R(-6, 0) * k);
                        else Add(Glow.smoke, p, Color("CBB79C", .5f), .55f, R(4, 8) * k, 12, new Vector2(R(-14, 14), R(5, 24)) * k);
                        break;
                    case Power.shadow: Smoke(p, k, main, second); break;
                    case Power.stars:
                        Add(Glow.star, p, R(0, 1) < .65f ? main : second, R(.5f, 1), R(6, 13) * k, -7, new Vector2(R(-18, 18), R(-18, 18)) * k, R(-.4f, .4f), R(-2, 2));
                        break;
                }
            }
        }
        if (power == Power.lightning && clock - strandAt > .045)
        {
            strandAt = clock;
            for (int n = 0; n < 4; n++) for (int i = 0; i < 64; i++) strands[n, i] = R(-1, 1);
        }
        if (contact)
        {
            pending = null;
            var paw = At(frame.Paw(act));
            Burst(paw, k, main, second, act == Act.bothPaws ? 1.5f : 1, feet.Y);
            if (act == Act.bothPaws)
            {
                if (power == Power.lightning) Bolt(source, paw, 2 * k, .24f, main, k);
                if (power == Power.fire) Flame(source, k, main, second);
                if (power == Power.shadow) Smoke(source, k, main, second);
                if (power == Power.stars) Add(Glow.star, source, main, .6f, 12 * k, -8, new(0, 35 * k));
                if (power == Power.ice)
                    for (int i = 0; i < 2; i++)
                        Add(Glow.flake, At(frame.EarTip(i == 0)), main, .75f, 6 * k, -4, new(0, 15 * k), 0, 2);
            }
        }
        if (cue is Act.meow or Act.fall)
            Burst(At(cue == Act.meow ? frame.mouth : frame.Chest), k, main, second, 1.3f, feet.Y);
        if (idle)
        {
            nextIdle = clock + R(.35f, 1.1f);
            float side = R(0, 1) < .5f ? 1 : -1;
            var p = source;
            switch (power)
            {
                case Power.lightning: Bolt(p, p + new Vector2(side * R(8, 20), R(-20, 20)) * k, k, .16f, R(0, 1) < .5f ? main : second, k); break;
                case Power.fire: Flame(p, k * .7f, main, second); break;
                case Power.ice: Add(Glow.flake, At(frame.EarTip(side > 0)), main, 1.6f, 4 * k, -1, new Vector2(R(-6, 6), -22) * k, R(0, 3), 1); break;
                case Power.shadow: Smoke(new(p.X, feet.Y + 6 * k), k * .8f, main, second); break;
                case Power.stars: Add(Glow.star, p, main, .9f, 9 * k, -5, new(0, 9 * k), 0, .8f); break;
            }
        }
        return frame;
    }

    Bit Add(Glow kind, Vector2 p, V4 color, float life, float radius, float grow,
            Vector2 velocity = default, float turn = 0, float spin = 0)
    {
        var b = new Bit { kind = kind, p = p, color = color, life = life, radius = radius,
                          grow = grow, v = velocity, turn = turn, spin = spin };
        bits.Add(b); return b;
    }
    Bit Flame(Vector2 p, float k, V4 a, V4 b) =>
        Add(Glow.flame, p, R(0, 1) < .6f ? a : b, R(.3f, .62f), R(9, 17) * k, -20, new Vector2(R(-14, 14), R(28, 85)) * k);
    Bit Smoke(Vector2 p, float k, V4 a, V4 b)
    {
        var c = R(0, 1) < .7f ? b : a; c.w = .55f;
        return Add(Glow.smoke, p, c, R(.5f, .95f), R(9, 16) * k, 12, new Vector2(R(-16, 16), R(5, 24)) * k, R(0, 6), R(-2, 2));
    }
    void Rock(Vector2 p, float k, Vector2 velocity, float floor)
    {
        var b = Add(Glow.rock, p, Style.Vec("8B7B6B"), R(.55f, .9f), R(4, 8) * k, -4, velocity, R(0, 6), R(-9, 9));
        b.fall = 620; b.floor = floor;
    }
    void Bolt(Vector2 a, Vector2 b, float width, float life, V4 color, float k)
    {
        var points = new Vector2[8];
        var d = b - a;
        float length = max(1, d.Length());
        var normal = new Vector2(-d.Y, d.X) / length;
        for (int i = 0; i <= 7; i++)
        {
            float jitter = i == 0 || i == 7 ? 0 : R(-1, 1) * min(9 * k, length * .2f);
            points[i] = Vector2.Lerp(a, b, i / 7f) + normal * jitter;
        }
        arcs.Add(new Arc { points = points, life = life, width = width, color = color });
    }

    void Burst(Vector2 p, float k, V4 a, V4 b, float big, float floor)
    {
        void Around(int count, Action<float, int> emit)
        {
            int n = (int)(count * big);
            float offset = R(0, 6);
            for (int i = 0; i < n; i++) emit(offset + i * 2 * PI / n + R(-.2f, .2f), i);
        }
        switch (kind)
        {
            case Power.lightning:
                Around(7, (g, i) => Bolt(p, p + new Vector2(cos(g), sin(g) * .75f) * (R(26, 52) * k * big),
                                          1.5f * k, R(.14f, .3f), i % 2 == 0 ? a : b, k));
                Add(Glow.ring, p, a, .22f, 6 * k, 130 * big);
                break;
            case Power.fire:
                Around(16, (g, _) => Flame(p, k, a, b).v = new Vector2(cos(g) * R(50, 130) * big, sin(g) * R(30, 80) * big + 35) * k);
                break;
            case Power.ice:
                Around(8, (g, _) => arcs.Add(new Arc { points = new[] { p, p + new Vector2(cos(g), sin(g) * .7f) * (R(16, 30) * k * big) },
                                                        life = .4f, width = 2.6f * k, color = a }));
                Around(8, (g, _) => Add(Glow.flake, p, a, .75f, R(4, 7) * k, -3, new Vector2(cos(g) * R(40, 110), sin(g) * R(30, 80) + 20) * k, 0, R(-4, 4)));
                break;
            case Power.quake:
                Add(Glow.ring, p, a, .42f, 4 * k + 1, 120 * big);
                Add(Glow.ring, p, b, .56f, 2 * k + 1, 85 * big);
                Around(9, (g, _) => Rock(p, k, new Vector2(cos(g) * R(50, 130), R(110, 230) * big) * k, floor + R(-10, 4) * k));
                break;
            case Power.shadow:
                Around(12, (g, _) => Smoke(p, k, a, b).v = new Vector2(cos(g) * R(40, 100), sin(g) * R(25, 60)) * (k * big));
                break;
            case Power.stars:
                Around(12, (g, i) => Add(Glow.star, p, i % 3 == 0 ? b : a, R(.45f, .8f), R(8, 15) * k, -9,
                    new Vector2(cos(g) * R(60, 150), sin(g) * R(50, 110)) * (k * big), R(-.5f, .5f), R(-2, 2)));
                break;
        }
    }

    // Draw white cores after all the coloured segments so kinks stay connected.
    public List<Spark> Sparks(Style style, float k)
    {
        var result = new List<Spark>();
        var cores = new List<Spark>();
        void Segment(Vector2 a, Vector2 b, float ra, float rb, V4 color, Glow kind, float turn = 0)
        {
            var q = new Spark { ab = new(a.X, a.Y, b.X, b.Y), color = color, shape = new(ra, rb, (float)kind, turn) };
            result.Add(q);
            if (kind == Glow.bolt) { q.shape.z = (float)Glow.core; cores.Add(q); }
        }
        if (kind == Power.lightning && trail.Count > 2 && strandAt > 0)
        {
            // Re-sample at fixed distances so speed does not change the zigzag spacing.
            var path = new List<(Vector2 p, float fade)>();
            float carry = 0, gap = 13 * k;
            for (int i = trail.Count - 1; i > 0 && path.Count < 62; i--)
            {
                var a = trail[i].p; var b = trail[i - 1].p;
                float distance = Vector2.Distance(a, b);
                if (distance <= .01f || distance >= 900) continue;
                while (carry <= distance && path.Count < 62)
                {
                    path.Add((Vector2.Lerp(a, b, carry / distance), clamp01(1 - (float)(clock - trail[i].time) / .34f)));
                    carry += gap;
                }
                carry -= distance;
            }
            float[] heights = { 18, 6, -6, -18 };
            for (int n = 0; n < heights.Length; n++)
            {
                Vector2 At(int i)
                {
                    float amount = min(1, i / 3f);
                    return path[i].p + new Vector2(strands[(n + 1) % 4, i] * 6, heights[n] + strands[n, i] * 11) * (amount * k);
                }
                var c = Style.Vec(n % 2 == 0 ? style.accent : style.accessoryColor);
                float w = (n == 1 ? 3 : 2) * k;
                for (int i = 0; i + 1 < path.Count; i++)
                {
                    float f = path[i].fade;
                    if (f <= .02f) break;
                    c.w = min(1, f * 1.6f);
                    Segment(At(i), At(i + 1), w * f, w * path[i + 1].fade, c, Glow.bolt);
                    if (i > 1 && abs(strands[(n + 2) % 4, i]) > .86f)
                        Segment(At(i), At(i) + new Vector2(strands[n, i + 1] * 18, strands[(n + 3) % 4, i] * 20) * k,
                                1.1f * k * f, .3f * k, c, Glow.bolt);
                }
            }
        }
        foreach (var b in bits)
        {
            var c = b.color; c.w *= min(1, (1 - b.age / b.life) * (b.kind == Glow.smoke ? 1.2f : 2.2f));
            Segment(b.p, b.p, b.radius, b.radius, c, b.kind, b.turn);
        }
        foreach (var arc in arcs)
        {
            var c = arc.color; c.w = min(1, (1 - arc.age / arc.life) * 1.8f);
            int count = arc.points.Length - 1;
            float Width(int i) => arc.width * (1 - .8f * i / count);
            for (int i = 0; i < count; i++)
                Segment(arc.points[i], arc.points[i + 1], Width(i), Width(i + 1), c, Glow.bolt);
        }
        result.AddRange(cores);
        return result;
    }
}
