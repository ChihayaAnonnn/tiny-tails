import Foundation
import simd

/// Base posture and contact targets. The spine and elastic chains bend
/// between these targets while the feet and reaching flippers stay pinned.
extension EousRig {
    static let strikeReach: Float = 33, strikeHeight: Float = 5, strikeSquash: Float = -0.06
    var movementRate: Float { 62 }
    var cadenceScale: Float { 1.42 }

    func target(_ a: Animator) -> Pose {
        let t = a.t, time = a.time, breath = sin(time * 2.65)
        // Ease the idle turn back to centre in both the front and rear views.
        let look = -0.22 * cos(a.heading)
        var p = Pose.still
        p.hip = V3(0, 0, 16)
        p.hl = V3(0, 12, 4); p.hr = V3(0, -12, 4)
        p.fl = V3(1, 36, 2); p.fr = V3(1, -36, 2)
        p.eyeOpen = 1; p.headPitch = 0.13
        p.earBack = 0.04; p.earSwing = 0.05 * sin(time * 3)
        var strike: Float = 0
        switch a.act {
        case .idle:
            p.headYaw = look + 0.04 * sin(time * 1.4)
            p.headRoll = 0.035 * sin(time * 1.8)
            p.headPitch += 0.035 * breath
            p.squash = 0.012 * breath
            p.fl.x += 2 * breath; p.fr.x -= 2 * breath
        case .walk, .run, .drag:
            waddle(&p, a)
            if a.act == .drag { strike = 1 }
        case .leftPaw, .rightPaw, .bothPaws:
            // At 0.16 the follower can pause the stroke for a held button.
            strike = smooth((t - 0.045) / 0.065) * (1 - smooth((t - 0.24) / 0.16))
            let wind = smooth(t / 0.04) * (1 - smooth((t - 0.05) / 0.07))
            p.headPitch += 0.12 * wind; p.earBack += 0.36 * wind
            let raise = V3(15, 0, 21) * wind
            if a.act != .rightPaw { p.fl += raise }
            if a.act != .leftPaw { p.fr += raise }
        case .sit, .loading, .sleep, .wake:
            let down = a.act == .wake ? 1 - smooth((t - 0.36) / 0.32) : 1
            let nap = a.act == .sleep ? smooth((t - 0.25) / 0.6) : a.act == .wake ? 1 - smooth(t / 0.5) : 0
            sit(&p, down)
            p.headYaw = look
            p.headPitch += breath * 0.026 - nap * 0.43
            p.headRoll = a.act == .loading ? 0.12 * sin(time * 3.2) : 0.1 * nap
            p.earBack += 0.91 * nap
            p.squash += 0.013 * breath
        case .meow:
            // Wind the ears flat, let the roots spring up, then jump with
            // flippers spread. The slower earSwing spring trails the tips.
            let wind = 1 - smooth((t - 0.12) / 0.1)
            let flight = clamp01((t - 0.21) / 0.46)
            let jump = 4 * flight * (1 - flight)
            let land = max(0, 1 - abs(t - 0.7) / 0.1)
            p.earBack += 0.92 * wind + 0.44 * land
            p.earSwing += 0.32 * wind - 0.14 * jump
            p.headPitch += 0.19 * jump - 0.14 * wind
            p.squash = 0.055 * jump - 0.11 * wind - 0.08 * land
            p.lift = 12 * jump; p.mouth = jump
            p.fl += V3(3, 8, 31) * jump; p.fr += V3(3, -8, 31) * jump
        case .stretch:
            let reach = smooth(t / 0.38) * (1 - smooth((t - 0.82) / 0.42))
            p.headPitch += 0.18 * reach; p.squash = 0.07 * reach
            p.earBack += 0.26 * reach
            p.fl += V3(1, 7, 35) * reach; p.fr += V3(1, -7, 35) * reach
        case .purr:
            let sway = sin(12 * t)
            p.headRoll = 0.14 * sway; p.tailSide = 0.23 * sway
            p.hl.z += max(0, sway) * 5; p.hr.z += max(0, -sway) * 5
            p.fl = V3(3, 45, 22 + 8 * sway); p.fr = V3(3, -45, 22 - 8 * sway)
        case .fall:
            let dazed = 1 - smooth((t - 1.1) / 1.35)
            let wobble = sin(t * 10) * dazed
            sit(&p, smooth((t - 0.6) / 0.22) * dazed)
            p.headRoll = 0.32 * wobble; p.tailSide = -0.29 * wobble
            p.earBack += 0.62 * dazed
            p.fl.z += 17 * max(0, wobble); p.fr.z += 17 * max(0, -wobble)
        case .roll:
            // Centre the folded egg on the shared camera pivot (z = 23).
            p.hip.z = 0; p.headPitch = 0; p.rollY = a.rollAngle
            p.earBack = 1; p.earSwing = 0.46; p.tuck = 1
            p.hl = V3(5, 11, -9); p.hr = V3(5, -11, -9)
            p.fl = V3(8, 27, 7); p.fr = V3(8, -27, 7)
            // As the egg turns, transfer its weight from the feet to the
            // coat, folded ear joints and charging port in turn.
            let c = cos(a.rollAngle), s = sin(a.rollAngle)
            let shell = max(hypot(31 * c, 23 * s) - 7 * c, 24 * abs(s) + 23 * c)
            let ears = 4 - 39 * c + max(-3 * s, -12 * s)
            let port = 6 * abs(c) + 17 * c - 28 * s
            let feet = 4 + 32 * c + 5 * s
            p.lift = max(shell, ears, port, feet) - 23
        case .play:
            let spot = a.toy.spot(t).p
            p.headYaw = clamp(spot.y / 60, -0.26, 0.26)
            p.headPitch = clamp((spot.z - 37) / 90, -0.32, 0.2)
            if a.toy == .fish {
                let hug = smooth((38 - spot.x) / 36)
                sit(&p, hug)
                p.hip.x -= 21 * hug; p.hl.x -= 21 * hug; p.hr.x -= 21 * hug
            }
        }

        if strike > 0 {
            p.headPitch = mix(p.headPitch, -0.44, strike)
            p.hip.z = mix(p.hip.z, 14.5, strike)
            p.squash += Self.strikeSquash * strike
            p.earSwing -= 0.21 * strike
        }
        if a.act == .idle || a.act == .sit || a.act == .walk || a.act == .loading || a.act == .play {
            if a.blinking { p.eyeOpen = 0 }
            if a.twitching { p.tailSide += 0.18; p.earSwing += 0.21 }
        }
        orient(&p)
        if a.act != .rightPaw { p.fl = mix(p.fl, V3(Self.strikeReach, 9, Self.strikeHeight), strike) }
        if a.act != .leftPaw { p.fr = mix(p.fr, V3(Self.strikeReach, -9, Self.strikeHeight), strike) }
        if a.act == .play {
            let spot = a.toy.spot(t).p
            let x = spot.x - 3, y = max(10, abs(spot.y) + 4), z = max(6, spot.z - 4)
            p.fl = mix(p.fl, V3(x, y, z), smooth((spot.y + 10) / 10))
            p.fr = mix(p.fr, V3(x, -y, z), smooth((10 - spot.y) / 10))
        }
        return p
    }

    private func orient(_ p: inout Pose) {
        let c = cos(p.headYaw), s = sin(p.headYaw)
        let forward = V3(c * cos(p.headPitch), s * cos(p.headPitch), sin(p.headPitch))
        let lateral = V3(-s, c, 0)
        let vertical = simd_cross(forward, lateral)
        let up = vertical * cos(p.headRoll) - lateral * sin(p.headRoll)
        let left = lateral * cos(p.headRoll) + vertical * sin(p.headRoll)
        let hip = p.hip
        func shell(_ v: V3) -> V3 { hip + forward * v.x + left * v.y + up * v.z }
        p.chest = hip + up * 30; p.head = hip + up * 39
        p.fl = shell(p.fl); p.fr = shell(p.fr)
    }

    private func sit(_ p: inout Pose, _ amount: Float) {
        p.tuck = amount
        p.hip += V3(-3, 0, -5.5) * amount
        p.hl += V3(11, 1, 0) * amount; p.hr += V3(11, -1, 0) * amount
        p.headPitch += 0.1 * amount; p.squash -= 0.035 * amount
        p.fl.x += 5 * amount; p.fr.x += 5 * amount
    }

    private func waddle(_ p: inout Pose, _ a: Animator) {
        let running = a.act == .run
        let phase = a.phase, angle = phase * 2 * .pi
        let stance: Float = running ? 0.33 : 0.56
        let reach: Float = running ? 13.5 : 9.7, height: Float = running ? 7 : 4.5
        let left = Pose.stride(phase, reach, height, stance)
        let right = Pose.stride(phase + 0.5, reach, height, stance)
        p.hl += left + V3(0, left.z * 0.4, 0)
        p.hr += right - V3(0, right.z * 0.4, 0)

        // Lean onto the planted foot and swing the opposite flipper forward.
        let weight = sin(angle), swing = cos(angle)
        let turn = clamp(a.turnRate / 14, -1, 1)
        let bob = running ? cos(2 * angle + 1.1) : -cos(2 * angle)
        p.hip.y = weight * 2.1; p.hip.z += 1.25 * bob
        p.headRoll = -(running ? 0.065 : 0.1) * weight - 0.08 * turn
        p.headYaw = 0.09 * swing + 0.15 * turn
        p.headPitch = (running ? -0.18 : 0.055) - a.push * 0.09 + bob * 0.025
        p.squash = (running ? 0.032 : 0.014) * bob
        p.earBack = (running ? 0.52 : 0.14) + 0.12 * a.push
        p.earSwing = -0.12 * bob; p.tailSide = 0.1 * weight - 0.18 * turn
        let arc = swing * (running ? Float(16) : 10)
        p.fl.x -= arc; p.fr.x += arc
        p.fl.z += abs(arc) * 0.4; p.fr.z += abs(arc) * 0.4
        if running {
            let jump = clamp01(min(left.z, right.z) / 2.5)
            p.lift = 3.5 * jump
            p.fl += V3(-4, 5, 8) * jump; p.fr += V3(-4, -5, 8) * jump
        }
    }
}
