import simd

extension EousRig {
    private static let sleeveRadii: [Float] = [4.45, 5.28, 5.94, 6.18, 5.65, 4.56, 3.12, 1.45]

    func limbs(_ r: Rig, _ s: Style, _ flex: EousFlex, _ local: (Float, Float, Float) -> V3) {
        let p = r.pose
        for side in [Float(1), -1] {
            let out = r.left * side
            let shoulder = local(0, 24 * mix(s.chub, s.head, 0.31) * side, 41)
            var tip = side > 0 ? p.fl : p.fr
            tip += out * (25 * (s.chub - 1) * smooth((abs(tip.y) - 10) / 15))

            // Hanging flippers follow the coat first, then sweep out at the
            // tips. Release that curve when lifting or wrapping around the coat.
            let reach = tip - shoulder
            let spread = simd_dot(reach, out), drop = -simd_dot(reach, r.up)
            let drape = smooth((drop - 5) / 14) * smooth((spread - 4) / 7)
            let wrap = smooth((4 - spread) / 16)
            let raised = smooth((18 - drop) / 20)
            let sideBend = mix(2, -0.31 * spread, drape) + 6.6 * wrap
            let elbow = out * sideBend - r.forward * 0.8 - r.up * (2.6 * raised)
            chain(r, shoulder, tip, elbow, flex.armLag(side), side, arm: true, drape: drape)
        }
        for side in [Float(1), -1] {
            let hip = local(0, 11.8 * side * s.chub, 16)
            var sole = side > 0 ? p.hl : p.hr
            let step = smooth((sole.z - 4) / 7)
            sole.z += 4 * (r.limbs.thickness - 1)
            let knee = r.forward * (1.1 + 2 * step) + r.left * (side * (0.5 + step))
            chain(r, hip, sole, knee, flex.legLag(side), side, arm: false)
        }
    }

    private func chain(_ r: Rig, _ root: V3, _ tip: V3, _ bend: V3, _ lag: V3,
                       _ side: Float, arm: Bool, drape: Float = 0) {
        let profile = Self.sleeveRadii
        let count = arm ? profile.count - 1 : 3
        let span = simd_distance(root, tip)
        let axis = (tip - root) / max(0.001, span)
        var joints = [(point: root, distance: Float(0))]
        joints.reserveCapacity(count + 1)
        for i in 1...count {
            let t = Float(i) / Float(count)
            // Only bend across the chord. Even when a limb folds up, the
            // lagging joints cannot pass one another or pull a planted tip.
            // Bias the hanging curve toward the lower half of the flipper.
            let offset = bend * (1 + 0.8 * drape * (t - 0.5)) + lag * (0.5 + t)
            let bow = offset - axis * simd_dot(axis, offset)
            let limit = min(1, 0.27 * span / max(0.001, simd_length(bow)))
            let point = i == count ? tip : mix(root, tip, t) + bow * (4 * t * (1 - t) * limit)
            let prev = joints[i - 1]
            joints.append((point, prev.distance + simd_distance(prev.point, point)))
        }

        // Carry a single taper and a continuous texture coordinate along
        // the whole arc. Flatten the bulge when neighbouring joints crowd.
        let length = joints[count].distance
        let ankle = 4 * r.limbs.thickness
        let thigh = min(8.4 * r.limbs.thickness, ankle + 0.72 * length)
        let fullness = smooth((length - 6) / 13)
        var radius = arm ? profile[0] : thigh
        var from: Float = 0
        for i in 1...count {
            let a = joints[i - 1].point, b = joints[i].point
            let to = i == count ? 1 : joints[i].distance / max(0.001, length)
            let next = arm ? mix(mix(profile[0], profile[count], to), profile[i], fullness) : mix(thigh, ankle, to)
            let part: Part = arm ? (i == 1 ? .foreleg : .forelow) : (i == count ? .paw : .hindleg)
            r.add(a, radius, b, next, part, 0, r.forward, from, to, side)
            radius = next
            from = to
        }
        r.guide(joints.map { r.flat($0.point) })
    }
}
