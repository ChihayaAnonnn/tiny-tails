import simd

/// Measurements are in the supplied turnaround's 100-unit frame. The hood,
/// jacket and display share a continuous spine, including between joints.
final class EousRig: CharacterRig {
    static let cameraSine: Float = 0.23

    func pointerOffset(_ heading: Float) -> V2 {
        // Project the midpoint of the two flippers at the bottom of a tap.
        let reach = Self.strikeReach * (1 - Self.strikeSquash * 0.5)
        let lift = Self.strikeHeight * (1 + Self.strikeSquash)
        let sine = Self.cameraSine
        return V2(reach * cos(heading), reach * sin(heading) * sine + lift * sqrt(1 - sine*sine))
    }

    func assemble(_ r: Rig, _ s: Style, _ time: Float, _ wind: Float, _ capeMotion: CapeMotion) {
        r.material = .eous
        let p = r.pose, flex = r.eousFlex ?? EousFlex()
        let spine = EousSpine(p, s, flex, time)
        r.out.spine = spine.sections
        func local(_ f: Float, _ l: Float, _ height: Float) -> V3 {
            let d = spine.sample(height)
            let x = d.x + f * d.z - l * d.w, y = d.y + f * d.w + l * d.z
            return p.hip + r.forward * x + r.left * y + r.up * (height - 16)
        }
        let path = spine.sections.indices.map { r.flat(local(0, 0, spine.height($0))) }
        r.out.head = r.flat(local(0, 0, 46 + 9 * s.head))
        r.out.chest = r.flat(local(0, 0, 46))
        r.out.mouth = r.flat(local(23 * s.chub, 0, 47))
        r.out.earTop = path.last!
        // The capsule is a conservative bound for the continuous curved skin.
        let scale = 1 - 0.5 * p.squash
        let envelope = max(27 * s.chub, 25 * s.head) * max(1, scale)
        let slack = spine.sections.reduce(Float(0)) { bound, section in
            let expanded = max(0, hypot(section.z, section.w) - 1) * envelope
            return max(bound, hypot(section.x, section.y) + expanded)
        }
        r.add(p.hip, envelope + slack, local(0, 0, 46 + 10 * s.head), envelope + slack,
              .body, 0, r.forward, s.chub, s.head, 1 + p.squash)
        let port = local(-23 * s.chub, 0, 21.7)
        r.add(port, 5.9, local(-23 * s.chub - 5.4, 0, 21.7), 5.9, .port, 0, r.up)

        limbs(r, s, flex, local)
        r.guide(path)
        let brow = spine.height(EousFlex.spineSegments - 1)
        let tipAxis = simd_normalize(local(0, 0, 46 + 31 * s.head) - local(0, 0, brow))
        let earSide = simd_normalize(local(0, 1, brow) - local(0, -1, brow))
        let earFront = simd_normalize(simd_cross(earSide, tipAxis))
        let up = simd_cross(earFront, earSide)
        for side in [Float(1), -1] {
            ear(r, s, flex, side, local(0, 9 * side * s.head, brow), path[path.count - 2],
                earFront, earSide, up, scale)
        }
        let knot = local(1, 25.3 * mix(s.chub, s.head, 0.62), 46.3)
        scarf(r, flex, knot, time, wind)
        // Keep the bridges after the limbs so hand and foot anchors remain stable.
        r.guide([r.out.bones[0][0], r.flat(local(0, 0, 41)), r.out.bones[1][0]])
        r.guide([r.out.bones[2][0], r.out.hip, r.out.bones[3][0]])
    }

    private func ear(_ r: Rig, _ s: Style, _ flex: EousFlex, _ side: Float, _ root: V3,
                     _ brow: V2, _ front: V3, _ left: V3, _ up: V3, _ scale: Float) {
        let p = r.pose, count = EousFlex.earSegments
        let step = 27.3 * s.ears * s.head / Float(count)
        let fold = p.earBack * (1 + 0.045 * side)
        var path = [brow, r.flat(root)]
        var joint = root
        func radius(_ t: Float) -> Float {
            (4.25 + 1.86 * sin(t * 1.98)) * s.head * scale
        }
        // Integrating tangents preserves length while a fold travels up the ear.
        for i in 0..<count {
            let a = Float(i) / Float(count), b = Float(i+1) / Float(count)
            let t = (a+b)*0.5
            let lag = flex.earLag(side, i)
            let spread = side * (0.23 + 0.11*t) + p.tailSide * (0.32 + 1.3*t) + lag.y
            let axis = up * cos(spread) + left * sin(spread)
            let curve = fold * (0.06 + 2.64 * smooth((t - 0.08) / 0.95))
            let angle = clamp(curve + (0.04 + p.earSwing) * (0.22 + t) + lag.x, -0.85, 3.05)
            let next = joint + (axis * cos(angle) - front * sin(angle)) * step
            let normal = front * cos(angle) + axis * sin(angle)
            r.add(joint, radius(a), next, radius(b), .ear, 0, normal, (a-1)*27.3, (b-1)*27.3, side)
            joint = next
            let point = r.flat(joint)
            path.append(point)
            r.out.earTop.y = max(r.out.earTop.y, point.y + radius(b))
        }
        if side > 0 { r.out.leftEar = path.last } else { r.out.rightEar = path.last }
        r.guide(path)
    }

    private func scarf(_ r: Rig, _ flex: EousFlex, _ knot: V3, _ time: Float, _ wind: Float) {
        let count = EousFlex.ribbonSegments
        let radii: [Float] = [1.1, 2.45, 3.18, 2.04, 0.38]
        for side in [Float(1), -1] {
            var joint = knot, guide = [r.flat(knot)]
            for i in 0..<count {
                let t = Float(i+1) / Float(count)
                let lag = flex.ribbonLag(side, i)
                let wave = sin(time * 5 - t * 2) + 2.1 * wind * sin(time * 13 - t * 3 + side)
                let bow = sin(.pi * t) * (1.14 + 0.76 * sin(4 * time + side))
                let rise = (side > 0 ? 10 : -5.5) + 3 * wind + wave
                let back = t * (-3 - 7 * wind) + lag.x
                let across = t * (side > 0 ? 15 : 12.5) - 2 * sin(t * .pi)
                let height = rise * t - side * bow + lag.y
                let next = knot + r.left * across + r.up * height + r.forward * back
                r.add(joint, radii[i], next, radii[i+1], .ribbon, 0, r.forward, t - 1/Float(count), t, side)
                joint = next
                guide.append(r.flat(joint))
            }
            r.guide(guide)
        }
        r.add(knot - r.up * 0.6, 2.35, knot + r.up, 2.35, .knot, 0, r.forward)
    }
}
