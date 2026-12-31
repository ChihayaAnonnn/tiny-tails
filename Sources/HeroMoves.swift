/// Apply the gesture to a copy of the animal's two-paw strike so it never
/// feeds back into the running cycle or stored joint velocities.
enum HeroMoves {
    static func strike(_ p: inout Pose, _ power: Power, _ elapsed: Float, _ side: Float) {
        guard power != .none else { return }
        let ready = smooth(elapsed / 0.05) * (1 - smooth((elapsed - 0.06) / 0.07))
        let hit = smooth((elapsed - 0.06) / 0.08) * (1 - smooth((elapsed - 0.2) / 0.12))
        let release = smooth((elapsed - 0.23) / 0.11) * (1 - smooth((elapsed - 0.34) / 0.16))
        switch power {
        case .none: break
        case .lightning:
            // Coil, then dart forwards with both back legs stretched out.
            p.head += V3(8 * hit - 5 * ready, 0, -5 * hit)
            p.hip.x -= 6 * hit; p.chest.x += 5 * hit
            p.hl.x -= 10 * hit; p.hr.x -= 10 * hit
            p.earBack += 0.7 * hit; p.tailUp -= 1.2 * hit
        case .fire:
            // Counter-rotate the shoulders and sweep the brush through the embers.
            p.hip.y -= side * 5 * hit; p.chest.y += side * 3 * hit
            p.headYaw += side * 0.35 * hit; p.headRoll += side * 0.23 * hit
            p.tailSide += side * (1.05 * hit - 0.7 * ready - 0.35 * release)
            p.tailUp -= 0.62 * hit; p.tailCurl += 0.16 * release
        case .ice:
            // Fold the ears on takeoff and plant both paws with a hind kick.
            p.lift += 6 * ready; p.earBack += 0.65 * ready - 0.48 * hit
            p.hip.z += 10 * hit; p.hl.x -= 12 * hit; p.hr.x -= 12 * hit
            p.hl.z += 7 * hit; p.hr.z += 7 * hit
            p.headPitch += 0.18 * release
        case .quake:
            // Rise on the haunches, then brace wide and sink into the landing.
            p.head.z += 6 * ready - 7 * hit; p.chest.z += 6 * ready - 6 * hit
            p.hip.z -= 4 * hit; p.hipR += 1.6 * hit
            p.fl.y += 6 * hit; p.fr.y -= 6 * hit
            p.hl.y += 4 * hit; p.hr.y -= 4 * hit
        case .shadow:
            // Slip sideways in a low crouch, then look back through the smoke.
            p.hip += V3(3 * hit, -8 * side * hit, -11 * hit)
            p.chest.y += side * 5 * hit; p.head.y += side * 8 * hit
            p.headYaw -= side * 0.44 * release; p.tailSide += side * 0.9 * hit
            p.tailUp -= 0.94 * hit; p.earBack += 0.56 * hit
        case .stars:
            // A play bow followed by a small bouncing salute.
            p.hip.z += 6 * hit; p.chest.z -= 6 * hit
            p.head.z -= 5 * hit; p.headRoll += 0.28 * (hit - release)
            p.lift += 8 * release; p.fl.z += 8 * release
            p.tailSide += 0.65 * (hit - release)
        }
    }

    static func trail(_ power: Power, _ frame: RigFrame) -> V2 {
        switch power {
        case .fire: return frame.tailTip
        case .ice: return frame.hindFeet
        case .quake: return frame.footing
        case .shadow: return frame.hip
        default: return frame.hem
        }
    }
}
