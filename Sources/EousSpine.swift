import simd

/// Four intervals below the scarf, four above. Each section stores the
/// center displacement (xy) and a scaled unit vector (zw) for width and
/// twist. The Metal skin uses the inverse of the same section transform.
struct EousSpine {
    typealias Section = SIMD4<Float>
    let sections: [Section]
    let head: Float

    init(_ p: Pose, _ s: Style, _ flex: EousFlex, _ time: Float) {
        head = s.head
        let active = 1 - smooth(abs(p.rollY) / 0.65)
        let curl = (p.headPitch - 0.13) * 7.6 + p.tuck * 1.35
        let bend = p.headRoll * 9 - p.hip.y * 0.57
        let breath = sin(time * 2.65)
        sections = (0...EousFlex.spineSegments).map { i in
            let t = Float(i) / Float(EousFlex.spineSegments)
            let arc = sin(t * .pi), belly = sin(min(1, t * 1.82) * .pi)
            let lag = flex.spineLag(i)
            let x = arc * curl + belly * (0.32 + 0.42 * breath) + clamp(lag.x, -4, 4)
            let y = arc * bend + clamp(lag.y, -4, 4)
            let radial = 0.014 * breath - 0.54 * p.squash + 0.028 * p.tuck + 0.008 * lag.z
            let width = 1 + active * belly * clamp(radial, -0.065, 0.095)
            let twist = active * (clamp(lag.w, -0.19, 0.19) - p.headYaw * 0.44 * arc)
            return Section(x * active, y * active, width * cos(twist), width * sin(twist))
        }
    }

    func height(_ i: Int) -> Float {
        let half = Float(EousFlex.spineSegments / 2)
        let t = Float(i) / half
        return t <= 1 ? 16 + 30 * t : 46 + 31 * head * (t - 1)
    }

    /// Catmull-Rom interpolation also drives mounts between the control points.
    func sample(_ height: Float) -> Section {
        let t = height < 46 ? (height - 16) / 30 : 1 + (height - 46) / (31 * head)
        let last = sections.count - 1
        let u = clamp(t * Float(last) * 0.5, 0, Float(last))
        let i = min(Int(u), last - 1), f = u - Float(i)
        let a = sections[max(0, i-1)], b = sections[i], c = sections[i+1], d = sections[min(last, i+2)]
        let v = (c - a) * 0.5, w = (d - b) * 0.5
        let chord = c - b
        return b + f * (v + f * (3 * chord - 2 * v - w + f * (v + w - 2 * chord)))
    }
}
