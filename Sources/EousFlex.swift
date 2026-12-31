import Foundation
import simd

/// Secondary motion belongs to one animator. The rig only samples it, so
/// opening the bone overlay or redrawing a frame cannot advance a spring.
final class EousFlex {
    typealias Sample = SIMD4<Float>
    static let spineSegments = 8, earSegments = 8, ribbonSegments = 4

    /// Displacement relative to a moving root. Stiffness falls toward the
    /// free end. Each link also feels the previous link's deflection.
    private struct Chain {
        struct Joint {
            var lag = Sample.zero, velocity = Sample.zero
        }
        var joints: [Joint]
        let rate, falloff: Float

        init(_ count: Int, _ root: Float, _ tip: Float) {
            joints = Array(repeating: Joint(), count: count)
            rate = root
            falloff = root - tip
        }

        mutating func step(_ delta: Sample, _ h: Float) {
            var parent = Sample.zero
            for i in joints.indices {
                let t = Float(i + 1) / Float(joints.count)
                let omega = rate - t * falloff
                var joint = joints[i]
                joint.lag += delta * t
                joint.velocity += (parent * 0.34 - joint.lag) * (omega * omega * h)
                joint.velocity /= 1 + 1.26 * omega * h
                joint.lag += joint.velocity * h
                parent = joint.lag
                joints[i] = joint
            }
        }
    }

    private var spine = Chain(spineSegments, 46, 20)
    private var leftEar = Chain(earSegments, 44, 15), rightEar = Chain(earSegments, 42, 16)
    private var upper = Chain(ribbonSegments, 37, 14), lower = Chain(ribbonSegments, 42, 17)
    private var arms = [Chain(1, 24, 24), Chain(1, 24, 24)]
    private var legs = [Chain(1, 34, 34), Chain(1, 34, 34)]
    private var previous: Pose?
    private var heading: Float = 0

    init(_ p: Pose? = nil, _ heading: Float = 0) {
        previous = p
        self.heading = heading
    }

    func step(_ p: Pose, _ angle: Float, _ dt: Float) {
        let last = previous ?? p
        let turn = previous == nil ? 0 : wrapAngle(angle - heading + p.headYaw - last.headYaw)
        previous = p
        heading = angle
        guard dt > 0 else { return }

        // Integrate at most 1/240 s at a time, distributing a frame's change
        // in pose across the substeps even when a display link skips a beat.
        let interval = min(dt, 0.2)
        let count = max(1, Int(ceil(interval * 240)))
        let n = Float(count), h = interval / n
        let pitch = p.headPitch - last.headPitch, roll = p.headRoll - last.headRoll
        let lift = p.hip.z + p.lift - last.hip.z - last.lift + 36 * (p.squash - last.squash)
        let sway = p.hip.y - last.hip.y
        let body = Sample(18 * pitch, 18 * roll - 0.7 * sway - 2.8 * turn, lift, -0.29 * turn) / n
        let fold = p.earBack - last.earBack
        let bend = -1.15 * fold - 0.5 * (p.earSwing - last.earSwing) - 0.28 * pitch
        let lateral = 0.5 * roll - 0.25 * turn - 0.5 * (p.tailSide - last.tailSide)
        let ears = Sample(bend, lateral, lift * 0.013, turn * 0.42) / n
        let cloth = Sample(turn * 13 + 10 * pitch, -lift * 0.63 - 11 * roll, 0, 0) / n
        let fl = Sample(last.fl - p.fl, 0) * (0.36 / n), fr = Sample(last.fr - p.fr, 0) * (0.36 / n)
        let hl = Sample(last.hl - p.hl, 0) * (0.28 / n), hr = Sample(last.hr - p.hr, 0) * (0.28 / n)
        for _ in 0..<count {
            spine.step(body, h)
            leftEar.step(ears, h)
            rightEar.step(ears, h)
            upper.step(cloth, h)
            lower.step(cloth * 0.82, h)
            arms[0].step(fl, h); arms[1].step(fr, h)
            legs[0].step(hl, h); legs[1].step(hr, h)
        }
    }

    func spineLag(_ i: Int) -> Sample { i == 0 ? .zero : spine.joints[i-1].lag }

    func earLag(_ side: Float, _ i: Int) -> V2 {
        let d = side > 0 ? leftEar.joints[i].lag : rightEar.joints[i].lag
        return V2(clamp(d.x + d.z + d.w * side, -0.85, 0.85), clamp(d.y, -0.48, 0.48))
    }

    func ribbonLag(_ side: Float, _ i: Int) -> V2 {
        let d = side > 0 ? upper.joints[i].lag : lower.joints[i].lag
        return V2(clamp(d.x, -7, 7), clamp(d.y, -5, 5))
    }

    private func limited(_ a: Sample, _ limit: Float) -> V3 {
        V3(a.x, a.y, a.z) * (limit / max(limit, simd_length(a)))
    }

    func armLag(_ side: Float) -> V3 { limited(arms[side > 0 ? 0 : 1].joints[0].lag, 5) }
    func legLag(_ side: Float) -> V3 { limited(legs[side > 0 ? 0 : 1].joints[0].lag, 2) }
}
