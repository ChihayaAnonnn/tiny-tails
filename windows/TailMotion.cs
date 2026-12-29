using System;
using static M;

/// Two damped joints follow the tail root. Advance once per animation step,
/// so drawing a second view or the Studio bone overlay cannot add energy.
sealed class TailMotion(float middleRate, float tipRate)
{
    struct Joint
    {
        public V3 lag;
        V3 velocity;

        public void Follow(V3 target, V3 delta, float rate, float dt)
        {
            lag += delta;
            velocity = (velocity + (target - lag) * (rate * rate * dt)) * (1 / (1 + 1.5f * rate * dt));
            lag += velocity * dt;
        }
    }

    Joint middle, tip;
    V3? previous;

    // World yaw, elevation and height. Positive local sway turns a backwards
    // pointing tail clockwise, opposite to the animal's heading.
    static V3 Root(in Pose p, float heading) =>
        new V3(heading - p.tailSide, p.tailUp, (p.hip.z + p.tailBase.z) * (1 + p.squash) + p.lift);

    public void Reset(in Pose pose, float heading)
    {
        previous = Root(pose, heading);
        middle = tip = default;
    }

    public void Step(in Pose pose, float heading, float dt)
    {
        var root = Root(pose, heading);
        // A new animator may receive its initial heading after the species.
        var delta = (previous ?? root) - root;
        previous = root;
        delta.x = wrapAngle(delta.x);
        dt = min(dt, .2f);
        int steps = Math.Max(1, (int)Math.Ceiling(dt * 240));
        delta *= 1f / steps;
        for (int i = 0; i < steps; i++)
        {
            middle.Follow(default, delta, middleRate, dt / steps);
            tip.Follow(middle.lag, delta, tipRate, dt / steps);
        }
    }

    public (float side, float up) Bend(float u, float length)
    {
        // Blend tangents smoothly from an anchored root to a free tip.
        var lag = middle.lag * (2 * u * (1 - u)) + tip.lag * (u * u);
        return (clamp(-lag.x, -1.25f, 1.25f), clamp(lag.y + lag.z / length, -.65f, .65f));
    }
}
