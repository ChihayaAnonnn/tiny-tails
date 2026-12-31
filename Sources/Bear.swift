import Foundation

final class BearRig: AnimalRig {
    override var movementRate: Float { 37 }
    override var cadenceScale: Float { 0.83 }
    override var window: WindowProfile? {
        WindowProfile(reach: 57, height: 33, spring: 26,
                      stride: 60, stance: 0.68, width: 11, spread: 10)
    }
    override var forepaw: PawShape { PawShape(radius: 6.5, length: 5, shorten: 0, travel: 9, drop: 2, splay: 1, ground: 6) }

    override func braceSide(_ p: inout Pose, _ phase: Float, _ contact: WindowPose, _ window: WindowProfile) {
        // Shift the whole ribcage over a supporting leg. Both feet stay down
        // briefly at each transfer, with a second, deeper sink on a hard stop.
        let push = max(0, contact.load), pull = max(0, -contact.load)
        let beat = phase * 2 * .pi, hit = contact.impact
        let shift = sin(beat - 0.55) * contact.step
        let sink = (1 + cos(2 * beat - 0.8)) * contact.step + 6 * abs(hit)
        let lean = 8 * push - 11 * pull + 6 * hit
        p.hip = V3(-10 + 5 * push, 4 * shift, 26 - 6 * pull - sink)
        p.chest = V3(5 + lean, 3 * shift, 48 - 8 * push + 4 * pull - 1.3 * sink)
        p.head = V3(6 + 0.76 * lean, 2 * shift, 75 - 6 * push + 4 * pull - 1.5 * sink)
        p.headPitch = 0.09 - 0.21 * push + 0.21 * pull - 0.16 * hit
        p.headRoll = -0.09 * shift
        p.headYaw = -0.35 * Float(contact.side)
        p.earBack = 0.1 + 0.45 * abs(contact.load) + 0.35 * abs(hit)
        p.eyeOpen = 1 - 0.35 * abs(contact.load) - 0.58 * abs(hit)
        p.mouth = 0.38 * smooth((abs(contact.load) - 0.35) * 2)
        p.squash = -0.09 * abs(hit)
        p.hl = V3(-13, 13, 6) + window.footfall(phase, 6) * contact.step
        p.hr = V3(-13, -13, 6) + window.footfall(phase + 0.5, 6) * contact.step
    }

    override func rest(_ time: Float) -> Pose {
        var p = Pose.still
        p.hip = V3(-15, 0, 27)
        p.chest = V3(12, 0, 30)
        p.head = V3(24, 0, 49)
        p.fl = V3(15, 11, 6)
        p.fr = V3(15, -11, 6)
        p.hl = V3(-17, 12, 6)
        p.hr = V3(-17, -12, 6)
        p.hipR = 16
        p.chestR = 17
        p.eyeOpen = 1
        p.headPitch = 0.18
        p.headRoll = 0.045 * sin(time * 1.7)
        return p
    }

    override func move(_ p: inout Pose, _ phase: Float, _ act: Act) {
        // A lateral sequence: each hind foot lands before the front foot
        // on the same side. The shoulders carry most of the weight.
        let run = act == .run
        let reach: Float = run ? 15 : 9, lift: Float = run ? 9 : 6
        let contact: Float = run ? 0.46 : 0.68
        p.fl += Pose.stride(phase, reach, lift, contact)
        p.fr += Pose.stride(phase + 0.5, reach, lift, contact)
        p.hl += Pose.stride(phase + 0.2, reach, lift - 1, contact)
        p.hr += Pose.stride(phase + 0.7, reach, lift - 1, contact)
        let w = phase * 2 * .pi, sway = sin(w), load = sin(2 * w)
        p.chest.y = 3 * sway; p.hip.y = 2.5 * sin(w + 1.25)
        p.chest.z -= (run ? 3 : 1.6) * load
        p.hip.z -= (run ? 2 : 1.2) * sin(2 * w + 2.5)
        p.head = V3(run ? 29 : 26, 2 * sway, (run ? 43 : 48) - 2 * sin(2 * w - 0.65))
        p.headRoll = -0.11 * sway
        p.squash = -(run ? 0.045 : 0.02) * load
        if act == .drag {
            bow(&p)
            p.fl = V3(32, 8, 6); p.fr = V3(32, -8, 6)
        }
    }

    override func sit(_ p: inout Pose, _ time: Float) {
        // Weight on the rump, hind soles forward, forepaws over the belly.
        let breath = sin(time * 1.9)
        p.hip = V3(-6, 0, 19); p.chest = V3(0, 0, 39 + 0.6 * breath)
        p.head = V3(7, 0, 61 + breath)
        p.fl = V3(20, 12, 23 + breath); p.fr = V3(20, -12, 23 + breath)
        p.hl = V3(12, 15, 7); p.hr = V3(12, -15, 7)
    }

    override func loaf(_ p: inout Pose, _ time: Float) {
        p.hip = V3(-14, 0, 18); p.chest = V3(9, 0, 18 + 0.8 * sin(time * 1.55))
        p.head = V3(25, 0, 25); p.headPitch = -0.16; p.headRoll = -0.14
        p.fl = V3(26, 9, 6); p.fr = V3(26, -9, 6)
        p.hl = V3(-11, 12, 6); p.hr = V3(-11, -12, 6)
    }

    override func bow(_ p: inout Pose) {
        p.hip.z = 30; p.chest = V3(10, 0, 21); p.head = V3(25, 0, 36)
        p.fl = V3(33, 11, 6); p.fr = V3(33, -11, 6)
    }

    override func finishPose(_ p: inout Pose, _ act: Act, _ time: Float) {
        // Keep the broad ribcage through shared actions such as playing
        // with a toy. Let the shoulders sink when a heavy paw lands.
        p.chestR = max(p.chestR, 17)
        p.hipR = max(p.hipR, 16)
        if act == .idle { p.chest.z += 0.65 * sin(time * 1.9) }
        if act == .leftPaw || act == .rightPaw || act == .bothPaws {
            let load = clamp01(-p.squash * 9)
            p.chest.z -= 3 * load; p.head.z -= 4 * load
            p.chest.y += act == .leftPaw ? 3 * load : act == .rightPaw ? -3 * load : 0
            p.lift *= 0.55
        }
    }

    override func muzzle(_ rig: Rig) { rig.muzzle(9, 15, -6, 7, 3) }

    override func tail(_ rig: Rig, _ style: Style, _ time: Float) -> [V2] { rig.shortTail(style, 4, V3(-3, rig.pose.tailSide * 2, 2 + rig.pose.tailUp), .tail) }

    override func legs(_ rig: Rig) {
        let pose = rig.pose
        for (i, pad) in [pose.fl, pose.fr, pose.hl, pose.hr].enumerated() {
            let front = i < 2
            let side: Float = i % 2 == 0 ? 1 : -1
            // Heel and toes share the ground. Roll onto the toes before lifting.
            let lift = forepaw.fold(pad.z)
            let root = front ? pose.chest + V3(1, 11 * side, 0) : pose.hip + V3(-1, 11 * side, 0)
            let joint = mix(root, pad, 0.52) + V3(front ? -4 : 5, 2 * side, 0)
            let heel = pad + V3(front ? -3 : -6, 0, (front ? 3 : 1) + lift * 4)
            let toe = pad + forepaw.offset(lift, side)
            rig.jointedLeg(root, joint, heel, pad, toe, front, 11, 9.5, 7, 7.5, forepaw.radius)
        }
    }

    override func ear(_ rig: Rig, _ side: Float, _ size: Float, _ time: Float) {
        let pose = rig.pose
        let tuck = clamp01(pose.earBack + pose.tuck)
        let tilt = 0.8 * sin(time * 2.4 + side) - 3 * tuck
        let basePoint = rig.headPoint(-2, side * 12, 12)
        let rim = rig.headPoint(-3 - 4 * tuck, side * (15 - tilt * 0.3), 18 + tilt)
        rig.add(basePoint, 6 * size, rim, 7.6 * size, .ear, 2, rig.forward, 0, 1, side)
    }
}
