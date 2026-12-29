using System;
using static M;

/// Follow turns and shoulder motion independently of the draw rate.
struct CapeMotion
{
    float? previous;
    float sweep, rise;
    public float phase;
    public readonly V2 Bend => new V2(sweep, rise);

    public void Step(float dt, float heading, float shoulderSpeed, float push, float wind)
    {
        float turn = wrapAngle(heading - (previous ?? heading)) / max(dt, .001f);
        previous = heading;
        sweep += (clamp(turn / 10, -1, 1) - sweep) * (1 - MathF.Exp(-9 * dt));
        rise += (clamp(push * .6f - shoulderSpeed / 160, -1, 1) - rise) * (1 - MathF.Exp(-12 * dt));
        phase = wrapAngle(phase + dt * (4 + 13 * wind));
    }
}

sealed partial class Rig
{
    float capeWind;

    // Keep the proximal part of an upright tail below a streaming cape.
    // The tip is free to curl again once it passes the hem.
    internal float TailUnderCape(float angle, float distance)
    {
        if (capeWind == 0 || angle <= .04f) return angle;
        float cover = smooth(capeWind / .85f) * (1 - smooth((distance - 18) / 16));
        return angle + (.04f - angle) * cover;
    }

    // Five overlapping strips share the collar ring and follow the articulated
    // back. The loose hem carries the most flutter and lateral displacement.
    void Cape(Style style, V3 waist, V3 dorsal, float hr, float cr, float wind, CapeMotion motion)
    {
        var collar = V3.Mix(pose.chest, pose.head, .4f);
        var axis = (pose.head - pose.chest).Unit;
        var forward = new V3(axis.z + .001f, 0, -axis.x).Unit;
        float radius = 12.4f * max(style.chub, HeadScale);
        V3 AboveFloor(V3 point, float thickness)
        {
            if (!rolling) point.z = max(point.z, (thickness - pose.lift) / (1 + pose.squash));
            return point;
        }
        V3 Ring(float angle) => AboveFloor(collar +
            (forward * (.9f * cos(angle)) + new V3(0, sin(angle), 0)) * radius, 4);
        var rear = (pose.hip - pose.chest).Unit;
        float spread = clamp((hr + cr) / 27, .85f, 1.24f);
        float loose = 1 - .84f * pose.tuck;
        float speed = wind * loose;
        float up = (7 * speed + 5 * motion.Bend.y) * loose;
        float sway = 16 * motion.Bend.x * loose;
        float phase = motion.phase;
        for (int strip = -2; strip <= 2; strip++)
        {
            float side = strip * .5f;
            float wave = (.65f + 3.5f * speed) * loose;
            float edge = side * 13 * spread;
            var root = Ring(PI - side * .2f * PI);
            var shoulder = AboveFloor(pose.chest + dorsal * cr + new V3(0, edge * .72f, 1), 4.2f);
            var back = AboveFloor(waist + dorsal * ((cr + hr) * .48f + 2 + speed * 3) + new V3(0, edge * .84f, 0), 4.6f);
            var hip = pose.hip + dorsal * (hr + 1 + 5 * speed) + new V3(0, edge + sway * .15f, up * .3f);
            var outer = hip + rear * ((6 + 7 * speed) * loose) +
                new V3(0, side + sway * .32f, up * .5f + wave * sin(phase + side));
            var hem = outer + new V3(-6 - 12 * speed, side * 2 + sway * .53f,
                -14 + 15 * speed + up * .65f + wave * sin(phase - 1.6f + side)) * loose;
            hip = AboveFloor(hip, 7); outer = AboveFloor(outer, 6); hem = AboveFloor(hem, 5);
            Add(root, 4, shoulder, 4.2f, Part.acc, 2);
            Add(shoulder, 4.2f, back, 4.6f, Part.acc, 3);
            Add(back, 4.6f, hip, 4.8f, Part.acc, 3);
            Add(hip, 4.8f, outer, 4.9f, Part.acc, 3);
            Add(outer, 4.9f, hem, 4.4f, Part.acc, 3);
            if (strip == 0) o.cape = [Flat(root), Flat(shoulder), Flat(back), Flat(hip), Flat(outer), Flat(hem)];
        }
        var prev = Ring(0);
        for (int i = 1; i <= 10; i++)
        {
            var point = Ring(i * .2f * PI);
            Add(prev, 2.8f, point, 2.8f, Part.acc, 0);
            prev = point;
        }
    }
}
