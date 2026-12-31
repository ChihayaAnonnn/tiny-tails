import Foundation

final class FoxRig: AnimalRig {
    override var movementRate: Float { 48 }
    override var earResponse: Float { 0.32 }
    override func createTailMotion() -> TailMotion? { TailMotion(22, 14) }
    override func shouldMirrorTail(_ act: Act) -> Bool { super.shouldMirrorTail(act) || act == .wake || act == .fall }
    override var window: WindowProfile? {
        WindowProfile(reach: 56, height: 28, spring: 46,
                      stride: 47, stance: 0.56, width: 6, spread: 8)
    }
    override var forepaw: PawShape { PawShape(radius: 4.3, length: 4.5, shorten: 3, travel: 10) }

    override func braceSide(_ p: inout Pose, _ phase: Float, _ contact: WindowPose, _ window: WindowProfile) {
        // A low, long push. The brush sweeps against the hips, then flicks
        // upwards as the shoulders brake and the hind legs take the load.
        let push = max(0, contact.load), pull = max(0, -contact.load)
        let hit = contact.impact, beat = phase * 2 * .pi
        let sway = sin(beat) * contact.step, dip = cos(2 * beat) * contact.step
        let lean = 8 * push - 10 * pull + 3 * hit
        p.hip = V3(-18 + 3 * push, 2.5 * sway, 27 - 7 * pull + dip)
        p.chest = V3(8 + lean, -2 * sway, 37 - 10 * push + 5 * pull - 4 * hit - dip)
        p.head = V3(9 + 0.7 * lean, -sway, 62 - 7 * push + 4 * pull - 4 * hit - dip)
        p.headYaw = -0.39 * Float(contact.side) + 0.05 * sway
        p.headPitch = 0.12 - 0.12 * push + 0.24 * pull - 0.12 * hit
        p.headRoll = -0.05 * sway
        p.earBack = 0.2 + 0.55 * push + 0.3 * pull + 0.23 * hit
        p.eyeOpen = 1 - 0.26 * abs(contact.load) - 0.4 * max(0, hit)
        p.tailUp = 0.32 - 0.28 * push + 0.51 * pull + 0.6 * hit
        p.tailCurl = 0.17 + 0.17 * push - 0.14 * pull
        p.tailSide = -0.62 * sway + 0.28 * Float(contact.side) * contact.load
        p.tailSideCurl = 0.07 * cos(beat) * contact.step
        p.squash = -0.04 * hit
        p.hl = V3(-20, 6, 5) + window.footfall(phase, 7) * contact.step
        p.hr = V3(-20, -6, 5) + window.footfall(phase + 0.5, 7) * contact.step
    }

    override func rest(_ time: Float) -> Pose {
        var p = Pose.still
        p.hip = V3(-21, 0, 33)
        p.chest = V3(14, 0, 35)
        p.head = V3(28, 0, 56)
        p.fl = V3(16, 5.5, 5)
        p.fr = V3(16, -5.5, 5)
        p.hl = V3(-23, 6, 5)
        p.hr = V3(-23, -6, 5)
        p.hipR = 12
        p.chestR = 13
        p.headPitch = 0.14
        p.eyeOpen = 1
        p.tailBase = V3(-10, 0, 3)
        p.tailUp = 0.1
        p.tailCurl = 0.28
        p.tailWave = 0.18
        return p
    }

    override func walk(_ p: inout Pose, _ phase: Float) {
        // Narrow tracks, with the hind paw arriving just after its diagonal partner.
        p.fl += Pose.stride(phase, 13, 8, 0.5)
        p.fr += Pose.stride(phase + 0.5, 13, 8, 0.5)
        p.hr += Pose.stride(phase - 0.035, 13, 7, 0.5)
        p.hl += Pose.stride(phase + 0.465, 13, 7, 0.5)
        let w = phase * 2 * .pi, bounce = cos(2 * w)
        p.hip.z += 1.6 * cos(2 * w - 0.4)
        p.chest.z += 2 * bounce
        p.head.z += cos(2 * w - 0.6) - 3
        p.head.x += 2
        p.hip.y = sin(w); p.chest.y = -0.8 * sin(w)
        p.headRoll = 0.04 * sin(w)
        p.earBack = 0.18 - 0.1 * bounce
        p.tailUp = -0.04 - 0.1 * bounce
        p.tailSide = 0.14 * sin(w - 0.5)
        p.tailCurl = 0.19; p.tailWave = 0.1
    }

    override func run(_ p: inout Pose, _ phase: Float) {
        // Stagger the landing of each pair. Flex the spine as the hind feet
        // pass under the body, then reach forward during the longer flight.
        p.fl += Pose.stride(phase, 19, 11, 0.30)
        p.fr += Pose.stride(phase - 0.085, 19, 11, 0.30)
        p.hl += Pose.stride(phase - 0.45, 19, 10, 0.30)
        p.hr += Pose.stride(phase - 0.535, 19, 10, 0.30)
        let w = (phase - 0.89) * 2 * .pi, stretch = cos(w), load = sin(w)
        p.hip = V3(-20 - 5 * stretch, 0, 30 + 3.5 * load)
        p.chest = V3(14 + 4 * stretch, 0, 30 - 3.5 * load)
        p.head = V3(33 + 4 * stretch, 0, 44 - 2.5 * sin(w - 0.4))
        p.headPitch = 0.04 - 0.08 * load
        p.earBack = 0.72 + 0.15 * stretch
        p.squash = -0.028 * stretch
        p.tailUp = 0.12 - 0.19 * load
        p.tailCurl = 0.12 + 0.045 * stretch
        p.tailWave = 0.06
    }

    override func sit(_ p: inout Pose, _ time: Float) {
        let breath = sin(time * 2.1)
        p.hip = V3(-12, 0, 15); p.chest = V3(5, 0, 37 + 0.5 * breath)
        p.head = V3(12, 0, 61 + 0.8 * breath); p.hipR = 15
        p.fl = V3(12, 5, 5); p.fr = V3(12, -5, 5)
        p.hl = V3(-2, 11, 5); p.hr = V3(-2, -11, 5)
        p.tailBase = V3(-12, 0, -5); p.tailUp = -0.15; p.tailCurl = 0.065
        p.tailSide = 1.14; p.tailSideCurl = 0.47 + 0.025 * sin(time * 1.7); p.tailWave = 0
    }

    override func loaf(_ p: inout Pose, _ time: Float) {
        let breath = 0.5 * sin(time * 1.6)
        p.hip = V3(-14, 0, 14); p.chest = V3(7, 0, 13 + breath)
        p.head = V3(20, 0, 21 + breath); p.headPitch = -0.08; p.headRoll = 0.15
        p.fl = V3(23, 7, 5); p.fr = V3(23, -7, 5)
        p.hl = V3(-4, 10, 5); p.hr = V3(-4, -10, 5)
        p.earBack = 0.68
        p.tailBase = V3(-10, 0, -5); p.tailUp = -0.18; p.tailCurl = 0.12
        p.tailSide = 1.34; p.tailSideCurl = 0.49; p.tailWave = 0
    }

    override func bow(_ p: inout Pose) {
        p.hip.z = 37; p.chest = V3(13, 0, 18); p.head = V3(30, 0, 34)
        p.fl = V3(38, 6, 5); p.fr = V3(38, -6, 5)
        p.tailUp = 0.7; p.tailCurl = 0.23
    }

    override func finishPose(_ p: inout Pose, _ act: Act, _ time: Float) {
        p.earSwing = p.earBack + 0.04 * sin(time * 3)
        if act == .leftPaw || act == .rightPaw || act == .bothPaws {
            p.tailUp = min(p.tailUp, 0.8)
        }
    }

    override func torso(_ rig: Rig, _ hipRadius: Float, _ chestRadius: Float, _ dorsal: V3) -> V3 {
        let p = rig.pose
        // The back arches as the shoulders and hips draw together in flight.
        let flex = smooth((43 - (p.chest.x - p.hip.x)) / 18) * smooth((min(p.hip.z, p.chest.z) - 16) / 10)
        return rig.archedTorso(hipRadius, chestRadius, dorsal, 1 + 3 * flex, 0.44)
    }

    override func muzzle(_ rig: Rig) { rig.muzzle(10, 23, -7, 3.2, 5) }

    override func ear(_ rig: Rig, _ side: Float, _ size: Float, _ time: Float) {
        let p = rig.pose
        let back = clamp01(p.earBack + p.tuck)
        let swing = clamp(p.earSwing + p.tuck - side * p.headRoll, -0.2, 1)
        let h = size * (1 - 0.45 * p.tuck)
        let baseEar = rig.headPoint(-2, side * 9, 8)
        let lower = rig.headPoint(-2 - 4 * back * h, side * (11 + 2 * back), 10 + 9 * h)
        let upperDir = rig.up * (9 - 4 * back) + rig.left * (3 * side) - rig.forward * (1 + 7 * back)
        let tipDir = rig.up * (9 - 6 * swing) + rig.left * (2 * side) - rig.forward * (1 + 9 * swing)
        let upper = lower + upperDir * (h * rig.headScale)
        let tip = upper + tipDir * (h * rig.headScale)
        rig.add(baseEar, 10, lower, 8, .ear, 5, rig.forward, 0, 0.35, side)
        rig.add(lower, 8, upper, 5, .ear, 4, rig.forward, 0.35, 0.7, side)
        rig.add(upper, 5, tip, 1.4 + 2 * p.tuck, .ear, 3, rig.forward, 0.7, 1, side)
    }

    override func legs(_ rig: Rig) {
        let p = rig.pose
        for (i, pad) in [p.fl, p.fr, p.hl, p.hr].enumerated() {
            let side: Float = i % 2 == 0 ? 1 : -1
            let fold = forepaw.fold(pad.z)
            let toe = pad + forepaw.offset(fold, side)
            if i < 2 {
                let shoulder = p.chest + V3(1, side * 6, -2)
                let elbow = mix(shoulder, pad, 0.43) + V3(-4 - 3 * fold, side, 0)
                let wrist = mix(shoulder, pad, 0.78) + V3(1 + 4 * fold, 0, 1)
                rig.jointedLeg(shoulder, elbow, wrist, pad, toe, true, 6.8, 5, 3.6, 4.9, forepaw.radius)
            } else {
                let hip = p.hip + V3(0, side * 6, 0)
                let knee = mix(hip, pad, 0.4) + V3(7 + 2 * fold, side, -1)
                let hock = mix(hip, pad, 0.72) + V3(-6, 0, 1 + 2 * fold)
                rig.jointedLeg(hip, knee, hock, pad, toe, false, 8.8, 6.4, 4, 5, 4.3)
            }
        }
    }

    override func tail(_ rig: Rig, _ style: Style, _ time: Float) -> [V2] {
        let count = 20
        let p = rig.pose
        let length = 56 * clamp(style.tail, 0.4, 1.3) * (1 - 0.62 * p.tuck)
        let segment = length / Float(count)
        let fullness = (2.9 + 3.6 * (clamp(style.fluff, 0.8, 3) - 1)) * min(1, length / 40)
        func brushRadius(_ u: Float) -> Float { 5.4 - 3.1 * u * u + fullness * sin(.pi * u * (0.75 + 0.25 * u)) }
        let stretch = 1 + p.squash
        var root = p.hip + p.tailBase
        var radius = brushRadius(0)
        if !rig.rolling { root.z = max(root.z, (radius - p.lift) / stretch) }
        let sag = 0.74 * smooth((root.z - 12) / 20) * min(1, length / 50)
        var guide = [rig.flat(p.hip), rig.flat(root)]
        guide.reserveCapacity(count + 2)
        for i in 0..<count {
            let u = Float(i) / Float(count), v = Float(i + 1) / Float(count), t = (u + v) * 0.5
            let (sway, rise) = rig.tailMotion?.bend(t, length) ?? (0, 0)
            let up = p.tailUp - sag * sin(.pi * t) + (2.8 + 3 * p.tuck) * p.tailCurl * smooth(t) + rise
            let side = p.tailSide + 5 * p.tailSideCurl * smooth(t) + sway + p.tailWave * t * sin(time * 2.3 - 3 * t)
            let r = brushRadius(v)
            // Slide along the ground without shortening the chain. The thick
            // middle of the brush needs more clearance than the tapered tip.
            var dz = segment * sin(up)
            if !rig.rolling { dz = max(dz, (r - p.lift) / stretch - root.z) }
            let run = copysign(sqrt(max(0, segment * segment - dz * dz)), cos(up))
            let next = root + V3(-run * cos(side), run * sin(side), dz)
            rig.add(root, radius, next, r, .tail, i == 0 ? 5 : 1, V3(-1, 0, 0), u, v)
            guide.append(rig.flat(next))
            root = next; radius = r
        }
        return guide
    }
}
