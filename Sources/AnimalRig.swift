import Foundation

/// Physics and rendering share one strategy. Rigs opt into window contact
/// and secondary motion only when they have the corresponding body parts.
protocol CharacterRig: AnyObject {
    var cadenceScale: Float { get }
    var movementRate: Float { get }
    var window: WindowProfile? { get }
    func pointerOffset(_ heading: Float) -> V2
    func createTailMotion() -> TailMotion?
    func shouldResetPhase(_ previous: Act, _ next: Act, _ restart: Bool) -> Bool
    func target(_ animator: Animator) -> Pose
    func shadowScale(_ pose: Pose) -> Float
    func plant(_ p: inout Pose, _ velocity: inout Pose, _ goal: Pose, _ heading: Float, _ contact: WindowPose)
    func assemble(_ rig: Rig, _ s: Style, _ time: Float, _ wind: Float, _ capeMotion: CapeMotion)
}

extension CharacterRig {
    var cadenceScale: Float { 1 }
    var movementRate: Float { 34 }
    var window: WindowProfile? { nil }
    func pointerOffset(_ heading: Float) -> V2 { projectGround(33 * cos(heading), 33 * sin(heading)) }
    var canBrace: Bool { window != nil }
    func shadowScale(_ pose: Pose) -> Float { 1 }
    func createTailMotion() -> TailMotion? { nil }
    func shouldResetPhase(_ previous: Act, _ next: Act, _ restart: Bool) -> Bool { false }
    func plant(_ p: inout Pose, _ velocity: inout Pose, _ goal: Pose, _ heading: Float, _ contact: WindowPose) {}
}

/// One immutable strategy per species, shared by the desktop, Studio and exports.
enum RigRegistry {
    private static let cat = CatRig(), fox = FoxRig(), rabbit = RabbitRig()
    private static let bear = BearRig(), dog = DogRig(), picture = AnimalRig(), pip = BipedRig(), eous = EousRig()

    static func forSpecies(_ species: Animal) -> any CharacterRig {
        switch species {
        case .cat: return cat
        case .fox: return fox
        case .bunny: return rabbit
        case .bear: return bear
        case .dog: return dog
        case .picture: return picture
        case .pip: return pip
        case .eous: return eous
        }
    }
}

/// Distances are in rig units. Stance is the fraction of a cycle spent on the ground.
struct WindowProfile {
    let reach, height, spring, stride, stance, width, spread: Float
    var response: Float { spring / 36 }
    func footfall(_ phase: Float, _ lift: Float) -> V3 {
        Pose.stride(phase, stride * stance * 0.5, lift, stance)
    }
}

/// Drawing and contact share the same toe geometry and inverse wrist fold.
struct PawShape {
    let radius, length, shorten: Float
    var travel: Float = 11, drop: Float = 3, splay: Float = 0, ground: Float = 5

    func fold(_ z: Float) -> Float { clamp01((z - ground) / travel) }
    func offset(_ fold: Float, _ side: Float) -> V3 {
        V3(length - shorten * fold, splay * side, -drop * fold)
    }
    func wrist(_ tip: V3, _ side: Float) -> V3 {
        let fold = clamp01((tip.z - ground) / (travel - drop))
        return tip - offset(fold, side)
    }
}

/// Shared quadruped poses. The sticker uses the default poses and anchors.
class AnimalRig: CharacterRig {
    func target(_ animator: Animator) -> Pose { animator.quadrupedTarget(self) }
    func assemble(_ rig: Rig, _ s: Style, _ time: Float, _ wind: Float, _ capeMotion: CapeMotion) {
        rig.quadruped(self, s, time, wind, capeMotion)
    }

    var cadenceScale: Float { 1 }
    var movementRate: Float { 34 }
    var earResponse: Float { 0.5 }
    func createTailMotion() -> TailMotion? { nil }
    func shouldResetPhase(_ previous: Act, _ next: Act, _ restart: Bool) -> Bool { false }
    func shouldMirrorTail(_ act: Act) -> Bool { act == .sit || act == .loading || act == .sleep }
    func rest(_ time: Float) -> Pose { Pose() }
    func finishPose(_ p: inout Pose, _ act: Act, _ time: Float) {}
    var window: WindowProfile? { nil }
    var forepaw: PawShape { PawShape(radius: 6, length: 3.2, shorten: 0) }
    func braceSide(_ p: inout Pose, _ phase: Float, _ contact: WindowPose, _ window: WindowProfile) {}

    func brace(_ p: inout Pose, _ phase: Float, _ contact: WindowPose) {
        guard let window else { return }
        let side = Float(contact.side), x = contact.x * side - 7
        p.fl = V3(x, window.width, contact.y + 10 + 6 * side)
        p.fr = V3(x, -window.width, contact.y + 10 - 6 * side)
        braceSide(&p, phase, contact, window)
    }

    /// Pin toes after the spring update. Leave the body free to absorb the load.
    func plant(_ p: inout Pose, _ velocity: inout Pose, _ goal: Pose, _ heading: Float, _ contact: WindowPose) {
        guard let window else { return }
        let grip = contact.grip, paw = forepaw
        if contact.side == 0 {
            let projection = Rig.Projection(p, heading)
            let sign: Float = contact.edge == .top ? 1 : -1
            func wrist(_ pad: V3, _ side: Float) -> V3 {
                let toe = pad + paw.offset(paw.fold(pad.z), side)
                let x = contact.x + sign * side * (window.width + 1)
                let y = contact.y + sign * paw.radius
                return paw.wrist(projection.pin(toe, x, y), side)
            }
            p.fl = mix(p.fl, wrist(goal.fl, 1), grip)
            p.fr = mix(p.fr, wrist(goal.fr, -1), grip)
        } else {
            let c = cos(heading), s = sin(heading), inward = Float(contact.side)
            if abs(c) >= 0.8 {
                let scale = 1 - p.squash * 0.5, stretch = 1 + p.squash, lift = p.lift
                func wrist(_ side: Float) -> V3 {
                    let y = side * (window.width + paw.splay)
                    let x = (contact.x * inward - paw.radius) / (scale * abs(c)) + y * s / c
                    let depth = scale * (x * s + y * c)
                    let height = contact.y + side * inward * window.spread
                    let z = (Rig.heightAt(height, depth) - lift) / stretch
                    return paw.wrist(V3(x, y, z), side)
                }
                p.fl = mix(p.fl, wrist(1), grip)
                p.fr = mix(p.fr, wrist(-1), grip)
            }
            p.hl = mix(p.hl, goal.hl, grip)
            p.hr = mix(p.hr, goal.hr, grip)
            velocity.hl *= 1 - grip; velocity.hr *= 1 - grip
        }
        velocity.fl *= 1 - grip; velocity.fr *= 1 - grip
    }

    func sleep(_ p: inout Pose, _ time: Float, _ elapsed: Float) {
        if elapsed < 0.45 { sit(&p, time) } else { loaf(&p, time) }
    }

    func move(_ p: inout Pose, _ phase: Float, _ act: Act) {
        if act == .run { run(&p, phase); return }
        walk(&p, phase)
        if act != .drag { return }
        bow(&p)
        p.hip = V3(-13, 0, 35); p.chest = V3(15, 0, 24); p.head = V3(25, 0, 41)
        p.fl = V3(32, 5, 7); p.fr = V3(32, -5, 7)
    }

    func walk(_ p: inout Pose, _ phase: Float) {
        let a: Float = 11, w = phase * 2 * .pi
        p.fl += Pose.stride(phase, a, 8); p.hr += Pose.stride(phase + 0.08, a, 7); p.fr += Pose.stride(phase + 0.5, a, 8); p.hl += Pose.stride(phase + 0.58, a, 7)
        let bob = sin(w * 2) * 1.6
        p.hip.z += bob; p.chest.z -= bob * 0.6; p.head.z -= bob * 0.5; p.head.x += sin(w * 2 + 0.6) * 0.9
        p.hip.y = sin(w) * 1.2; p.chest.y = -sin(w) * 1
        p.tailUp = 0.95 + sin(w * 2) * 0.07; p.tailSide = sin(w) * 0.32; p.tailCurl = 0.15; p.tailWave = 0.14; p.squash = sin(w * 2 + 0.5) * 0.022; p.headRoll = sin(w) * 0.045
    }
    func run(_ p: inout Pose, _ phase: Float) {
        let w = phase * 2 * .pi, s = sin(w), c = cos(w)
        p.hip = V3(-18 - s * 4, 0, 29 + c * 4); p.chest = V3(12 + s * 4, 0, 30 - c * 3); p.head = V3(27 + s * 3, 0, 50 - c * 2.5)
        p.lift = max(0, s) * 7
        p.fl = V3(14 + s * 20, 6, 5 + max(0, c) * 9); p.fr = V3(14 + sin(w - 0.5) * 20, -6, 5 + max(0, cos(w - 0.5)) * 9)
        p.hl = V3(-17 - s * 19, 6.5, 5 + max(0, -c) * 7); p.hr = V3(-17 - sin(w - 0.4) * 19, -6.5, 5 + max(0, -cos(w - 0.4)) * 7)
        p.squash = s * 0.05; p.tailUp = 0.6 + c * 0.2; p.tailCurl = 0.07 + s * 0.05; p.tailWave = 0.16; p.earBack = 0.35; p.hipR = 13.5; p.chestR = 12.5
    }
    func sit(_ p: inout Pose, _ time: Float) {
        let b = sin(time * 2.1)
        p.hip = V3(-8, 0, 17); p.chest = V3(4, 0, 38 + b * 0.5); p.head = V3(9, 0, 63 + b * 0.8); p.hipR = 18.5 + b * 0.2; p.chestR = 14.5
        p.fl = V3(12, 5, 5); p.fr = V3(12, -5, 5); p.hl = V3(5, 11, 5); p.hr = V3(5, -11, 5)
        p.tailBase = V3(-13, 0, -10); p.tailUp = -0.1; p.tailCurl = 0.07 + max(0, sin(time * 1.3)) * 0.09
        p.tailSide = 0.85 + sin(time * 0.9) * 0.12; p.tailSideCurl = 0.25 + sin(time * 0.9 - 0.8) * 0.07; p.tailWave = 0
    }
    func loaf(_ p: inout Pose, _ time: Float) {
        let b = sin(time * 1.6)
        p.hip = V3(-12, 0, 15 + b * 0.5); p.chest = V3(6, 0, 14); p.head = V3(17, 3, 20 + b * 0.5); p.hipR = 16 + b * 0.5; p.chestR = 14
        p.fl = V3(14, 7, 5); p.fr = V3(14, -7, 5); p.hl = V3(-6, 11, 5); p.hr = V3(-6, -11, 5)
        p.headPitch = 0.1; p.headRoll = 0.13; p.tailBase = V3(-13, 0, -9); p.tailUp = 0; p.tailCurl = 0; p.tailSide = 1; p.tailSideCurl = 0.42; p.tailWave = 0
    }
    func bow(_ p: inout Pose) {
        p.hip = V3(-14, 0, 37); p.chest = V3(15, 0, 19); p.head = V3(24, 0, 34); p.headPitch = 0.2
        p.fl = V3(35, 6, 5); p.fr = V3(35, -6, 5); p.tailUp = 1.2; p.tailCurl = 0.1
    }

    func tap(_ p: inout Pose, _ act: Act, _ elapsed: Float) {
        let both = act == .bothPaws
        if elapsed < 0.07 {
            p.squash = 0.07
            if both {
                p.lift = 9; p.fl = V3(29, 6, 26); p.fr = V3(29, -6, 26)
                p.chest.z += 6; p.head.z += 5
            } else {
                p.chest.z += 4; p.head += V3(-2, 0, 4)
                if act == .leftPaw { p.fl = V3(25, 7, 32) } else { p.fr = V3(25, -7, 32) }
            }
        } else if elapsed < 0.3 {
            p.chest = V3(16, 0, 26); p.head = V3(28, 0, 45); p.headPitch = 0.05
            if both || act == .leftPaw { p.fl = V3(32, 4, 5) }
            if both || act == .rightPaw { p.fr = V3(32, -4, 5) }
            p.tailUp = 1.5; p.squash = both ? -0.12 : -0.07
        }
    }

    func purr(_ p: inout Pose, _ time: Float, _ phase: Float) {
        p.head.y = sin(time * 40) * 0.5; p.hip.y = -sin(time * 40) * 0.5; p.headPitch = 0.22
        p.fl += Pose.stride(phase, 3, 4); p.hr += Pose.stride(phase, 3, 4)
        p.fr += Pose.stride(phase + 0.5, 3, 4); p.hl += Pose.stride(phase + 0.5, 3, 4)
    }

    func tumble(_ p: inout Pose, _ time: Float, _ side: Float) {
        let k = sin(time * 9) * 1.5
        p.rollX = .pi * 0.9; p.lift = 2
        p.hip = V3(-16, 0, 33); p.chest = V3(12, 0, 34); p.head = V3(34, 0, 37)
        p.headPitch = -0.85; p.headYaw = 0.35 * side
        p.fl = V3(14 + k, 8, 1); p.fr = V3(10 - k, -8, 1)
        p.hl = V3(-20 - k, 8, 1); p.hr = V3(-16 + k, -8, 1)
        p.tailUp = 0; p.tailCurl = 0.02
    }

    func torso(_ rig: Rig, _ hipRadius: Float, _ chestRadius: Float, _ dorsal: V3) -> V3 {
        rig.add(rig.pose.hip, hipRadius, rig.pose.chest, chestRadius, .body, 0, dorsal)
        return mix(rig.pose.hip, rig.pose.chest, 0.5)
    }
    func muzzle(_ rig: Rig) {}
    func ear(_ rig: Rig, _ side: Float, _ size: Float, _ time: Float) { rig.pointedEar(side, size) }
    func legs(_ rig: Rig) { rig.standardLegs() }
    func tail(_ rig: Rig, _ style: Style, _ time: Float) -> [V2] { rig.longTail(style, time) }
    func shadowScale(_ pose: Pose) -> Float { 1 }
}
