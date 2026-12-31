import Foundation

final class DogRig: AnimalRig {
    override var movementRate: Float { 43 }
    override var window: WindowProfile? {
        WindowProfile(reach: 54, height: 30, spring: 39,
                      stride: 42, stance: 0.58, width: 9, spread: 9)
    }
    override var forepaw: PawShape { PawShape(radius: 5, length: 4.8, shorten: 3, travel: 12) }

    override func braceSide(_ p: inout Pose, _ phase: Float, _ contact: WindowPose, _ window: WindowProfile) {
        // Drive with the chest on short strides. Backpedalling drops the rump,
        // chin up, with the floppy ears trailing the rebound of the head.
        let push = max(0, contact.load), pull = max(0, -contact.load)
        let hit = contact.impact, effort = abs(contact.load), beat = phase * 2 * .pi
        let wag = sin(beat) * contact.step, bounce = sin(2 * beat - 0.7) * contact.step
        let lean = 11 * push - 10 * pull + 4 * hit
        p.hip = V3(-15, 3 * wag, 27 + 3 * bounce - 8 * pull)
        p.chest = V3(7 + lean, -2 * wag, 42 - 13 * push + 4 * pull + 2 * bounce - 5 * hit)
        p.head = V3(9 + 0.75 * lean, -2 * wag, 67 - 9 * push + 6 * pull + 3 * bounce - 6 * hit)
        p.headYaw = -0.36 * Float(contact.side)
        p.headPitch = 0.13 - 0.2 * push + 0.29 * pull - 0.16 * hit
        p.headRoll = 0.13 * wag
        p.earBack = 0.25 + 0.46 * push + 0.2 * pull - 0.24 * bounce + 0.36 * hit
        p.eyeOpen = 1 - 0.18 * effort - 0.48 * max(0, hit)
        p.mouth = 0.12 + 0.55 * effort + 0.09 * bounce
        p.tailUp = 0.86 + 0.36 * push - 0.43 * pull + 0.14 * bounce
        p.tailSide = -0.48 * wag
        p.tailCurl = 0.2 + 0.12 * effort
        p.squash = -0.058 * hit
        p.hl = V3(-17, 10, 5) + window.footfall(phase, 12) * contact.step
        p.hr = V3(-17, -10, 5) + window.footfall(phase + 0.5, 12) * contact.step
    }

    override func rest(_ time: Float) -> Pose {
        var p = Pose.still
        p.hip = V3(-19, 0, 32)
        p.chest = V3(13, 0, 35)
        p.head = V3(25, 0, 55)
        p.fl = V3(16, 8, 5)
        p.fr = V3(16, -8, 5)
        p.hl = V3(-22, 9, 5)
        p.hr = V3(-22, -9, 5)
        p.hipR = 13
        p.chestR = 15
        p.eyeOpen = 1
        p.headPitch = 0.17
        p.headRoll = 0.08 * sin(time * 2)
        p.tailBase = V3(-10, 0, 6)
        p.tailUp = 0.52
        return p
    }

    override func move(_ p: inout Pose, _ phase: Float, _ act: Act) {
        let w = phase * 2 * .pi
        if act == .run {
            // Gallop: the leading paw lands just after its partner. Gather
            // under the belly, then extend the back in the suspension phase.
            p.fl += Pose.stride(phase, 19, 14, 0.31)
            p.fr += Pose.stride(phase - 0.09, 19, 14, 0.31)
            p.hl += Pose.stride(phase - 0.41, 19, 12, 0.31)
            p.hr += Pose.stride(phase - 0.50, 19, 12, 0.31)
            let extend = cos(w + 0.7), spring = sin(w)
            p.hip = V3(-18 - 4 * extend, 0, 30 + 4 * spring)
            p.chest = V3(13 + 4 * extend, 0, 32 - 4 * spring)
            p.head = V3(29 + 4 * extend, 0, 49 - 3 * sin(w - 0.5))
            p.headPitch = 0.1 - 0.12 * spring
            p.earBack = 0.6 + 0.25 * extend
            p.tailUp = 0.25 + 0.15 * spring
            p.squash = -0.045 * extend
        } else {
            // A light diagonal trot.
            p.fl += Pose.stride(phase, 12, 10, 0.54)
            p.fr += Pose.stride(phase + 0.5, 12, 10, 0.54)
            p.hl += Pose.stride(phase + 0.52, 12, 8, 0.54)
            p.hr += Pose.stride(phase + 0.02, 12, 8, 0.54)
            p.hip.z -= 1.8 * sin(2 * w)
            p.chest.z -= 2.2 * sin(2 * w)
            p.head.z -= 1.5 * sin(2 * w - 0.65)
            p.headRoll = 0.06 * sin(w)
            p.earBack = 0.2 - 0.16 * sin(2 * w - 0.8)
            if act == .drag {
                bow(&p)
                p.fl = V3(32, 6, 6); p.fr = V3(32, -6, 6)
            }
        }
    }

    override func sit(_ p: inout Pose, _ time: Float) {
        let breath = sin(time * 2.6)
        p.hip = V3(-12, 0, 15); p.chest = V3(6, 0, 37 + 0.6 * breath)
        p.head = V3(12, 0, 60 + breath)
        p.headRoll = 0.14 * sin(time * 1.7)
        p.fl = V3(14, 8, 5); p.fr = V3(14, -8, 5)
        p.hl = V3(-3, 13, 5); p.hr = V3(-3, -13, 5)
        p.tailBase = V3(-10, 0, -6); p.tailUp = -0.09
        p.tailSide = 0.76; p.tailSideCurl = 0.12
    }

    override func loaf(_ p: inout Pose, _ time: Float) {
        p.hip = V3(-16, 0, 13); p.chest = V3(9, 0, 14 + 0.6 * sin(time * 1.8))
        p.head = V3(26, 2, 23); p.headPitch = -0.13; p.headRoll = 0.16
        p.fl = V3(31, 9, 5); p.fr = V3(29, -9, 5)
        p.hl = V3(-10, 11, 5); p.hr = V3(-10, -11, 5)
        p.tailBase = V3(-10, 0, -5); p.tailUp = -0.1; p.tailSide = 0.9; p.tailSideCurl = 0.32
    }

    override func bow(_ p: inout Pose) {
        p.hip.z = 36; p.chest = V3(13, 0, 17); p.head = V3(27, 0, 36)
        p.fl = V3(37, 9, 5); p.fr = V3(37, -9, 5)
        p.tailUp = 0.92
    }

    override func finishPose(_ p: inout Pose, _ act: Act, _ time: Float) {
        p.earSwing = p.earBack + p.squash * 2
        if act == .sleep || act == .roll || act == .fall || p.rollX > 0 { return }
        // The base leads the wag. The tip curves back as the base reverses.
        let wag: Float
        switch act {
        case .play, .stretch, .purr: wag = 0.65
        case .idle, .walk: wag = 0.48
        case .sit, .loading: wag = 0.27
        default: wag = 0.22
        }
        let angle = time * 10 + 0.45 * sin(time * 2)
        p.tailSide += wag * sin(angle)
        p.tailSideCurl -= wag * 0.18 * cos(angle)
    }

    override func muzzle(_ rig: Rig) { rig.muzzle(10, 19, -7, 7, 5) }

    override func legs(_ rig: Rig) {
        let pose = rig.pose
        for (i, pad) in [pose.fl, pose.fr, pose.hl, pose.hr].enumerated() {
            let front = i < 2
            let side: Float = i % 2 == 0 ? 1 : -1
            let fold = forepaw.fold(pad.z)
            if front {
                let shoulder = pose.chest + V3(1, side * 8, -2)
                let elbow = mix(shoulder, pad, 0.42) + V3(-5 - 2 * fold, side, 0)
                let wrist = mix(shoulder, pad, 0.78) + V3(1 + 4 * fold, 0, 0)
                let toe = pad + forepaw.offset(fold, side)
                rig.jointedLeg(shoulder, elbow, wrist, pad, toe, true, 8, 6.2, 4.5, 5.5, forepaw.radius)
            } else {
                // The stifle points forward and the hock trails the pad.
                let hip = pose.hip + V3(0, side * 8, 0)
                let knee = mix(hip, pad, 0.4) + V3(7 + 2 * fold, side, -1)
                let hock = mix(hip, pad, 0.73) + V3(-5, 0, 1 + 2 * fold)
                let toe = pad + V3(5 - 2 * fold, 0, -3 * fold)
                rig.jointedLeg(hip, knee, hock, pad, toe, false, 10, 7.5, 4.9, 5.6, 5)
            }
        }
    }

    override func ear(_ rig: Rig, _ side: Float, _ size: Float, _ time: Float) {
        let pose = rig.pose
        let back = clamp01(pose.earBack + pose.tuck)
        let swing = clamp(pose.earSwing - pose.headRoll * side, -0.3, 1)
        let angle = swing * 1.22
        let root = rig.headPoint(-2, side * 12, 12)
        let fold = rig.headPoint(-3 - 4 * back, side * 19, 10 + 3 * back)
        let dir = rig.left * (3 * side) - rig.forward * (8 * back) - rig.up * (10 - 4 * back)
        let mid = fold + dir * (size * rig.headScale)
        let tip = mid - (rig.forward * sin(angle) + rig.up * cos(angle)) * (11 * size * rig.headScale)
        rig.add(root, 6, fold, 7 * size, .ear, 3, rig.forward, 0, 0.3, side)
        rig.add(fold, 7 * size, mid, 8 * size, .ear, 2, rig.forward, 0.3, 0.65, side)
        rig.add(mid, 8 * size, tip, 5.6 * size, .ear, 2, rig.forward, 0.65, 1, side)
    }

    override func tail(_ rig: Rig, _ style: Style, _ time: Float) -> [V2] {
        let count = 12
        let pose = rig.pose
        var root = pose.hip + pose.tailBase
        var guide = [rig.flat(pose.hip), rig.flat(root)]
        guide.reserveCapacity(count + 2)
        let length = 41 * style.tail * (1 - 0.65 * pose.tuck) / Float(count)
        let thickness = 6.5 + (style.fluff - 1) * 2.5
        var radius = thickness
        for i in 0..<count {
            let u = Float(i) / Float(count), v = Float(i + 1) / Float(count)
            var up = pose.tailUp + (0.42 + 3 * pose.tailCurl) * u - 0.36 * sin(u * .pi)
            up = rig.tailUnderCape(up, Float(i) * length)
            let side = pose.tailSide + pose.tailSideCurl * u * 5
            var next = root + V3(-cos(up) * cos(side), cos(up) * sin(side), sin(up)) * length
            if !rig.rolling { next.z = max(next.z, 5) }
            let r = thickness - 3.8 * v * v
            rig.add(root, radius, next, r, .tail, i == 0 ? 5 : 1, V3(0, 0, 1), u, v)
            root = next; radius = r
            guide.append(rig.flat(root))
        }
        return guide
    }
}
