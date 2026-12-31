import Foundation

/// Takes a desktop work area and an optional moving window in the same Y-up
/// coordinate system as the pet's feet. Also drives the miniature Studio scene.
final class AutonomousController: PetController {
    var outlineWidth: CGFloat = 1
    var velocity = CGPoint.zero
    private var interaction: WindowInteraction?
    private var species = Animal.cat
    private var destination: CGPoint?
    private var rest = 3.0, previousSpeed: CGFloat = 0
    private var pastime = Act.idle

    init(start: CGPoint) {
        super.init()
        pos = start
    }

    func step(_ dt: Double, _ window: WindowSample?, _ area: CGRect, targetScreen: CGRect? = nil) {
        cue = nil
        anim.brace = nil
        if species != anim.species {
            // Keep the feet in place, but approach again with the new reach and stride.
            species = anim.species
            interaction = nil
            destination = nil
            velocity = .zero
            anim.gait = 1.3
            anim.turnRate = 0
            previousSpeed = 0
            idle = 0
            pastime = .idle
            rest = 3
        }
        if let profile = anim.strategy.window, let w = window,
           interaction?.id != w.id || interaction?.released == true {
            interaction = WindowInteraction(w, area: targetScreen ?? area, pos: pos, size: size, profile: profile)
        }
        if let active = interaction {
            destination = nil
            idle = 0
            rest = 2
            pastime = .idle
            if !active.step(self, dt, window, area, targetScreen) { interaction = nil }
        } else {
            roam(dt, area)
        }

        let speed = hypot(velocity.x, velocity.y) / size
        anim.push = max(-1, min(1, Float((speed - previousSpeed) / CGFloat(2200 * dt))))
        previousSpeed = speed
        anim.step(Float(dt))
    }

    /// A nap or toy can always be interrupted by a moving window.
    private func roam(_ dt: Double, _ area: CGRect) {
        func inside(_ p: CGPoint) -> CGPoint {
            let margin = min(74 * size, area.width / 2)
            let low = min(area.maxY, area.minY + 18 * size)
            return CGPoint(x: max(area.minX + margin, min(p.x, area.maxX - margin)),
                           y: max(low, min(p.y, area.maxY - 105 * size)))
        }

        let safe = inside(pos)
        if hypot(safe.x - pos.x, safe.y - pos.y) > 1, destination == nil { destination = safe }
        if !area.contains(pos) { pos = safe }   // a display may have disconnected

        if let point = destination {
            let goal = inside(point)
            move(dt, goal: goal, drift: .zero, limit: 106 * size)
            idle = 0
            if hypot(goal.x - pos.x, goal.y - pos.y) > size || hypot(velocity.x, velocity.y) > 8 * size { return }
            velocity = .zero
            destination = nil
            let choice = Double.random(in: 0...1)
            if allowSleep, choice < 0.16 { pastime = .sleep }
            else if toy != .none, choice < 0.42 { pastime = .play }
            else { pastime = choice < 0.6 ? .stretch : .sit }
            rest = pastime == .sleep ? .random(in: 18...36) : .random(in: 5...12)
        }
        idle += dt
        rest -= dt
        if (pastime == .sleep && !allowSleep) || (pastime == .play && toy == .none) { rest = 0 }
        if rest <= 0, pastime == .sleep {
            pastime = .wake
            rest = 1
        }
        if rest <= 0 {
            var x = pos.x + CGFloat.random(in: 150...460) * size * (Bool.random() ? -1 : 1)
            if x < area.minX + 74 * size || x > area.maxX - 74 * size { x = 2 * pos.x - x }
            destination = inside(CGPoint(x: x, y: area.minY + CGFloat.random(in: 24...96) * size))
            return
        }
        if pastime == .stretch && anim.finished { pastime = .sit }
        anim.toys = toy
        anim.play(pastime)
        turn(dt, cos(anim.heading) > 0 ? -0.72 : -.pi + 0.72)
    }

    func turn(_ dt: Double, _ angle: Float) {
        var amount = wrapAngle(angle - anim.heading)
        if abs(amount) > 2.6, sin(anim.heading + amount * 0.5) > 0 { amount -= amount > 0 ? 2 * .pi : -2 * .pi }
        let limit = Float(dt) * 18
        let change = max(-limit, min(limit, amount * (1 - exp(-23 * Float(dt)))))
        anim.heading = wrapAngle(anim.heading + change)
        anim.turnRate += (change / Float(dt) - anim.turnRate) * (1 - exp(-20 * Float(dt)))
    }

    /// Accelerate towards a moving target, reserving enough distance to brake.
    func move(_ dt: Double, goal: CGPoint, drift: CGPoint, limit: CGFloat, facing: Float? = nil) {
        let acceleration = limit * 7
        let steps = max(1, Int(ceil(dt * 120))), h = CGFloat(dt) / CGFloat(steps)
        for i in 0..<steps {
            let remaining = CGFloat(steps - i) * h
            let dx = goal.x - drift.x * remaining - pos.x
            let dy = goal.y - drift.y * remaining - pos.y
            let approach = min(16, sqrt(1.6 * acceleration / max(1, hypot(dx, dy))))
            let vx = dx * approach + drift.x, vy = dy * approach + drift.y
            let scale = min(1, limit / max(1, hypot(vx, vy)))
            let ax = vx * scale - velocity.x, ay = vy * scale - velocity.y
            let fraction = min(1, acceleration * h / max(0.001, hypot(ax, ay)))
            velocity.x += ax * fraction
            velocity.y += ay * fraction
            pos.x += velocity.x * h
            pos.y += velocity.y * h
        }
        let speed = hypot(velocity.x, velocity.y) / size
        if facing != nil || speed > 4 { turn(dt, facing ?? Float(atan2(velocity.y / 0.62, velocity.x))) }
        let run = speed > (anim.act == .run ? 155 : 195)
        anim.play(run ? .run : speed > 6 ? .walk : .idle)
        anim.gait = Float(max(0.35, min(run ? 6.5 : 3.8, speed / (run ? 132 : 49))))
    }
}
