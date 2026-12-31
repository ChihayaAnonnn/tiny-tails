import Foundation

final class CatRig: AnimalRig {
    override var movementRate: Float { 46 }
    override func createTailMotion() -> TailMotion? { TailMotion(28, 19) }
    override var window: WindowProfile? {
        WindowProfile(reach: 53, height: 34, spring: 36,
                      stride: 52, stance: 0.6, width: 8, spread: 9)
    }
    override var forepaw: PawShape { PawShape(radius: 5.4, length: 4, shorten: 2) }

    // Positive load drives the shoulders into the frame. Backing up, the hips
    // sit lower, the chin rises and the forelegs straighten under tension.
    override func braceSide(_ p: inout Pose, _ phase: Float, _ contact: WindowPose, _ window: WindowProfile) {
        let push = max(0, contact.load), pull = max(0, -contact.load)
        let hit = contact.impact, effort = abs(contact.load)
        let swing = sin(phase * 2 * .pi) * contact.step
        let bob = cos(phase * 4 * .pi) * contact.step
        let lean = 10 * push - 13 * pull + 5 * hit
        p.hip = V3(-14 + 3 * push, 2 * swing, 26 - 5 * pull + 1.7 * bob)
        p.chest = V3(6 + lean, -2 * swing, 45 - 11 * push + 4 * pull + bob - 3 * hit)
        p.head = V3(9 + 0.8 * lean, -2 * swing, 71 - 8 * push + 5 * pull + bob - 5 * hit)
        p.headPitch = 0.07 - 0.28 * push + 0.27 * pull - 0.11 * hit
        p.headRoll = 0.07 * swing
        p.headYaw = -0.29 * Float(contact.side) + 0.05 * swing
        p.earBack = 0.13 + 0.62 * effort + 0.17 * hit
        p.eyeOpen = 1 - 0.23 * effort - 0.55 * max(0, hit)
        p.mouth = 0.38 * smooth((effort - 0.45) * 2)
        p.tailUp = 0.75 - 0.68 * push + 0.28 * pull + 0.17 * bob - 0.21 * hit
        p.tailSide = -0.54 * swing
        p.tailCurl = 0.25 + 0.25 * pull
        p.squash = -0.045 * hit
        p.hl = V3(-16, 9, 5) + window.footfall(phase, 9) * contact.step
        p.hr = V3(-16, -9, 5) + window.footfall(phase + 0.5, 9) * contact.step
    }

    override func walk(_ p: inout Pose, _ phase: Float) {
        // Four beats. Each hind paw follows the front paw on the same track.
        p.fl += Pose.stride(phase, 15, 8, 0.61)
        p.fr += Pose.stride(phase + 0.5, 15, 8, 0.61)
        p.hl += Pose.stride(phase + 0.22, 15, 7, 0.61)
        p.hr += Pose.stride(phase + 0.72, 15, 7, 0.61)
        let w = phase * 2 * .pi
        p.chest.y = -1.6 * sin(w); p.hip.y = 1.6 * sin(w + 0.7)
        p.chest.z += 1.3 * cos(2 * w); p.hip.z -= 1.5 * cos(2 * w - 0.4)
        p.head += V3(1 + sin(2 * w), 0, 0.7 * cos(2 * w - 0.6) - 2)
        p.headRoll = 0.045 * sin(w)
        p.tailSide = 0.24 * sin(w - 0.6); p.tailUp += 0.06 * cos(2 * w)
        p.tailWave = 0.12
    }

    override func run(_ p: inout Pose, _ phase: Float) {
        // The hind pair passes outside the tucked wrists before pushing off.
        p.fl += Pose.stride(phase, 19, 13, 0.29)
        p.fr += Pose.stride(phase - 0.065, 19, 13, 0.29)
        p.hl += Pose.stride(phase - 0.47, 20, 12, 0.29)
        p.hr += Pose.stride(phase - 0.53, 20, 12, 0.29)
        let w = (phase - 0.9) * 2 * .pi, reach = cos(w), pitch = sin(w)
        let gather = (1 - reach) * 0.5
        p.hl.y += 3 * gather; p.hr.y -= 3 * gather
        p.hip = V3(-17 - 6 * reach, 0, 32 + 4 * pitch)
        p.chest = V3(12 + 5 * reach, 0, 31 - 4 * pitch)
        p.head = V3(27 + 5 * reach, 0, 50 - 3 * sin(w - 0.35))
        p.hipR = 13.5; p.chestR = 12.5
        p.headPitch = 0.14 - 0.11 * pitch; p.earBack = 0.4 + 0.16 * reach
        p.tailUp = 0.52 - 0.18 * pitch; p.tailCurl = 0.065 + 0.05 * gather
        p.squash = -0.04 * reach
    }

    override func purr(_ p: inout Pose, _ time: Float, _ phase: Float) {
        // Knead with alternating forepaws and keep the hind feet planted.
        let knead = sin(time * 12)
        p.fl += V3(4 - 2 * knead, 0, 9 * max(0, knead))
        p.fr += V3(4 + 2 * knead, 0, 9 * max(0, -knead))
        p.chest += V3(1, -2 * knead, -4)
        p.head.z -= 5; p.headPitch = 0.15; p.headRoll = 0.11 * knead
    }

    override func tap(_ p: inout Pose, _ act: Act, _ elapsed: Float) {
        super.tap(&p, act, elapsed)
        if elapsed >= 0.3 || act == .bothPaws { return }
        let side: Float = act == .leftPaw ? 1 : -1
        p.chest.y = side * (elapsed < 0.07 ? -2 : 2)
        p.headRoll = -0.1 * side
        p.tailSide -= 0.2 * side
    }

    override func finishPose(_ p: inout Pose, _ act: Act, _ time: Float) { p.earSwing = p.earBack }

    override func torso(_ rig: Rig, _ hipRadius: Float, _ chestRadius: Float, _ dorsal: V3) -> V3 {
        let p = rig.pose
        let flex = smooth((38 - (p.chest.x - p.hip.x)) / 20) * smooth((min(p.chest.z, p.hip.z) - 23) / 7)
        return rig.archedTorso(hipRadius, chestRadius, dorsal, 1 + 5.5 * flex, 0.46)
    }

    override func legs(_ rig: Rig) {
        let p = rig.pose
        for (i, pad) in [p.fl, p.fr, p.hl, p.hr].enumerated() {
            let side: Float = i % 2 == 0 ? 1 : -1
            let fold = forepaw.fold(pad.z)
            let toe = pad + forepaw.offset(fold, side)
            if i < 2 {
                // The shoulder blade slides over the ribs as the paw reaches.
                let reach = clamp((pad.x - p.chest.x) / 18, -1, 1)
                let shoulder = p.chest + V3(3 * reach, side * 6, -2 + 2 * fold)
                let elbow = mix(shoulder, pad, 0.43) + V3(-4 - 3 * fold, side, 0)
                let wrist = mix(shoulder, pad, 0.78) + V3(1 + 4 * fold, 0, 0.5)
                rig.jointedLeg(shoulder, elbow, wrist, pad, toe, true, 8, 6.4, 4.7, 5.9, forepaw.radius)
            } else {
                let hip = p.hip + V3(0, side * 7, -1)
                let extend = clamp01((hip.x - pad.x) / 17)
                let knee = mix(hip, pad, 0.4) + V3(7 + 2 * fold - 3 * extend, side, -1)
                let hock = mix(hip, pad, 0.74) + V3(-5 - fold + 3 * extend, 0, 1 + 3 * fold)
                rig.jointedLeg(hip, knee, hock, pad, toe, false, 9.8, 7.4, 4.9, 6, 5.5)
            }
        }
    }
}
