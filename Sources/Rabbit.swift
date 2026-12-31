import Foundation

/// Paired forepaws catch the landing before the hind feet swing underneath the hips.
final class RabbitRig: AnimalRig {
    override var movementRate: Float { 46 }
    override var earResponse: Float { 0.12 }
    override var window: WindowProfile? {
        WindowProfile(reach: 48, height: 27, spring: 43,
                      stride: 58, stance: 0.46, width: 6, spread: 8)
    }
    override var forepaw: PawShape { PawShape(radius: 4.7, length: 4, shorten: 2, travel: 12) }

    override func braceSide(_ p: inout Pose, _ phase: Float, _ contact: WindowPose, _ window: WindowProfile) {
        // Both long feet drive together. Keep the forepaws hooked while the
        // haunches spring up, then fold on landing, even in reverse.
        let push = max(0, contact.load), pull = max(0, -contact.load)
        let hit = contact.impact, stance = window.stance
        let hop = arc(phase, stance, 1) * contact.step
        let coil = arc(phase, 0, stance) * contact.step
        let lean = 7 * push - 8 * pull + 3 * hit
        p.hip = V3(-12 + 4 * hop, 0, 21 + 12 * hop - 5 * coil - 3 * pull)
        p.chest = V3(5 + lean, 0, 34 + 5 * hop - 3 * coil - 6 * push + 3 * pull - 3 * hit)
        p.head = V3(7 + 0.8 * lean, 0, 58 + 6 * hop - 3 * coil - 5 * push + 5 * pull - 4 * hit)
        p.headYaw = -0.34 * Float(contact.side)
        p.headPitch = 0.1 - 0.19 * push + 0.2 * pull + 0.09 * hop - 0.11 * hit
        p.earBack = 0.16 + 0.3 * push + 0.46 * hop - 0.11 * coil + 0.33 * hit
        p.eyeOpen = 1 - 0.16 * coil - 0.5 * abs(hit)
        p.tailUp = 0.2 + 0.5 * hop
        p.squash = -0.06 * abs(hit)
        let stride = window.footfall(phase, 13) * contact.step
        p.hl = V3(-11, 9, 5) + stride
        p.hr = V3(-11, -9, 5) + stride
    }

    override func shouldResetPhase(_ previous: Act, _ next: Act, _ restart: Bool) -> Bool {
        hopping(next) && (restart || !hopping(previous))
    }

    private func hopping(_ a: Act) -> Bool { a == .walk || a == .run || a == .drag }

    override func rest(_ time: Float) -> Pose {
        let breath = sin(time * 2.8)
        var p = Pose.still
        p.hip = V3(-12, 0, 21)
        p.chest = V3(10, 0, 28 + breath * 0.55)
        p.head = V3(19, 0, 49 + breath * 0.8)
        p.headPitch = 0.17
        p.hipR = 18.5
        p.chestR = 14
        p.eyeOpen = 1
        p.fl = V3(16, 6, 5)
        p.fr = V3(16, -6, 5)
        p.hl = V3(-10, 10, 5)
        p.hr = V3(-10, -10, 5)
        p.earBack = 0.07 + 0.055 * sin(time * 2.1)
        return p
    }

    override func sit(_ p: inout Pose, _ time: Float) {
        let b = sin(time * 2.8)
        p.chest = V3(2, 0, 38 + b * 0.6)
        p.head = V3(8, 0, 61 + b)
        p.fl = V3(15, 6, 21 + b); p.fr = V3(15, -6, 21 + b)
        p.earBack = 0.12 + 0.08 * sin(time * 2)
    }

    override func sleep(_ p: inout Pose, _ time: Float, _ elapsed: Float) { loaf(&p, time) }

    override func loaf(_ p: inout Pose, _ time: Float) {
        let b = sin(time * 1.7)
        p.hip = V3(-11, 0, 17 + 0.6 * b)
        p.chest = V3(8, 0, 16); p.head = V3(21, 1, 20 + 0.45 * b)
        p.fl.x = 12; p.fr.x = 12; p.headRoll = 0.12; p.earBack = 1
    }

    override func bow(_ p: inout Pose) {
        // Stretch out of the loaf with the long hind feet trailing together.
        p.hip = V3(-16, 0, 23); p.chest = V3(10, 0, 16); p.head = V3(24, 0, 32)
        p.fl = V3(35, 6, 5); p.fr = V3(35, -6, 5)
        p.hl = V3(-30, 9, 5); p.hr = V3(-30, -9, 5)
        p.earBack = 0.76; p.headPitch = 0.07
    }

    override func tap(_ p: inout Pose, _ act: Act, _ elapsed: Float) {
        if elapsed >= 0.3 { return }
        let both = act == .bothPaws, windup = elapsed < 0.07
        let side: Float = both ? 0 : act == .leftPaw ? 1 : -1
        p.hip.z -= windup ? 2 : 4
        p.chest = windup ? V3(5, -side, 35) : V3(15, 2 * side, 21)
        p.head = windup ? V3(12, 0, 55) : V3(24, 3 * side, 40)
        p.headRoll = -0.11 * side
        // Bring both ears back before a two-paw leap, especially with long ears.
        p.earBack = !windup ? 0.67 : both ? 0.6 : 0.2
        p.squash = windup ? 0.055 : -0.07
        if both && windup { p.lift = 5 }
        if side >= 0 { p.fl = windup ? V3(20, 7, 26) : V3(32, 5, 5) }
        if side <= 0 { p.fr = windup ? V3(20, -7, 26) : V3(32, -5, 5) }
    }

    override func purr(_ p: inout Pose, _ time: Float, _ phase: Float) {
        // A little sideways kick at the top of each happy hop.
        let u = frac(phase * 2), jump = arc(u, 0.15, 0.85), twist = sin(phase * 2 * .pi) * jump
        p.lift = jump * 11; p.squash = 0.06 * jump - 0.07 * arc(u, 0, 0.18)
        p.hip.y = 5 * twist; p.headRoll = -0.2 * twist; p.earBack = 0.55 * jump
        p.fl.z += 10 * jump; p.fr.z += 10 * jump
        p.hl.x -= 10 * jump; p.hr.x -= 10 * jump
        p.hl.y += 6 * twist; p.hr.y += 6 * twist
    }

    override func tumble(_ p: inout Pose, _ time: Float, _ side: Float) {
        let kick = sin(time * 13)
        p.rollX = side * .pi * 0.58; p.earBack = 1
        p.head = V3(20, 0, 35); p.headPitch = -0.4
        p.fl = V3(14, 5, 15); p.fr = V3(14, -5, 15)
        p.hl = V3(-14 + 6 * kick, 9, 3); p.hr = V3(-14 - 6 * kick, -9, 3)
    }

    override func finishPose(_ p: inout Pose, _ act: Act, _ time: Float) {
        if act == .roll {
            p.head = V3(11, 0, 27); p.headPitch = -0.28
            p.hl = V3(1, 9, 11); p.hr = V3(1, -9, 11)
        }
        if act == .meow {
            let call = p.mouth
            p.chest.z += 8 * call; p.head.z += 7 * call
            p.fl.z += 14 * call; p.fr.z += 14 * call
        }
        if act == .play {
            // Keep toy contact points intact while the hindquarters crouch.
            p.hip.z -= max(0, p.hip.z - 22) * 0.55
            p.earBack += 0.5 * clamp01((35 - p.chest.z) / 15)
        }
        p.earSwing = p.earBack
    }

    // Half of a parabola on each side of the apex. Feet have different contact intervals.
    private func arc(_ u: Float, _ from: Float, _ to: Float) -> Float {
        let v = clamp01((u - from) / (to - from))
        return 4 * v * (1 - v)
    }

    override func move(_ p: inout Pose, _ phase: Float, _ act: Act) {
        let u = frac(phase)
        let fast = act == .run, drag = act == .drag
        let height: Float = fast ? 23 : drag ? 9 : 14
        let span: Float = fast ? 1 : 0.65
        let air = arc(u, 0.2, 0.76)
        let takeoff = arc(u, 0.07, 0.48), land = arc(u, 0.50, 0.91)
        let curl = arc(u, 0.72, 1)
        let crouch = arc(u, 0, 0.19) + arc(u, 0.76, 1)
        // The chest leads on takeoff. The hips overtake it on landing.
        p.hip = V3(-12 - 8 * span * takeoff + 6 * curl, 0, 21 + height * air + 10 * land - 4 * crouch)
        p.chest = V3(10 + 5 * span * air, 0, 28 + height * air + 8 * takeoff - 5 * crouch)
        p.head = V3(19 + 7 * span * air, 0, 49 + height * air + 6 * takeoff - 5 * land - 4 * crouch)
        p.headPitch = 0.17 + 0.15 * takeoff - 0.23 * land
        p.earBack = 0.08 + 0.68 * air + 0.16 * takeoff - 0.14 * curl
        // Front paws tuck, then reach forward. The hind pair extend behind and gather late.
        let fx = 16 - 7 * takeoff + 10 * span * air + 15 * span * land
        let fz = 5 + (height + 2) * arc(u, 0.08, 0.76) + 4 * takeoff
        let hx = -10 - 36 * span * arc(u, 0.06, 0.73) + 11 * curl
        let hz = 5 + (height - 4) * arc(u, 0.21, 0.88) + 7 * land
        p.fl = V3(fx, 6, fz); p.fr = V3(fx, -6, fz)
        p.hl = V3(hx, 10, hz); p.hr = V3(hx, -10, hz)
        if drag {
            p.fl = V3(32, 5, 7); p.fr = V3(32, -5, 7)
            p.chest.z -= 5; p.head.z -= 6
        }
    }

    override func tail(_ rig: Rig, _ style: Style, _ time: Float) -> [V2] { rig.shortTail(style, 6, V3(-1, 0, 1), .white) }

    override func shadowScale(_ pose: Pose) -> Float {
        let clearance = min(min(pose.fl.z, pose.fr.z), min(pose.hl.z, pose.hr.z)) - 5
        return 1 - 0.48 * clamp01(clearance / 18)
    }

    override func legs(_ rig: Rig) {
        let pose = rig.pose
        for side in [Float(1), -1] {
            let shoulder = pose.chest + V3(0, side * 6, -3)
            let pad = side > 0 ? pose.fl : pose.fr
            let fold = forepaw.fold(pad.z)
            let elbow = mix(shoulder, pad, 0.48) + V3(-4 - fold, 0, 0)
            let wrist = mix(shoulder, pad, 0.76) + V3(3 * fold, 0, 1)
            let tip = pad + forepaw.offset(fold, side)
            rig.jointedLeg(shoulder, elbow, wrist, pad, tip, true, 7, 5.2, 4.2, 5, forepaw.radius)
        }
        for side in [Float(1), -1] {
            // A folded hind limb has a forward knee, a backward hock and a long foot.
            let hip = pose.hip + V3(0, side * 9, 1)
            var paw = side > 0 ? pose.hl : pose.hr
            let extensionFactor = clamp01((hip.x - paw.x + 3) / 22)
            let knee = mix(hip, paw, 0.38) + V3(10 - 6 * extensionFactor, side, -2)
            var hock = paw + V3(-12 + 17 * extensionFactor, 0, 2 + 9 * extensionFactor)
            var toes = paw + V3(6 - 12 * extensionFactor, 0, 0)
            let extra = 5 * (rig.pawScale - 1)
            let shift = rig.pawShift(paw, toes, false, 5.4, 5, extra)
            paw += shift; toes += shift; hock += shift
            let width = rig.limbs.thickness
            let heel = 5.6 + extra, sole = 5.4 + extra
            rig.add(hip, 12.8 * mix(1, width, 0.6), knee, 10 * width, .hindleg, 6, V3(0, 0, 1), 0, 0.5)
            rig.add(knee, 8 * width, hock, heel, .hindlow, 5, V3(0, 0, 1), 0.5)
            rig.add(hock, heel, paw, sole, .paw, 3)
            rig.add(paw, sole, toes, 5 + extra, .paw, 2.6)
            rig.guide([rig.flat(hip), rig.flat(knee), rig.flat(hock), rig.flat(paw), rig.flat(toes)])
        }
    }

    override func ear(_ rig: Rig, _ side: Float, _ size: Float, _ time: Float) {
        let pose = rig.pose
        let fold = clamp01(pose.earBack + pose.tuck * 0.8)
        let sway = 0.055 * sin(time * 3.7 + side) * (1 - fold)
        let angle = 0.13 + fold * 1.16 + sway
        let root = rig.headPoint(-2, side * 7, 10)
        var mid = rig.headPoint(-2 - 23 * size * sin(angle), side * 10, 10 + 23 * size * cos(angle))
        // The tip catches up after a landing. Shorten the folded ear during a roll.
        let bend = 0.13 + clamp01(pose.earSwing + pose.tuck) * 1.39 + 2 * sway
        let length = size * rig.headScale * (1 - 0.66 * pose.tuck)
        func segment(_ tilt: Float) -> V3 {
            let dir = rig.up * cos(tilt) - rig.forward * sin(tilt)
            return (dir + rig.left * (0.19 * side)) * (11 * length)
        }
        var upper = mid + segment(angle)
        var tip = upper + segment(bend)
        // Studio crops the top 25 canvas units. With both size sliders at
        // maximum, keep the same ear curve and leave room for its outline.
        let highest = max(rig.flat(mid).y, max(rig.flat(upper).y, rig.flat(tip).y))
        let limit = canvasH - 25 - 12
        if highest > limit {
            let start = rig.flat(root).y
            let fit = clamp01((limit - start) / max(1, highest - start))
            mid = mix(root, mid, fit); upper = mix(root, upper, fit); tip = mix(root, tip, fit)
        }
        rig.add(root, 5.5, mid, 7.3, .ear, 5, rig.forward, 0, 0.5, side)
        rig.add(mid, 7.3, upper, 6.3, .ear, 3, rig.forward, 0.5, 0.75, side)
        rig.add(upper, 6.3, tip, 4, .ear, 2, rig.forward, 0.75, 1, side)
    }
}
