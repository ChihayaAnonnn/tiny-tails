import Foundation
import simd

/// Follow turns and shoulder motion independently of the draw rate.
struct CapeMotion {
    private var previous: Float?
    private(set) var bend = V2()
    private(set) var phase: Float

    init(phase: Float = 0) { self.phase = phase }

    mutating func step(_ dt: Float, _ heading: Float, _ shoulderSpeed: Float, _ push: Float, _ wind: Float) {
        let turn = wrapAngle(heading - (previous ?? heading)) / max(dt, 0.001)
        previous = heading
        bend.x += (clamp(turn / 10, -1, 1) - bend.x) * (1 - exp(-9 * dt))
        let rise = clamp(push * 0.6 - shoulderSpeed / 160, -1, 1)
        bend.y += (rise - bend.y) * (1 - exp(-12 * dt))
        phase = wrapAngle(phase + dt * (4 + 13 * wind))
    }
}

extension Rig {
    /// Keep the tail base under a streaming cape and let the tip curl past its hem.
    func tailUnderCape(_ angle: Float, _ distance: Float) -> Float {
        if capeWind == 0 || angle <= 0.04 { return angle }
        let cover = smooth(capeWind / 0.85) * (1 - smooth((distance - 18) / 16))
        return mix(angle, 0.04, cover)
    }

    /// Five overlapping strips follow the curved back. The loose hem carries
    /// the most flutter and lateral displacement.
    func cape(_ style: Style, _ waist: V3, _ dorsal: V3, _ hr: Float, _ cr: Float, _ motion: CapeMotion) {
        let collar = mix(pose.chest, pose.head, 0.4)
        let axis = simd_normalize(pose.head - pose.chest)
        let front = simd_normalize(V3(axis.z + 0.001, 0, -axis.x))
        let radius = 12.4 * max(style.chub, headScale)
        func aboveFloor(_ p: V3, _ thickness: Float) -> V3 {
            var point = p
            if !rolling { point.z = max(point.z, (thickness - pose.lift) / (1 + pose.squash)) }
            return point
        }
        func ring(_ angle: Float) -> V3 {
            let offset = front * (0.9 * cos(angle)) + V3(0, sin(angle), 0)
            return aboveFloor(collar + offset * radius, 4)
        }
        let rear = simd_normalize(pose.hip - pose.chest)
        let spread = clamp((hr + cr) / 27, 0.85, 1.24)
        let loose = 1 - 0.84 * pose.tuck
        let speed = capeWind * loose
        let rise = (7 * speed + 5 * motion.bend.y) * loose
        let sway = 16 * motion.bend.x * loose
        let wave = (0.65 + 3.5 * speed) * loose
        let phase = motion.phase
        let shoulderLine = pose.chest + dorsal * cr
        let backLine = waist + dorsal * ((cr + hr) * 0.48 + 2 + speed * 3)
        let hipLine = pose.hip + dorsal * (hr + 1 + 5 * speed)
        for strip in -2...2 {
            let side = Float(strip) * 0.5
            let edge = side * 13 * spread
            let root = ring(.pi - side * 0.2 * .pi)
            let shoulder = aboveFloor(shoulderLine + V3(0, edge * 0.72, 1), 4.2)
            let back = aboveFloor(backLine + V3(0, edge * 0.84, 0), 4.6)
            var hip = hipLine + V3(0, edge + sway * 0.15, rise * 0.3)
            let flutter = rise * 0.5 + wave * sin(phase + side)
            var outer = hip + rear * ((6 + 7 * speed) * loose) + V3(0, side + sway * 0.32, flutter)
            let drop = -14 + 15 * speed + rise * 0.65 + wave * sin(phase - 1.6 + side)
            var hem = outer + V3(-6 - 12 * speed, side * 2 + sway * 0.53, drop) * loose
            hip = aboveFloor(hip, 7); outer = aboveFloor(outer, 6); hem = aboveFloor(hem, 5)
            add(root, 4, shoulder, 4.2, .acc, 2)
            add(shoulder, 4.2, back, 4.6, .acc, 3)
            add(back, 4.6, hip, 4.8, .acc, 3)
            add(hip, 4.8, outer, 4.9, .acc, 3)
            add(outer, 4.9, hem, 4.4, .acc, 3)
            if strip == 0 { out.cape = [flat(root), flat(shoulder), flat(back), flat(hip), flat(outer), flat(hem)] }
        }
        var prev = ring(0)
        for i in 1...10 {
            let point = ring(Float(i) * 0.2 * .pi)
            add(prev, 2.8, point, 2.8, .acc, 0)
            prev = point
        }
    }
}
