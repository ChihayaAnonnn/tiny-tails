import Foundation

/// Two damped joints follow the tail root. Advance once per animation step
/// so additional renders and Studio guides cannot add energy.
final class TailMotion {
    private struct Joint {
        var lag = V3(), velocity = V3()
        mutating func follow(_ target: V3, _ delta: V3, _ rate: Float, _ dt: Float) {
            lag += delta
            velocity += (target - lag) * (rate * rate * dt)
            velocity /= 1 + 1.5 * rate * dt
            lag += velocity * dt
        }
    }

    private var middle = Joint(), tip = Joint()
    private var previous: V3?
    private let middleRate, tipRate: Float

    init(_ middleRate: Float, _ tipRate: Float) {
        self.middleRate = middleRate
        self.tipRate = tipRate
    }

    /// World yaw, elevation and height. Local tail sway opposes the heading.
    private func root(_ p: Pose, _ heading: Float) -> V3 {
        V3(heading - p.tailSide, p.tailUp, (p.hip.z + p.tailBase.z) * (1 + p.squash) + p.lift)
    }

    func reset(_ pose: Pose, _ heading: Float) {
        previous = root(pose, heading)
        middle = Joint()
        tip = Joint()
    }

    func step(_ pose: Pose, _ heading: Float, _ dt: Float) {
        let current = root(pose, heading)
        var delta = (previous ?? current) - current
        previous = current
        delta.x = wrapAngle(delta.x)
        let interval = min(dt, 0.2), steps = max(1, Int(ceil(interval * 240)))
        let h = interval / Float(steps)
        delta /= Float(steps)
        for _ in 0..<steps {
            middle.follow(.zero, delta, middleRate, h)
            tip.follow(middle.lag, delta, tipRate, h)
        }
    }

    func bend(_ u: Float, _ length: Float) -> (side: Float, up: Float) {
        let lag = middle.lag * (2 * u * (1 - u)) + tip.lag * (u * u)
        return (clamp(-lag.x, -1.25, 1.25), clamp(lag.y + lag.z / length, -0.65, 0.65))
    }
}
