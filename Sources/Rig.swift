import Foundation
import simd

/// Canvas: 240 x 220 units, ground point of the cat at (120, 58), y up.
let canvasW: Float = 240, canvasH: Float = 220
let originU = V2(120, 58)
private let camS: Float = 0.42, camC: Float = 0.9075     // camera looks down about 25 degrees

struct Prim {               // one rounded bone, already projected to the screen
    var a: SIMD4<Float>     // x, y, depth, radius
    var b: SIMD4<Float>
    var sh: SIMD4<Float>    // shadow end points on the ground
    var up: SIMD4<Float>    // "back of the cat" direction in view space, w = blend softness
    var info: SIMD4<Float>  // part, t0, t1, ear side or leg facing
}
struct Uniforms {
    var view = SIMD4<Float>()       // px per unit, height px, prim count, time
    var headC = SIMD4<Float>(), headF = SIMD4<Float>(), headL = SIMD4<Float>(), headU = SIMD4<Float>()
    var fur = SIMD4<Float>(), fur2 = SIMD4<Float>(), eye = SIMD4<Float>(), pupil = SIMD4<Float>(), outline = SIMD4<Float>()
    var line = SIMD4<Float>(), inner = SIMD4<Float>(), acc = SIMD4<Float>()
    var p1 = SIMD4<Float>()         // pattern, outline width, eye mode, eye open
    var p2 = SIMD4<Float>()         // mouth, spinner (-1 = none), nose, eye size
    var p3 = SIMD4<Float>()         // shadow alpha, pupil size, animal, material family
    var shadow = SIMD4<Float>()     // projected ground shadow bounds
}
// Material is independent of the skeleton. Value 1 is reserved by the existing accessory shader.
enum RigMaterial: Float { case fur = 0, pip = 2, eous = 3 }

enum Part: Float {
    case body = 0, neck, head, foreleg, forelow, hindleg, hindlow, paw, ear, tail, acc, white, muzzle
    case joint, trim, receiver, mitten, aerial, satchel, ribbon, knot, port
}

struct RigFrame {
    var prims: [Prim] = []
    var u = Uniforms()
    var head = V2(), earTop = V2(), mouth = V2(), footing = V2()
    // The first four paths end at the two hands and two feet. Other paths
    // are for drawing only, so a missing tail or a single aerial is valid.
    var bones: [[V2]] = []
    var spine: [SIMD4<Float>] = []
    var cape: [V2]?
    var chest = V2(), hip = V2()
    var tailEnd: V2?, leftEar: V2?, rightEar: V2?
    var tailTip: V2 { tailEnd ?? hip }
    var hem: V2 { cape?.last ?? tailTip }
    var hindFeet: V2 { (bones[2].last! + bones[3].last!) * 0.5 }
    func earTip(_ left: Bool) -> V2 { (left ? leftEar : rightEar) ?? earTop }
    func paw(_ act: Act) -> V2 {
        switch act {
        case .leftPaw: return bones[0].last!
        case .rightPaw: return bones[1].last!
        default: return (bones[0].last! + bones[1].last!) * 0.5
        }
    }
}

func projectGround(_ x: Float, _ y: Float) -> V2 { V2(x, y * camS) }

func rigFrame(_ a: Animator, _ s: Style) -> RigFrame {
    buildRig(a, style: s, spinner: a.act == .loading ? frac(a.time * 1.1) : -1)
}

func buildRig(_ a: Animator, style s: Style, spinner: Float = -1, shadow: Float = 1,
              tweak: ((inout Pose) -> Void)? = nil) -> RigFrame {
    var p = a.pose
    if a.act == .bothPaws && s.animal.bodyPlan == .quadruped {
        HeroMoves.strike(&p, s.power, a.t, a.viewSide)
    }
    tweak?(&p)
    var ground = shadow
    if let contact = a.brace, contact.edge == .bottom { ground *= 1 - contact.grip }
    let rig = Rig(p, a.heading + a.spin, s, a.tail, a.brace, a.eousFlex)
    return rig.run(a.strategy, s, a.eyes, spinner, a.time, ground, a.wind, a.cape)
}

/// Manually supplied poses have no stored joint velocities.
func buildRig(_ pose: Pose, style s: Style, heading: Float, eyes: EyeMode, spinner: Float, time: Float,
              shadow: Float = 1, wind: Float = 0) -> RigFrame {
    let cape = CapeMotion(phase: time * (4 + 13 * wind))
    return Rig(pose, heading, s).run(RigRegistry.forSpecies(s.animal), s, eyes, spinner, time, shadow, wind, cape)
}

final class Rig {
    var out = RigFrame()
    var material = RigMaterial.fur
    let pose: Pose
    let tailMotion: TailMotion?
    let eousFlex: EousFlex?
    private let projection: Projection
    let limbs: LimbProportions
    private let contact: WindowPose?
    private let animal: Animal
    private(set) var forward = V3(), left = V3(), up = V3()
    private(set) var headScale: Float = 1, capeWind: Float = 0
    var rolling: Bool { projection.rolling }

    fileprivate init(_ source: Pose, _ heading: Float, _ style: Style,
                     _ tail: TailMotion? = nil, _ contact: WindowPose? = nil, _ flex: EousFlex? = nil) {
        eousFlex = flex
        limbs = style.proportions
        animal = style.animal
        self.contact = contact
        // Keep the simulation in species units. Raise the shoulder and hip above
        // planted feet, with less extension in a crouch or when curled up.
        var p = source
        if animal.bodyPlan == .biped {
            // Vary the suspension height without stretching the shell or moving the soles.
            let rise = (limbs.length - 1) * clamp(p.hip.z - 6, 0, 18) * (1 - clamp01(p.tuck))
            p.hip.z += rise; p.chest.z += rise; p.head.z += rise
            p.fl.z += rise * smooth(p.fl.z / 20); p.fr.z += rise * smooth(p.fr.z / 20)
        } else if limbs.length != 1 && animal.bodyPlan == .quadruped {
            let amount = (limbs.length - 1) * clamp01(p.legExtension) * (1 - clamp01(p.tuck))
            let rise = amount * clamp(p.chest.z - 6, 0, 29)
            p.hip.z += amount * clamp(p.hip.z - 6, 0, 28)
            p.chest.z += rise
            p.head.z += rise
        }
        pose = p
        tailMotion = tail
        projection = Projection(p, heading, upright: animal == .eous)
        out.prims.reserveCapacity(80)
        out.bones.reserveCapacity(8)
    }

    static func heightAt(_ projectedY: Float, _ depth: Float) -> Float {
        (projectedY - depth * camS) / camC
    }

    /// The same transform projects bones and pins the dragged paws to a rim.
    struct Projection {
        private let pivot: Float = 23
        private let ch, sh, cx, sx, cy, sy, scale, stretch, lift: Float
        let sine, cosine: Float
        let rolling: Bool

        init(_ p: Pose, _ heading: Float, upright: Bool = false) {
            // A lower camera keeps the short legs and the visor above the scarf visible.
            sine = upright ? EousRig.cameraSine : camS
            cosine = upright ? sqrt(1 - sine * sine) : camC
            ch = cos(heading); sh = sin(heading)
            cx = cos(p.rollX); sx = sin(p.rollX); cy = cos(p.rollY); sy = sin(p.rollY)
            rolling = abs(p.rollX) > 0.01 || abs(p.rollY) > 0.01
            scale = 1 - p.squash * 0.5; stretch = 1 + p.squash; lift = p.lift
        }

        private func rot(_ v: V3) -> V3 {
            guard rolling else { return v }
            let a = V3(v.x * cy + v.z * sy, v.y, -v.x * sy + v.z * cy)
            return V3(a.x, a.y * cx - a.z * sx, a.y * sx + a.z * cx)
        }

        func world(_ p: V3) -> V3 {
            var q = p; q.z -= pivot; q = rot(q); q.z += pivot
            q.x *= scale; q.y *= scale; q.z = q.z * stretch + lift
            return V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z)
        }

        func viewDir(_ d: V3) -> V3 {
            let q = rot(d), w = V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z)
            return V3(w.x, w.y * sine + w.z * cosine, -w.y * cosine + w.z * sine)
        }

        /// Move a point in the camera plane without changing its depth.
        func pin(_ point: V3, _ x: Float, _ y: Float) -> V3 {
            let w = world(point)
            let dx = x - w.x, dy = (y - w.y * sine - w.z * cosine) / (sine * sine + cosine * cosine)
            let v = V3((dx * ch + dy * sine * sh) / scale,
                       (-dx * sh + dy * sine * ch) / scale, dy * cosine / stretch)
            guard rolling else { return point + v }
            let a = V3(v.x, v.y * cx + v.z * sx, -v.y * sx + v.z * cx)
            return point + V3(a.x * cy - a.z * sy, a.y, a.x * sy + a.z * cy)
        }
    }

    private func proj(_ w: V3) -> V3 {
        V3(w.x + originU.x, w.y * projection.sine + w.z * projection.cosine + originU.y,
           -w.y * projection.cosine + w.z * projection.sine)
    }
    private func ground(_ w: V3) -> V2 {
        V2(w.x + w.z * 0.24 + originU.x, (w.y - w.z * 0.02) * camS + originU.y - 1)
    }
    func flat(_ p: V3) -> V2 {
        let q = proj(projection.world(p))
        return V2(q.x, q.y)
    }
    func headPoint(_ f: Float, _ l: Float, _ u: Float) -> V3 {
        pose.head + (forward * f + left * l + up * u) * headScale
    }
    func guide(_ points: [V2]) { out.bones.append(points) }

    func add(_ a: V3, _ ra: Float, _ b: V3, _ rb: Float, _ part: Part, _ k: Float,
             _ direction: V3 = V3(0, 0, 1), _ t0: Float = 0, _ t1: Float = 1, _ side: Float = 0) {
        let wa = projection.world(a), wb = projection.world(b), ga = ground(wa), gb = ground(wb)
        out.prims.append(Prim(a: SIMD4(proj(wa), ra), b: SIMD4(proj(wb), rb),
                              sh: SIMD4(ga.x, ga.y, gb.x, gb.y), up: SIMD4(projection.viewDir(direction), k),
                              info: SIMD4(part.rawValue, t0, t1, side)))
    }

    func archedTorso(_ hr: Float, _ cr: Float, _ dorsal: V3, _ arch: Float, _ waistScale: Float) -> V3 {
        let waist = mix(pose.hip, pose.chest, 0.5) + dorsal * arch
        let radius = waistScale * (hr + cr)
        add(pose.hip, hr, waist, radius, .body, 0, dorsal, 0, 0.5)
        add(waist, radius, pose.chest, cr, .body, 3, dorsal, 0.5, 1)
        return waist
    }

    func standardLegs() {
        func leg(_ root: V3, _ paw: V3, _ front: Bool) {
            let knee = mix(root, paw, 0.52) + V3(front ? -2 : 4, 0, 0)
            let foot = paw + V3(3.2, 0, 0)
            add(root, front ? 8 : 9.4, knee, 6.7, front ? .foreleg : .hindleg, 6, V3(0, 0, 1), 0, 0.5)
            add(knee, 6.7, paw, 6, front ? .forelow : .hindlow, 4, V3(0, 0, 1), 0.5)
            add(paw, 6.2, foot, 6, .paw, 2)
            guide([flat(root), flat(knee), flat(paw), flat(foot)])
        }
        leg(pose.chest + V3(0, 6, -3), pose.fl, true)
        leg(pose.chest + V3(0, -6, -3), pose.fr, true)
        leg(pose.hip + V3(-1, 7, -3), pose.hl, false)
        leg(pose.hip + V3(-1, -7, -3), pose.hr, false)
    }

    // Bears have broad soles and rabbits already have elongated feet.
    var pawScale: Float {
        switch animal {
        case .bear: return 1.22 * limbs.pawSize
        case .bunny: return 1.26 * limbs.pawSize
        default: return 1.4 * limbs.pawSize
        }
    }

    // Preserve the bottom of a planted paw as its radius changes. At a window
    // the contact normal replaces "down", including during the hanging pose.
    func pawShift(_ pad: V3, _ toe: V3, _ front: Bool, _ palm: Float, _ tip: Float, _ extra: Float) -> V3 {
        let lift = V3(0, 0, extra / (camC * (1 + pose.squash)))
        guard front, let contact else { return rolling ? .zero : lift }
        let point = flat(toe) - originU
        let heel = flat(pad) - originU
        let inward = Float(contact.edge.inward)
        var target = point
        if contact.edge.vertical {
            let rim = max(point.y * inward + tip, heel.y * inward + palm) + extra
            target.y += contact.y - inward * rim
        } else {
            let rim = max(point.x * inward + tip, heel.x * inward + palm) + extra
            target.x += contact.x - inward * rim
        }
        let attached = projection.pin(toe, target.x, target.y) - toe
        return mix(rolling ? .zero : lift, attached, contact.grip)
    }

    /// Round the articulated chain without moving its endpoints along the stride.
    func jointedLeg(_ root: V3, _ joint: V3, _ ankle: V3, _ pad: V3, _ toe: V3, _ front: Bool,
                    _ upper: Float, _ middle: Float, _ lower: Float, _ palm: Float, _ tip: Float) {
        let extra = tip * (pawScale - 1)
        let shift = pawShift(pad, toe, front, palm, tip, extra)
        let pad = pad + shift, toe = toe + shift
        let curve = pose.legBend * (front ? 0.9 : 1)
        let joint = mix(mix(root, pad, 0.39), joint, curve)
        // Bears roll off the heel instead of lifting a high hock.
        let ankle = animal == .bear ? ankle + shift : mix(mix(root, pad, 0.73), ankle, curve * (front ? 1 : 0.72))
        let width = limbs.thickness
        let upper = upper * 1.05 * mix(1, width, 0.6)
        let middle = middle * 1.12 * width
        let lower = lower * 1.28 * mix(1, width, 0.8)
        let palm = palm + extra, tip = tip + extra
        let shin: Part = front ? .forelow : .hindlow
        let facing = projection.viewDir(V3(0, root.y > 0 ? 1 : -1, 0)).z
        let vertical = V3(0, 0, 1)
        add(root, upper, joint, middle, front ? .foreleg : .hindleg, 6.5, vertical, 0, 0.5, facing)
        add(joint, middle, ankle, lower, shin, 5, vertical, 0.5, 0.76, facing)
        add(ankle, lower, pad, palm, shin, 3.6, vertical, 0.76, 1, facing)
        add(pad, palm, toe, tip, .paw, 2.6, vertical, 0, 1, facing)
        guide([flat(root), flat(joint), flat(ankle), flat(pad), flat(toe)])
    }

    func muzzle(_ baseRadius: Float, _ reach: Float, _ height: Float, _ tipRadius: Float, _ blend: Float) {
        let tip = headPoint(reach, 0, height)
        add(headPoint(8, 0, -6), baseRadius * headScale, tip, tipRadius * headScale, .muzzle, blend, up)
        out.mouth = flat(tip)
    }

    func pointedEar(_ side: Float, _ size: Float) {
        let back = pose.earBack
        let tall = (24 - 6 * back) * size * (1 - pose.tuck * 0.55)
        let mid = headPoint(-2.5 - 4 * back, side * (11 + 2 * back), 9 + tall * 0.5)
        let swing = clamp(pose.earSwing - side * pose.headRoll, -0.2, 1)
        let tip = headPoint(-4 - 4 * back - 7 * swing, side * (13 + 4 * back + 2 * swing), 9 + tall)
        add(headPoint(-2, side * 9, 7), 10.5, mid, 6.9, .ear, 6, forward, 0, 0.5, side)
        add(mid, 6.9, tip, 1.5 + pose.tuck * 3, .ear, 5, forward, 0.5, 1, side)
    }

    /// Use the projected ear segments for both speech clearance and guides.
    private func earGuide(_ range: Range<Int>) -> V2 {
        let root = out.prims[range.lowerBound].a
        var points = [flat(pose.head), V2(root.x, root.y)]
        out.earTop.y = max(out.earTop.y, root.y + root.w)
        for i in range {
            let joint = out.prims[i].b
            points.append(V2(joint.x, joint.y))
            out.earTop.y = max(out.earTop.y, joint.y + joint.w)
        }
        guide(points)
        return points.last!
    }

    func shortTail(_ s: Style, _ height: Float, _ offset: V3, _ part: Part) -> [V2] {
        let root = pose.hip + V3(-pose.hipR * s.chub * 0.95, 0, height)
        let tip = root + offset
        add(root, 7 * s.tail, tip, 7 * s.tail, part, 1)
        return [flat(pose.hip), flat(root), flat(tip)]
    }

    func longTail(_ s: Style, _ time: Float) -> [V2] {
        var tp = pose.hip + pose.tailBase, el = pose.tailUp, sd = pose.tailSide
        let n = 18, seg = 60 * s.tail * (1 - pose.tuck * 0.55) / Float(n)
        var points = [flat(pose.hip), flat(tp)]
        points.reserveCapacity(n + 2)
        func rad(_ t: Float) -> Float {
            let thin = 5.2 - 2.2 * t
            return thin + (s.fluff - 1) * 4.2 * sin(.pi * min(1, 0.12 + t * 0.86)) + (t == 0 ? 0.8 : 0)
        }
        for i in 0..<n {
            let u = (Float(i) + 0.5) / Float(n)
            let (sway, rise) = tailMotion?.bend(u, max(1, seg * Float(n))) ?? (0, 0)
            let angle = tailUnderCape(el + rise * 0.48, Float(i) * seg), side = sd + sway * 0.72
            let dir = V3(-cos(angle) * cos(side), cos(angle) * sin(side), sin(angle))
            var q = tp + dir * seg
            if !rolling { q.z = max(q.z, 4.5) }
            let t0 = Float(i) / Float(n), t1 = Float(i + 1) / Float(n)
            add(tp, rad(t0), q, rad(t1), .tail, i == 0 ? 7 : 1.5, V3(-1, 0, 0), t0, t1)
            tp = q; points.append(flat(q))
            let w = Float(i) / Float(n - 1), share = 7 / Float(n) * (0.55 + 0.9 * w)
            el += pose.tailCurl * 1.16 * share
            sd += (pose.tailSideCurl + pose.tailWave * sin(time * 3.2 - w * 3.4)) * share
        }
        return points
    }

    fileprivate func run(_ strategy: any CharacterRig, _ s: Style, _ eyes: EyeMode, _ spinner: Float,
                         _ time: Float, _ shadow: Float, _ wind: Float, _ capeMotion: CapeMotion) -> RigFrame {
        let cyaw = cos(pose.headYaw), syaw = sin(pose.headYaw)
        let cp = cos(pose.headPitch), sp = sin(pose.headPitch)
        let cr2 = cos(pose.headRoll), sr = sin(pose.headRoll)
        forward = V3(cyaw * cp, syaw * cp, sp)
        let l0 = V3(-syaw, cyaw, 0), u0 = simd_cross(forward, l0)
        left = l0 * cr2 + u0 * sr
        up = u0 * cr2 - l0 * sr
        let biped = s.animal.bodyPlan == .biped
        headScale = s.head * (biped ? 1 : 1.1)
        let radius = 19 * headScale
        let hc = proj(projection.world(headPoint(biped ? 0 : 1.2, 0, 0)))
        out.chest = flat(pose.chest); out.hip = flat(pose.hip)
        out.head = V2(hc.x, hc.y)
        out.earTop = V2(hc.x, hc.y + radius)
        let planted = projection.world(pose.hl.z <= pose.hr.z ? pose.hl : pose.hr)
        out.footing = originU + V2(planted.x, planted.y * projection.sine)
        strategy.assemble(self, s, time, wind, capeMotion)

        // All body plans share the camera, colour palette and expression state.
        let furC = NSColorCache.rgba(s.fur), lum = simd_dot(V3(furC.x, furC.y, furC.z), V3(0.3, 0.59, 0.11))
        out.u.headC = SIMD4(hc, radius)
        out.u.headF = SIMD4(projection.viewDir(forward), 0); out.u.headL = SIMD4(projection.viewDir(left), 0); out.u.headU = SIMD4(projection.viewDir(up), 0)
        out.u.fur = furC; out.u.fur2 = NSColorCache.rgba(s.fur2); out.u.eye = NSColorCache.rgba(s.eye); out.u.pupil = NSColorCache.rgba(s.pupil)
        out.u.outline = NSColorCache.rgba(s.outline); out.u.inner = NSColorCache.rgba(s.inner); out.u.acc = NSColorCache.rgba(s.accessoryColor)
        let l3 = V3(furC.x, furC.y, furC.z)
        out.u.line = SIMD4(lum < 0.25 ? l3 + (V3(repeating: 1) - l3) * 0.26 : l3 * 0.72, 1)
        if material == .eous { out.u.line = NSColorCache.rgba(s.accent) }
        out.u.p1 = SIMD4(Float(s.pattern.rawValue), 3.4 * s.outlineWidth, eyes.rawValue, pose.eyeOpen)
        out.u.p2 = SIMD4(pose.mouth, spinner, s.nose ? 1 : 0, s.eyeSize)
        out.u.p3 = SIMD4(0.17 * shadow * strategy.shadowScale(pose), s.pupilSize, Float(Animal.allCases.firstIndex(of: s.animal)!), material.rawValue)
        out.u.view.z = Float(out.prims.count); out.u.view.w = time
        return out
    }

    func quadruped(_ strategy: AnimalRig, _ s: Style, _ time: Float, _ wind: Float, _ capeMotion: CapeMotion) {
        let axis = simd_normalize(pose.chest - pose.hip)
        let dorsal = simd_normalize(V3(-axis.z, 0, axis.x) + V3(0, 0, 0.001))
        let hr = pose.hipR * s.chub, cr = pose.chestR * s.chub
        let waist = strategy.torso(self, hr, cr, dorsal)

        let neckEnd = mix(pose.chest, pose.head, 0.6)
        add(pose.chest, cr * 0.92, neckEnd, 13 * headScale, .neck, 9, dorsal)
        add(headPoint(-1.5, 0, 2), 18 * headScale, headPoint(3, 0, -3), 16 * headScale, .head, 8, up)
        out.mouth = flat(headPoint(17, 0, -8))
        strategy.muzzle(self)

        let firstEar = out.prims.count
        strategy.ear(self, 1, s.ears, time)
        let secondEar = out.prims.count
        strategy.ear(self, -1, s.ears, time)
        let afterEars = out.prims.count
        strategy.legs(self)
        capeWind = s.accessory == .cape ? wind : 0
        let tail = strategy.tail(self, s, time)

        // Accessories
        switch s.accessory {
        case .none: break
        case .collar, .bow:
            let n = mix(pose.chest, pose.head, 0.42), f = simd_normalize(pose.head - pose.chest)
            let fw = simd_normalize(V3(f.z, 0, -f.x) + V3(0.001, 0, 0)), r = 12.6 * max(s.chub, headScale)
            var prev = n + fw * (r * 0.9)
            for i in 1...10 {
                let a = Float(i) / 10 * 2 * .pi
                let q = n + (fw * (cos(a) * 0.9) + V3(0, sin(a), 0)) * r
                add(prev, 2.6, q, 2.6, .acc, 0); prev = q
            }
            let c = n + fw * (r + 2.5) - f
            if s.accessory == .collar { add(c - f * 2.5, 4, c - f * 3, 4, .white, 0) }
            else {
                for y in [Float(1), -1] {
                    add(c + V3(0, y, 0), 1.6, c + V3(0, y * 8.5, 0) + f * 0.5, 5, .acc, 0)
                }
                add(c + fw * 2, 2.6, c + fw * 2, 2.5, .white, 0)
            }
        case .cape:
            cape(s, waist, dorsal, hr, cr, capeMotion)
        case .santa:
            let tilt = sin(time * 2) * 2
            var prev = headPoint(1, 12.5, 14.5)
            for i in 1...10 {
                let angle = Float(i) / 10 * 2 * .pi
                let q = headPoint(1 - 10 * sin(angle), 12.5 * cos(angle), 14.5)
                add(prev, 3.6, q, 3.6, .white, 0)
                prev = q
            }
            add(headPoint(0, 0, 17), 11.5, headPoint(-5, 4, 33), 5.5, .acc, 0)
            add(headPoint(-5, 4, 33), 5.5, headPoint(-12, 14 + tilt, 34), 2.6, .acc, 1)
            add(headPoint(-13, 18 + tilt, 30), 4.8, headPoint(-13, 18 + tilt, 30.1), 4.8, .white, 0)
        }

        out.tailEnd = tail.last
        guide(tail)
        guide([flat(pose.hip), flat(waist), flat(pose.chest), flat(neckEnd), flat(pose.head)])
        out.leftEar = earGuide(firstEar..<secondEar)
        out.rightEar = earGuide(secondEar..<afterEars)
    }
}

import AppKit
enum NSColorCache {
    private static var map: [String: SIMD4<Float>] = [:]
    static func rgba(_ h: String) -> SIMD4<Float> {
        if let c = map[h] { return c }
        if map.count > 400 { map.removeAll() }
        let c = NSColor(hex: h).rgba; map[h] = c; return c
    }
}
