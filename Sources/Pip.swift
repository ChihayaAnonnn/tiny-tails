import simd

/// Pip, a pocket postman. The visor and the mail emblem are painted in
/// local surface coordinates by Metal, including when the head turns.
extension BipedRig {
    func assemble(_ r: Rig, _ s: Style, _ time: Float, _ wind: Float, _ capeMotion: CapeMotion) {
        r.material = .pip
        let p = r.pose
        let axis = simd_normalize(p.chest - p.hip)
        let front = simd_normalize(V3(axis.z, 0, -axis.x))
        let middle = mix(p.hip, p.chest, 0.5)
        let width = 13 * s.chub
        r.add(p.hip, width, p.chest, width, .body, 1, front)
        r.add(p.chest, 8, p.head, 8, .joint, 0)
        let pack = middle - front * (width - 0.5)
        r.add(pack - axis * 4, 8, pack + axis * 5, 8, .satchel, 0, front)
        r.add(pack + axis * 4 - front * 3, 6, pack + axis * 6 - front * 3, 6, .trim, 0)

        // A broad radio housing, two earphones and a single folding aerial.
        let k = r.headScale
        r.add(r.headPoint(0, -7, 0), 19*k, r.headPoint(0, 7, 0), 19*k, .head, 0, r.up)
        r.out.mouth = r.flat(r.headPoint(18, 0, -5))
        for side in [Float(1), -1] {
            let e = r.headPoint(-1, 23 * side, 0)
            r.add(e, 10*k, e, 10*k, .receiver, 0, r.left * side)
        }
        let base = r.headPoint(-1, 0, 18)
        let angle = p.earBack * 1.36 + p.earSwing
        let tip = base + (r.up * cos(angle) - r.forward * sin(angle)) * (14 * k * s.ears)
        r.add(base, 3.6*k, base, 3.6*k, .joint, 0)
        r.add(base, 1.65*k, tip, 1.65*k, .joint, 0)
        r.add(tip, 5*k, tip, 5*k, .aerial, 0)
        let ball = r.flat(tip)
        r.out.earTop.y = max(r.out.earTop.y, ball.y + 5*k)

        for side in [Float(1), -1] {
            let shoulder = p.chest + V3(0, width * side, -2)
            var hand = side > 0 ? p.fl : p.fr
            hand.y += side * (width - 13) * smooth((abs(hand.y) - 10) / 10)
            let elbow = mix(shoulder, hand, 0.5) + V3(-3, 2 * side, 0)
            r.add(shoulder, 4.8, elbow, 4, .joint, 1)
            r.add(elbow, 4, hand, 4.5, .joint, 1)
            let cuff = mix(elbow, hand, 0.4)
            r.add(cuff, 5.6, hand, 5.7, .white, 0)
            r.add(hand, 6.4, hand, 6.4, .mitten, 0)
            r.guide([r.flat(shoulder), r.flat(elbow), r.flat(hand)])
        }
        for side in [Float(1), -1] {
            let hip = p.hip + V3(0, 8 * side, 0)
            let foot = side > 0 ? p.hl : p.hr
            let size = r.limbs.pawSize, leg = 4.7 * r.limbs.thickness
            let center = foot + V3(0, side * 1.8 * max(0, size - 1), 6 * (size - 1))
            let knee = mix(hip, center, 0.5) + V3(3 + 2 * clamp01((foot.z - 6) / 7), 0, 0)
            r.add(hip, leg, knee, leg, .joint, 1)
            r.add(knee, leg, center, leg, .joint, 1)
            let heel = center - V3(3 * size, 0, 0), toe = center + V3(4 * size, 0, 0)
            r.add(heel, 6 * size, toe, 6 * size, .paw, 0)
            r.guide([r.flat(hip), r.flat(knee), r.flat(center), r.flat(toe)])
        }
        r.guide([r.out.hip, r.out.chest, r.out.head])
        r.guide([r.out.head, r.flat(base), ball])
    }
}
