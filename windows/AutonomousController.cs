using System;
using static M;

readonly record struct WorkArea(double Left, double Bottom, double Right, double Top)
{
    public bool Contains(P2 p) => p.x >= Left && p.x <= Right && p.y >= Bottom && p.y <= Top;

    public P2 Inside(P2 p, double size)
    {
        double margin = Math.Min(74 * size, (Right - Left) * .5);
        double low = Math.Min(Top, Bottom + 18 * size);
        return new P2(Math.Clamp(p.x, Left + margin, Right - margin),
            Math.Clamp(p.y, low, Math.Max(low, Top - 105 * size)));
    }
}

/// Owns the feet and the animator. No mouse state, HWNDs or wall clock required.
sealed class AutonomousController : PetController
{
    public double outlineWidth = 1;
    internal P2 velocity;
    WindowInteraction interaction;
    Animal species;
    P2? destination;
    double rest = 3, previousSpeed;
    Act pastime = Act.idle;

    public AutonomousController(P2 start) => pos = start;

    public void Rescale(double ratio)
    {
        pos = new P2(pos.x * ratio, pos.y * ratio);
        velocity = new P2(velocity.x * ratio, velocity.y * ratio);
        destination = null;
        interaction = null;
        anim.brace = null;
    }

    public void step(double dt, WindowSample? window, WorkArea area, WorkArea? targetScreen = null)
    {
        cue = null;
        anim.brace = null;
        if (species != anim.Species)
        {
            // Keep the feet in place. Even on the same HWND a new skeleton
            // needs its own approach, grip and momentum.
            species = anim.Species;
            interaction = null;
            destination = null;
            velocity = default;
            anim.gait = 1.3f;
            anim.turnRate = anim.wind = anim.toyShow = 0;
            previousSpeed = idle = 0;
            pastime = Act.idle;
            rest = 3;
        }
        // A new drag can start on the same window while the paws are still lowering.
        if (anim.Strategy.Window is WindowProfile profile && window is WindowSample w &&
            (interaction?.Id != w.Id || interaction.Released))
            interaction = WindowInteraction.Begin(w, targetScreen ?? area, pos, size, profile);
        if (interaction != null)
        {
            destination = null;
            idle = 0;
            rest = 2;
            pastime = Act.idle;
            if (!interaction.Step(this, dt, window, area, targetScreen)) interaction = null;
        }
        else Roam(dt, area);

        double speed = hypot(velocity.x, velocity.y) / size;
        anim.push = clamp((float)((speed - previousSpeed) / (2200 * dt)), -1, 1);
        previousSpeed = speed;
        anim.step((float)dt);
    }

    // A change of activity is scheduled only after reaching a destination. A nap
    // or a toy can always be interrupted by a moving window.
    void Roam(double dt, WorkArea area)
    {
        var safe = area.Inside(pos, size);
        double correction = hypot(safe.x - pos.x, safe.y - pos.y);
        if (correction > 1 && destination == null) destination = safe;
        if (!area.Contains(pos))
            pos = safe; // The previous display may have been disconnected.

        if (destination is P2 point)
        {
            var goal = area.Inside(point, size);
            Move(dt, goal, default, 106 * size);
            idle = 0;
            if (hypot(goal.x - pos.x, goal.y - pos.y) > size || hypot(velocity.x, velocity.y) > 8 * size) return;
            velocity = default;
            destination = null;
            double choice = random(0, 1);
            pastime = allowSleep && choice < .16 ? Act.sleep :
                toy != Plaything.none && choice < .42 ? Act.play : choice < .6 ? Act.stretch : Act.sit;
            rest = pastime == Act.sleep ? random(18, 36) : random(5, 12);
        }
        idle += dt;
        rest -= dt;
        if (pastime == Act.sleep && !allowSleep || pastime == Act.play && toy == Plaything.none) rest = 0;
        if (rest <= 0 && pastime == Act.sleep)
        {
            pastime = Act.wake;
            rest = 1;
        }
        if (rest <= 0)
        {
            double x = pos.x + random(150, 460) * size * (random(0, 1) < .5 ? -1 : 1);
            if (x < area.Left + 74 * size || x > area.Right - 74 * size) x = 2 * pos.x - x;
            destination = area.Inside(new P2(x, area.Bottom + random(24, 96) * size), size);
            return;
        }
        if (pastime == Act.stretch && anim.finished) pastime = Act.sit;
        anim.toys = toy;
        anim.play(pastime);
        Turn(dt, cos(anim.heading) > 0 ? -.72f : -PI + .72f);
    }

    internal void Turn(double dt, float angle)
    {
        float turn = wrapAngle(angle - anim.heading);
        if (abs(turn) > 2.6f && sin(anim.heading + turn * .5f) > 0) turn -= MathF.CopySign(2 * PI, turn);
        float limit = (float)dt * 18;
        float change = clamp(turn * (1 - MathF.Exp(-23 * (float)dt)), -limit, limit);
        anim.heading = wrapAngle(anim.heading + change);
        anim.turnRate += (change / (float)dt - anim.turnRate) * (1 - MathF.Exp(-20 * (float)dt));
    }

    // Accelerate towards a moving target, reserving enough distance to brake.
    internal void Move(double dt, P2 goal, P2 drift, double limit, float? facing = null)
    {
        double acceleration = limit * 7;
        int steps = Math.Max(1, (int)Math.Ceiling(dt * 120));
        double h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            double remaining = (steps - i) * h;
            double dx = goal.x - drift.x * remaining - pos.x, dy = goal.y - drift.y * remaining - pos.y;
            double approach = Math.Min(16, Math.Sqrt(1.6 * acceleration / Math.Max(1, hypot(dx, dy))));
            double vx = dx * approach + drift.x, vy = dy * approach + drift.y;
            double scale = Math.Min(1, limit / Math.Max(1, hypot(vx, vy)));
            dx = vx * scale - velocity.x; dy = vy * scale - velocity.y;
            double fraction = Math.Min(1, acceleration * h / Math.Max(.001, hypot(dx, dy)));
            velocity.x += dx * fraction; velocity.y += dy * fraction;
            pos.x += velocity.x * h; pos.y += velocity.y * h;
        }
        double speed = hypot(velocity.x, velocity.y) / size;
        if (facing.HasValue || speed > 4)
            Turn(dt, facing ?? (float)Math.Atan2(velocity.y / .62, velocity.x));
        bool run = speed > (anim.act == Act.run ? 155 : 195);
        anim.play(run ? Act.run : speed > 6 ? Act.walk : Act.idle);
        anim.gait = (float)Math.Clamp(speed / (run ? 132 : 49), .35, run ? 6.5 : 3.8);
    }
}
