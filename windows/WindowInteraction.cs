using System;
using static M;

enum WindowEdge { Left, Right, Top, Bottom }

// Positive load pushes into an edge, negative load pulls away. X and Y locate
// the contact relative to the feet in rig units, with the outline removed.
readonly record struct WindowPose(float X, float Y, float Load, float Impact, float Grip, float Step,
    WindowEdge Edge)
{
    public int Side => Edge switch { WindowEdge.Left => 1, WindowEdge.Right => -1, _ => 0 };
}

// In rig units. Stride is the distance travelled in a full cycle, Stance the
// fraction of that cycle spent on the ground. Spring is the follow rate in 1/s.
sealed record WindowProfile(float Reach, float Height, float Spring, float Stride, float Stance,
    float Width, float Spread)
{
    public float Response => Spring / 36; // Relative to the original cat timing.
    public V3 Footfall(float phase, float lift) => Pose.Stride(phase, Stride * Stance * .5f, lift, Stance);
}

// Lock the point along the frame once the approach starts. A reversal changes
// which muscles take the load, without sending the pet around a corner.
readonly record struct WindowAnchor(WindowEdge Edge, double Along)
{
    public bool Vertical => Edge is WindowEdge.Top or WindowEdge.Bottom;
    public int Inward => Edge is WindowEdge.Left or WindowEdge.Bottom ? 1 : -1;
    public float Facing => Edge switch
    {
        WindowEdge.Top => -1.04f,
        WindowEdge.Bottom => .78f,
        WindowEdge.Left => -.22f,
        _ => -PI + .22f
    };

    // Offset of the drag pose's outstretched paws from the overlay origin.
    public const float DragX = 18, Above = 16, Below = 96;

    public P2 Point(WindowSample w) => Vertical
        ? new P2(w.Left + Along, Edge == WindowEdge.Top ? w.Top : w.Bottom)
        : new P2(Edge == WindowEdge.Left ? w.Left : w.Right, w.Bottom + Along);

    public P2 Feet(P2 edge, double k, WindowProfile profile) => Edge switch
    {
        WindowEdge.Top => new P2(edge.x - DragX * k, edge.y + Above * k),
        WindowEdge.Bottom => new P2(edge.x - DragX * k, edge.y - Below * k),
        _ => new P2(edge.x - Inward * profile.Reach * k, edge.y - profile.Height * k)
    };

    public bool Fits(P2 edge, P2 goal, WorkArea area, double k)
    {
        if (!area.Contains(goal)) return false;
        if (!Vertical) return true;
        // Leave space for ears above the sill and hind feet below the window.
        return area.Contains(edge) && goal.x >= area.Left + 48 * k && goal.x <= area.Right - 48 * k &&
            (Edge == WindowEdge.Top ? goal.y <= area.Top - 108 * k : goal.y >= area.Bottom + 42 * k);
    }

    public static WindowAnchor? Choose(WindowSample w, WorkArea area, P2 pos, double k, WindowProfile profile, P2 drift)
    {
        WindowAnchor? best = null;
        double score = double.PositiveInfinity;
        void Consider(WindowEdge edge, double along)
        {
            var candidate = new WindowAnchor(edge, along);
            var point = candidate.Point(w);
            var goal = candidate.Feet(point, k, profile);
            if (!candidate.Fits(point, goal, area, k)) return;
            // Measure to the visible rim as well as the landing spot, so the
            // longer overhead reach doesn't penalise a nearby bottom edge.
            double distance = hypot(point.x - pos.x, point.y - pos.y) * .7 +
                hypot(goal.x - pos.x, goal.y - pos.y) * .3;
            double normal = Math.Abs(candidate.Vertical ? drift.y : drift.x);
            double tangent = Math.Abs(candidate.Vertical ? drift.x : drift.y);
            if (normal > Math.Max(12 * k, 1.35 * tangent)) distance -= 90 * k;
            if (distance >= score) return;
            best = candidate;
            score = distance;
        }

        double margin = (profile.Reach + 53) * k;
        double low = Math.Max(w.Bottom + 20 * k, area.Bottom + (profile.Height + 12) * k);
        double high = Math.Min(w.Top - 20 * k, area.Top - 70 * k);
        if (low <= high)
        {
            double along = Math.Clamp(pos.y + profile.Height * k, low, high) - w.Bottom;
            if (w.Left >= area.Left + margin && w.Left < area.Right) Consider(WindowEdge.Left, along);
            if (w.Right <= area.Right - margin && w.Right > area.Left) Consider(WindowEdge.Right, along);
        }
        // A short, wide window can still be gripped from above or below.
        double left = Math.Max(w.Left + 44 * k, area.Left + (48 + DragX) * k);
        double right = Math.Min(w.Right - 44 * k, area.Right - 48 * k);
        if (left <= right)
        {
            double along = Math.Clamp(pos.x + DragX * k, left, right) - w.Left;
            Consider(WindowEdge.Top, along);
            Consider(WindowEdge.Bottom, along);
        }
        return best;
    }
}

sealed class WindowInteraction
{
    public nint Id { get; }
    public bool Released { get; private set; }
    readonly WindowProfile profile;
    WindowAnchor anchor;
    P2 previous, drift;
    double time, contact, release, load;
    int direction = 1;
    bool holding, slipped;

    WindowInteraction(WindowSample w, WindowAnchor anchor, WindowProfile profile)
    {
        Id = w.Id;
        this.anchor = anchor;
        this.profile = profile;
        previous = anchor.Point(w);
    }

    public static WindowInteraction Begin(WindowSample w, WorkArea area, P2 pos, double k, WindowProfile profile) =>
        WindowAnchor.Choose(w, area, pos, k, profile, default) is WindowAnchor anchor
            ? new WindowInteraction(w, anchor, profile) : null;

    // Exact critically damped motion relative to a linearly moving contact.
    // The velocity before a stop survives long enough to compress the arms.
    double Follow(double x, ref double v, double goal, double delta, double dt)
    {
        double rate = profile.Spring;
        double error = x - (goal - delta), relative = v - delta / dt;
        double impulse = (relative + rate * error) * dt, decay = Math.Exp(-rate * dt);
        v = delta / dt + (relative - rate * impulse) * decay;
        return goal + (error + impulse) * decay;
    }

    public bool Step(AutonomousController pet, double dt, WindowSample? sample, WorkArea area, WorkArea? other)
    {
        time += dt;
        Released = sample == null;
        double k = pet.size;
        var a = pet.anim;
        var edge = sample is WindowSample window ? anchor.Point(window) : previous;
        double dx = edge.x - previous.x, dy = edge.y - previous.y;
        previous = edge;
        double response = 1 - Math.Exp(-20 * dt);
        drift.x += (dx / dt - drift.x) * response;
        drift.y += (dy / dt - drift.y) * response;
        // Use the original observation pause to read drag intent, then lock.
        const double reaction = .085;
        if (time >= reaction && time - dt < reaction && sample is WindowSample current &&
            WindowAnchor.Choose(current, other ?? area, pet.pos, k, profile, drift) is WindowAnchor chosen)
        {
            anchor = chosen;
            previous = edge = anchor.Point(current);
        }
        var goal = anchor.Feet(edge, k, profile);
        bool outside = !anchor.Fits(edge, goal, area, k) && !(other is WorkArea next && anchor.Fits(edge, goal, next, k));
        bool jumped = hypot(dx, dy) > Math.Max(100, 3400 * dt);
        if (release > 0 || outside || jumped || sample == null)
        {
            if (release == 0) slipped = jumped || outside;
            release += dt;
        }

        if (release > 0 && (!holding || slipped || release > .12))
        {
            // Skid to a halt when the edge escapes. Never drag the body to a
            // snapped/maximized window, even for a single frame.
            double brake = Math.Exp(-(slipped ? 16 : 27) * profile.Response * dt);
            pet.velocity.x *= brake; pet.velocity.y *= brake;
            var stop = new P2(pet.pos.x + pet.velocity.x * dt, pet.pos.y + pet.velocity.y * dt);
            if (area.Contains(stop) || other?.Contains(stop) == true) pet.pos = stop;
            else pet.velocity = default;
            a.play(slipped && release < .14 ? Act.drag : Act.idle);
            a.gait = .8f;
            if (release < .32) return true;
            pet.velocity = default;
            return false;
        }

        double startX = pet.pos.x;
        double distance = hypot(goal.x - pet.pos.x, goal.y - pet.pos.y);
        if (!holding)
        {
            if (time < reaction)
            {
                pet.velocity = default;
                // A pet already at the rim only needs to turn into its grip.
                pet.Turn(dt, distance < 125 * k ? anchor.Facing :
                    (float)Math.Atan2(goal.y - pet.pos.y, goal.x - pet.pos.x));
                a.play(Act.idle);
                return true;
            }
            pet.Move(dt, goal, drift, Math.Min(1440, 1320 * k), distance < 125 * k ? anchor.Facing : null);
            if (hypot(goal.x - pet.pos.x, goal.y - pet.pos.y) > 9 * k ||
                abs(wrapAngle(a.heading - anchor.Facing)) > .13f ||
                hypot(drift.x, drift.y) > 550 * k) return true;
            holding = true;
        }
        else
        {
            var v = pet.velocity;
            double x = Follow(pet.pos.x, ref v.x, goal.x, dx, dt);
            double y = Follow(pet.pos.y, ref v.y, goal.y, dy, dt);
            if (Math.Abs(x - goal.x) > 10 * k || Math.Abs(y - goal.y) > 14 * k ||
                hypot(drift.x, drift.y) > 670 * k || hypot(x - pet.pos.x, y - pet.pos.y) > (1000 * dt + 3) * k)
            {
                slipped = true;
                release = dt;
                a.play(Act.drag);
                return true;
            }
            pet.velocity = v;
            pet.pos = new P2(x, y);
        }

        contact += dt;
        if (contact > dt) pet.Turn(dt, anchor.Facing);
        // Project momentum onto the inward normal. A tangential slide along
        // a sill rocks the body sideways without inventing an upward push.
        int inward = anchor.Inward;
        double normal = inward * (anchor.Vertical ? drift.y : drift.x) / k;
        double speed = hypot(drift.x, drift.y) / k;
        if (Math.Abs(normal) > 10) direction = Math.Sign(normal);
        double effort = anchor.Vertical ? Math.Clamp(normal / 210, -1, 1) : direction * Math.Min(speed / 210, 1);
        load += (effort - load) * (1 - Math.Exp(-11 * profile.Response * dt));
        double error = anchor.Vertical ? pet.pos.y - goal.y : pet.pos.x - goal.x;
        float impact = clamp((float)(error * inward / (10 * k)), -1, 1);
        float grip = smooth((float)(contact * profile.Response / .115));
        float step = smooth((float)(speed / 35));
        if (anchor.Vertical)
        {
            a.play(Act.drag);
            a.gait = Animator.WalkGait(speed);
        }
        else
        {
            // Side walkers reverse their stride while keeping the same grip.
            double travel = Math.Abs(normal) < 10 ? direction * speed :
                inward * (pet.pos.x - startX) / (dt * k * abs(cos(anchor.Facing)));
            a.gait = (float)Math.Clamp(travel / profile.Stride, -7, 7);
            a.play(Act.walk);
        }
        double outline = 3.4 * pet.outlineWidth * inward;
        float targetX = (float)((edge.x - pet.pos.x) / k - (anchor.Vertical ? 0 : outline));
        float targetY = (float)((edge.y - pet.pos.y) / k - (anchor.Vertical ? outline : 0));
        a.brace = new WindowPose(targetX, targetY, (float)load, impact, grip, step, anchor.Edge);
        return true;
    }
}
