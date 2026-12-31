import Foundation

/// A spring-loaded courier. Keep all clocks and velocities on the individual Animator.
final class BipedRig: CharacterRig {
    var cadenceScale: Float { 1.2 }
    var movementRate: Float { 56 }

    func target(_ a: Animator) -> Pose {
        let time = a.time, t = a.t, breath = sin(time * 2.6)
        let look = clamp(wrapAngle(-.pi / 2 - a.heading), -0.52, 0.52)
        var p = Pose.still
        p.hip = V3(0, 0, 21); p.chest = V3(0, 0, 37); p.head = V3(0, 0, 61)
        p.hipR = 12; p.chestR = 12
        p.fl = V3(3, 20, 23); p.fr = V3(3, -20, 23)
        p.hl = V3(2, 8.5, 6); p.hr = V3(2, -8.5, 6)
        p.headPitch = 0.23; p.eyeOpen = 1
        p.earSwing = sin(time * 3.5) * 0.06

        switch a.act {
        case .idle:
            p.headYaw = look * 0.8 + 0.08 * sin(time * 1.2)
            p.headRoll = 0.065 * sin(time * 1.8)
            p.head.z += 1.1 * breath; p.chest.z += 0.6 * breath
            p.fl.x += 1.8 * breath; p.fr.x -= 1.8 * breath
        case .walk, .run, .drag:
            stride(&p, a)
        case .leftPaw, .rightPaw, .bothPaws:
            // Wind up, stamp, hold at 0.16 while pressed, then retract.
            let strike = smooth((t - 0.055) / 0.065) * (1 - smooth((t - 0.24) / 0.17))
            let wind = smooth(t / 0.05) * (1 - strike) * (1 - smooth(t / 0.16))
            p.head.z += 3 * wind
            let raise = V3(9, 0, 10) * wind
            p.fl += raise; p.fr += raise
            press(&p, a.act, strike)
        case .sit, .loading, .sleep, .wake:
            let seated = a.act == .wake ? 1 - smooth((t - 0.35) / 0.36) : 1
            let drowsy = a.act == .sleep ? smooth((t - 0.25) / 0.64) : a.act == .wake ? 1 - smooth(t / 0.5) : 0
            sit(&p, seated)
            p.headYaw = look; p.head.z += breath * 0.8
            p.headPitch -= drowsy * 0.48; p.head.x += 4 * drowsy
            p.headRoll = a.act == .loading ? 0.21 * sin(time * 2.8) : 0.17 * drowsy
            p.earBack = 0.85 * drowsy
        case .stretch:
            let reach = smooth(t / 0.35) * (1 - smooth((t - 0.82) / 0.42))
            p.chest.z += 3 * reach; p.head.z += 4 * reach; p.headPitch += 0.32 * reach
            p.fl += V3(-4, 13, 26) * reach; p.fr += V3(-4, -13, 26) * reach
            p.earSwing += 0.22 * reach
        case .purr:
            let sway = sin(t * 12)
            p.headRoll = 0.18 * sway; p.head.z += 2 * abs(sway)
            p.fl = V3(3, 29, 33 + 6 * sway); p.fr = V3(3, -29, 33 - 6 * sway)
            p.hl.z += max(0, -sway) * 4; p.hr.z += max(0, sway) * 4
        case .meow:
            let chime = smooth(t / 0.12) * (1 - smooth((t - 0.75) / 0.3))
            p.headYaw = look; p.head.z += 3 * chime
            p.mouth = chime * (0.8 + 0.2 * sin(t * 19))
            p.fl += V3(5, 11, 16 + 6 * sin(18 * t)) * chime
        case .fall:
            let stagger = sin(12 * t) * (1 - smooth((t - 1) / 1.6))
            sit(&p, smooth((t - 0.58) / 0.23) * (1 - smooth((t - 2) / 0.56)))
            p.headRoll = 0.33 * stagger; p.head.y += stagger * 6
            p.fl.z += max(0, stagger) * 12; p.fr.z += max(0, -stagger) * 12
            p.earSwing = -0.28 * stagger
        case .roll:
            // Fold the antenna and tuck the boots under the visor around the rig's 23-unit pivot.
            p.hip = V3(-10, 0, 15); p.chest = V3(-10, 0, 28); p.head = V3(10, 0, 34)
            p.fl = V3(3, 18, 15); p.fr = V3(3, -18, 15)
            p.hl = V3(6, 9, 8); p.hr = V3(6, -9, 8)
            p.headPitch = 0; p.earBack = 1; p.earSwing = 0.68; p.rollY = a.rollAngle
            p.tuck = 1
            // A short body rolls on the boots, satchel and visor in turn.
            let c = cos(a.rollAngle), s = sin(a.rollAngle)
            func bottom(_ v: V3, _ radius: Float) -> Float {
                23 + (v.z - 23) * c - v.x * s - radius
            }
            let satchel = mix(p.hip, p.chest, 0.5) - V3(13, 0, 0)
            p.lift = -min(bottom(p.hip, 14), bottom(p.chest, 14), bottom(satchel, 10),
                          bottom(p.head, 20), bottom(p.hl, 8))
        case .play:
            play(&p, a.toy, t)
        }
        if a.act == .idle || a.act == .sit || a.act == .walk || a.act == .loading || a.act == .play {
            if a.blinking { p.eyeOpen = 0 }
            if a.twitching { p.earSwing += 0.2 }
        }
        return p
    }

    private func stride(_ p: inout Pose, _ a: Animator) {
        let run = a.act == .run
        let angle = 2 * Float.pi * a.phase
        let reach: Float = run ? 15.5 : 11.5
        let clearance: Float = run ? 9.5 : 5.8, stance: Float = run ? 0.32 : 0.56
        let left = Pose.stride(a.phase, reach, clearance, stance)
        let right = Pose.stride(a.phase + 0.5, reach, clearance, stance)
        // Swing each boot around the shell while the other stays planted.
        p.hl += left + V3(0, left.z * 0.5, 0)
        p.hr += right - V3(0, right.z * 0.5, 0)

        // Shift weight onto the support boot. Walking peaks above it, running dips under load.
        let weight = sin(angle) * (run ? 1.6 : 2.7)
        let bob = run ? 1 + 3 * cos(angle * 2 + 1.1) : -1.5 * cos(angle * 2)
        let turn = clamp(a.turnRate * 0.075, -1, 1)
        let lean = (run ? Float(9) : 3) + a.push * 3
        p.hip += V3(0, weight, bob)
        p.chest += V3(lean * 0.45, weight + turn * 2, bob)
        p.head += V3(lean, weight + turn * 4, bob * 0.8)
        p.headRoll = -turn * 0.18 + weight * 0.026
        p.headYaw = turn * 0.33; p.headPitch -= lean * 0.012
        p.earSwing = lean * 0.022 - bob * 0.05

        let swing = cos(angle) * (run ? Float(15) : 10)
        p.fl += V3(-swing, weight, bob + 0.35 * abs(swing))
        p.fr += V3(swing, weight, bob + 0.35 * abs(swing))
        if a.act == .drag { press(&p, .bothPaws, 1) }
    }

    private func sit(_ p: inout Pose, _ amount: Float) {
        let shift = V3(-3, 0, -8) * amount
        p.hip += shift; p.chest += shift; p.head += shift
        p.hl += V3(10, 2, 0) * amount; p.hr += V3(10, -2, 0) * amount
        p.fl += V3(5, -2, -9) * amount; p.fr += V3(5, 2, -9) * amount
        p.tuck = amount
    }

    private func press(_ p: inout Pose, _ act: Act, _ amount: Float) {
        p.hip = mix(p.hip, V3(0, 0, 17), amount)
        p.chest = mix(p.chest, V3(11, 0, 26), amount)
        p.head = mix(p.head, V3(14, 0, 49), amount)
        p.headPitch = mix(p.headPitch, -0.07, amount)
        p.tuck = amount * 0.6
        p.earSwing -= amount * 0.24
        if act != .rightPaw { p.fl = mix(p.fl, V3(33, 7, 6), amount) }
        if act != .leftPaw { p.fr = mix(p.fr, V3(33, -7, 6), amount) }
    }

    private func play(_ p: inout Pose, _ toy: Plaything, _ t: Float) {
        // Follow the actual prop clock so the mitten nearest the toy meets it on each pass.
        let point = toy.spot(t).p
        p.headYaw = point.y * 0.025
        p.headPitch = (point.z - 30) * 0.009
        let lift = smooth((point.z - 9) / 30)
        p.hip.z -= 4 * (1 - lift); p.chest += V3(10, 0, -10) * (1 - lift)
        p.head += V3(12, point.y * 0.25, -10) * (1 - lift)
        if toy == .fish {
            // The fish rises to the character's original position. Scoot back to catch it.
            let hold = smooth((22 - point.x) / 20)
            sit(&p, hold)
            p.hip.x -= 10 * hold; p.chest.x -= 14 * hold; p.head.x -= 22 * hold
            p.hl.x -= 12 * hold; p.hr.x -= 12 * hold
            p.fl = V3(point.x - 6, 10, max(7, point.z - 4))
            p.fr = V3(p.fl.x, -10, p.fl.z)
        } else {
            let reach = V3(min(38, point.x - 6), max(7, abs(point.y) + 4), max(7, point.z - 6))
            p.fl = mix(p.fl, reach, smooth((point.y + 8) / 10))
            p.fr = mix(p.fr, reach * V3(1, -1, 1), smooth((8 - point.y) / 10))
        }
    }
}
