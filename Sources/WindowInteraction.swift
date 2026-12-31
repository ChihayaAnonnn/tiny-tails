import Foundation

struct WindowSample {
    let id: UInt32
    let frame: CGRect
}

enum WindowEdge: CaseIterable {
    case left, right, top, bottom
    var vertical: Bool { self == .top || self == .bottom }   // normal direction
    var inward: CGFloat { self == .left || self == .bottom ? 1 : -1 }
    var facing: Float {
        switch self {
        case .top: return -1.04
        case .bottom: return 0.78
        case .left: return -0.22
        case .right: return -.pi + 0.22
        }
    }
}

/// Contact is relative to the feet in rig units with the outline removed.
/// Positive load pushes into an edge, negative load pulls away.
struct WindowPose {
    let x, y, load, impact, grip, step: Float
    let edge: WindowEdge
    var side: Int { edge.vertical ? 0 : Int(edge.inward) }
}

/// Once the approach starts, keep the same contact point even in reverse.
struct WindowAnchor {
    let edge: WindowEdge
    let along: CGFloat

    // Offset of the drag pose's outstretched paws from the overlay origin.
    static let dragX: CGFloat = 18, above: CGFloat = 16, below: CGFloat = 96

    func point(_ w: CGRect) -> CGPoint {
        if edge.vertical {
            return CGPoint(x: w.minX + along, y: edge == .top ? w.maxY : w.minY)
        }
        return CGPoint(x: edge == .left ? w.minX : w.maxX, y: w.minY + along)
    }

    func feet(_ p: CGPoint, _ k: CGFloat, _ profile: WindowProfile) -> CGPoint {
        switch edge {
        case .top: return CGPoint(x: p.x - Self.dragX * k, y: p.y + Self.above * k)
        case .bottom: return CGPoint(x: p.x - Self.dragX * k, y: p.y - Self.below * k)
        default: return CGPoint(x: p.x - edge.inward * CGFloat(profile.reach) * k,
                                y: p.y - CGFloat(profile.height) * k)
        }
    }

    func fits(_ point: CGPoint, _ goal: CGPoint, _ area: CGRect, _ k: CGFloat) -> Bool {
        guard area.contains(goal) else { return false }
        guard edge.vertical else { return true }
        // Leave room for ears above the sill and hind feet below the window.
        return area.contains(point) && goal.x >= area.minX + 48 * k && goal.x <= area.maxX - 48 * k &&
            (edge == .top ? goal.y <= area.maxY - 108 * k : goal.y >= area.minY + 42 * k)
    }

    static func choose(_ w: CGRect, _ area: CGRect, _ pos: CGPoint, _ k: CGFloat,
                       _ profile: WindowProfile, drift: CGPoint = .zero) -> WindowAnchor? {
        var best: WindowAnchor?, score = CGFloat.infinity
        func consider(_ edge: WindowEdge, _ along: CGFloat) {
            let candidate = WindowAnchor(edge: edge, along: along)
            let p = candidate.point(w), goal = candidate.feet(p, k, profile)
            guard candidate.fits(p, goal, area, k) else { return }
            // Measure to the rim as well as the landing spot so the longer
            // overhead reach won't disqualify the nearest bottom edge.
            var distance = hypot(p.x - pos.x, p.y - pos.y) * 0.7 + hypot(goal.x - pos.x, goal.y - pos.y) * 0.3
            let normal = abs(edge.vertical ? drift.y : drift.x)
            let tangent = abs(edge.vertical ? drift.x : drift.y)
            if normal > max(12 * k, 1.35 * tangent) { distance -= 90 * k }
            if distance < score {
                best = candidate
                score = distance
            }
        }

        let margin = (CGFloat(profile.reach) + 53) * k, height = CGFloat(profile.height)
        let low = max(w.minY + 20 * k, area.minY + (height + 12) * k)
        let high = min(w.maxY - 20 * k, area.maxY - 70 * k)
        if low <= high {
            let along = max(low, min(high, pos.y + height * k)) - w.minY
            if w.minX >= area.minX + margin, w.minX < area.maxX { consider(.left, along) }
            if w.maxX <= area.maxX - margin, w.maxX > area.minX { consider(.right, along) }
        }
        // Even short, wide windows can be gripped from above or below.
        let left = max(w.minX + 44 * k, area.minX + (48 + dragX) * k)
        let right = min(w.maxX - 44 * k, area.maxX - 48 * k)
        if left <= right {
            let along = max(left, min(right, pos.x + dragX * k)) - w.minX
            consider(.top, along)
            consider(.bottom, along)
        }
        return best
    }
}

final class WindowInteraction {
    let id: UInt32
    private(set) var released = false
    private let profile: WindowProfile
    private var anchor: WindowAnchor
    private var previous: CGPoint, drift = CGPoint.zero
    private var time = 0.0, contact = 0.0, release = 0.0
    private var load: CGFloat = 0, direction: CGFloat = 1
    private var holding = false, slipped = false

    init?(_ w: WindowSample, area: CGRect, pos: CGPoint, size: CGFloat, profile: WindowProfile) {
        guard let choice = WindowAnchor.choose(w.frame, area, pos, size, profile) else { return nil }
        id = w.id
        self.profile = profile
        anchor = choice
        previous = choice.point(w.frame)
    }

    // Exact critically damped motion relative to a linearly moving contact.
    // The velocity before a stop survives long enough to compress the arms.
    private func follow(_ x: CGFloat, _ v: inout CGFloat, _ goal: CGFloat,
                        _ delta: CGFloat, _ dt: CGFloat) -> CGFloat {
        let rate = CGFloat(profile.spring)
        let error = x - (goal - delta), relative = v - delta / dt
        let impulse = (relative + rate * error) * dt, decay = exp(-rate * dt)
        v = delta / dt + (relative - rate * impulse) * decay
        return goal + (error + impulse) * decay
    }

    func step(_ pet: AutonomousController, _ dt: Double, _ sample: WindowSample?,
              _ area: CGRect, _ other: CGRect?) -> Bool {
        time += dt
        released = sample == nil
        let k = pet.size, a = pet.anim, h = CGFloat(dt), response = CGFloat(profile.response)
        var point = sample.map { anchor.point($0.frame) } ?? previous
        let dx = point.x - previous.x, dy = point.y - previous.y
        previous = point
        let easing = 1 - exp(-20 * h)
        drift.x += (dx / h - drift.x) * easing
        drift.y += (dy / h - drift.y) * easing

        // Use the observation pause to read initial intent, then lock the edge.
        let reaction = 0.085
        if time >= reaction, time - dt < reaction, let w = sample,
           let chosen = WindowAnchor.choose(w.frame, other ?? area, pet.pos, k, profile, drift: drift) {
            anchor = chosen
            point = chosen.point(w.frame)
            previous = point
        }
        let edge = anchor.edge
        let goal = anchor.feet(point, k, profile)
        let outside = !anchor.fits(point, goal, area, k) && other.map { anchor.fits(point, goal, $0, k) } != true
        let jumped = hypot(dx, dy) > max(100, 3400 * h)
        if release > 0 || outside || jumped || released {
            if release == 0 { slipped = jumped || outside }
            release += dt
        }

        if release > 0 && (!holding || slipped || release > 0.12) {
            // Skid to a halt instead of following a snapped or maximized window.
            let brake = exp(-(slipped ? 16 : 27) * response * h)
            pet.velocity.x *= brake
            pet.velocity.y *= brake
            let stop = CGPoint(x: pet.pos.x + pet.velocity.x * h, y: pet.pos.y + pet.velocity.y * h)
            if area.contains(stop) || other?.contains(stop) == true { pet.pos = stop }
            else { pet.velocity = .zero }
            a.play(slipped && release < 0.14 ? .drag : .idle)
            a.gait = 0.8
            if release < 0.32 { return true }
            pet.velocity = .zero
            return false
        }

        let startX = pet.pos.x
        if !holding {
            let close = hypot(goal.x - pet.pos.x, goal.y - pet.pos.y) < 125 * k
            if time < reaction {
                pet.velocity = .zero
                pet.turn(dt, close ? edge.facing : Float(atan2(goal.y - pet.pos.y, goal.x - pet.pos.x)))
                a.play(.idle)
                return true
            }
            pet.move(dt, goal: goal, drift: drift, limit: min(1440, 1320 * k), facing: close ? edge.facing : nil)
            if hypot(goal.x - pet.pos.x, goal.y - pet.pos.y) > 9 * k ||
                abs(wrapAngle(a.heading - edge.facing)) > 0.13 || hypot(drift.x, drift.y) > 550 * k { return true }
            holding = true
        } else {
            var v = pet.velocity
            let x = follow(pet.pos.x, &v.x, goal.x, dx, h)
            let y = follow(pet.pos.y, &v.y, goal.y, dy, h)
            if abs(x - goal.x) > 10 * k || abs(y - goal.y) > 14 * k ||
                hypot(drift.x, drift.y) > 670 * k || hypot(x - pet.pos.x, y - pet.pos.y) > (1000 * h + 3) * k {
                slipped = true
                release = dt
                a.play(.drag)
                return true
            }
            pet.velocity = v
            pet.pos = CGPoint(x: x, y: y)
        }

        contact += dt
        if contact > dt { pet.turn(dt, edge.facing) }
        // A tangential slide along a sill must not invent a vertical push.
        let normal = edge.inward * (edge.vertical ? drift.y : drift.x) / k
        let speed = hypot(drift.x, drift.y) / k
        if abs(normal) > 10 { direction = normal > 0 ? 1 : -1 }
        let effort = edge.vertical ? max(-1, min(1, normal / 210)) : direction * min(speed / 210, 1)
        load += (effort - load) * (1 - exp(-11 * response * h))
        let error = edge.vertical ? pet.pos.y - goal.y : pet.pos.x - goal.x
        let impact = max(-1, min(1, Float(error * edge.inward / (10 * k))))
        let grip = smooth(Float(contact) * profile.response / 0.115)
        if edge.vertical {
            a.play(.drag)
            a.gait = Animator.walkGait(speed)
        } else {
            // Side walkers reverse the stride while keeping the same grip.
            let projected = edge.inward * (pet.pos.x - startX) / (h * k * CGFloat(abs(cos(edge.facing))))
            let travel = abs(normal) < 10 ? direction * speed : projected
            a.gait = max(-7, min(7, Float(travel) / profile.stride))
            a.play(.walk)
        }
        let outline = 3.4 * pet.outlineWidth * edge.inward
        let x = (point.x - pet.pos.x) / k - (edge.vertical ? 0 : outline)
        let y = (point.y - pet.pos.y) / k - (edge.vertical ? outline : 0)
        a.brace = WindowPose(x: Float(x), y: Float(y), load: Float(load), impact: impact,
                             grip: grip, step: smooth(Float(speed / 35)), edge: edge)
        return true
    }
}
