import Foundation
import simd

/// Check the projected frame used by the renderer, including the real endpoints
/// of the ears, paws and cape. No view, display link or GPU is needed.
func rigTests(_ check: (Bool, String) -> Void) {
    func sample(_ animal: Animal, _ act: Act, _ phase: Float) -> Animator {
        let a = Animator()
        a.species = animal
        a.gait = 1
        a.heading = 0
        a.play(act)
        a.seek(phase)
        return a
    }

    let standing = sample(.cat, .idle, 0)
    let orange = Style.builtins[1]
    let base = rigFrame(standing, orange)
    let rear = base.bones[2]
    let pawRadius = base.prims.first { $0.info.x == Part.paw.rawValue }!.b.w
    check(abs(rear[1].x - rear[2].x) < 7 && abs(base.chest.y - originU.y - 34 * 0.9075) < 0.01,
          "rounded hocks keep the standing cat's shoulder height")
    check(abs(pawRadius - 7.6) < 0.05, "the standing cat has plush paws")
    for var style in Style.builtins where style.animal.bodyPlan == .quadruped && style.power == .none {
        let a = sample(style.animal, .idle, 0)
        let normal = rigFrame(a, style)
        style.proportions.length = 0.75
        let short = rigFrame(a, style)
        style.proportions.length = 1.3
        let tall = rigFrame(a, style)
        check(short.chest.y < normal.chest.y && normal.chest.y < tall.chest.y &&
              short.bones[0].last == tall.bones[0].last && short.bones[2].last == tall.bones[2].last,
              "\(style.id) length changes shoulder height without moving toes")
        style.proportions.thickness = 0.7
        let thin = rigFrame(a, style)
        style.proportions.thickness = 1.4
        let thick = rigFrame(a, style)
        let thigh = normal.prims.firstIndex { $0.info.x == Part.hindleg.rawValue }!
        check(thick.prims[thigh].b.w > thin.prims[thigh].b.w && thin.bones == thick.bones,
              "\(style.id) thickness does not alter the stride")
        style.proportions.pawSize = 0.75
        let small = rigFrame(a, style).prims.filter { $0.info.x == Part.paw.rawValue }
        style.proportions.pawSize = 1.5
        let big = rigFrame(a, style).prims.filter { $0.info.x == Part.paw.rawValue }
        check(small.count >= 4 && zip(small, big).allSatisfy { s, b in
            b.b.w > s.b.w && abs((b.b.y - b.b.w) - (s.b.y - s.b.w)) < 0.001
        }, "\(style.id) paw size preserves ground contact")
    }

    let rising = sample(.cat, .sit, 1)
    rising.play(.run)
    rising.step(1 / 60)
    check(rising.pose.legExtension > 0.35 && rising.pose.legExtension < 1 &&
          rising.pose.legBend > 0.37 && rising.pose.legBend < 0.57,
          "leg extension and bend blend when starting a run from sitting")

    let desktop = Animator(), preview = Animator()
    for species in Animal.allCases {
        desktop.species = species
        preview.species = species
        desktop.play(.run, restart: true)
        desktop.seek(0.17)
        let paw = desktop.pose.fl
        preview.play(.sit, restart: true)
        preview.seek(0.62)
        check(desktop.strategy === preview.strategy && desktop.pose.fl == paw && desktop.t == 0.17 &&
              desktop.act == .run, "\(species) shares a strategy with independent animation state")
    }

    let cat = sample(.cat, .walk, 0.1).pose
    check(cat.fl.z == 5 && cat.fr.z == 5 && cat.hl.z == 5 && cat.hr.z > 10, "cat walks on three supporting paws")
    let left = sample(.cat, .purr, 0.13).pose, right = sample(.cat, .purr, 0.39).pose
    check(left.fl.z > 12 && left.fr.z == 5 && right.fr.z > 12 && right.fl.z == 5 &&
          left.hl == right.hl && left.hr == right.hr, "cat kneads without moving its hind paws")
    let fox = sample(.fox, .walk, 0.22).pose
    check(fox.fl.z == 5 && fox.hr.z == 5 && fox.fr.z > 9 && fox.hl.z > 9 && fox.fl.y < cat.fl.y,
          "fox trots on narrow diagonals")
    if let style = Style.builtins.first(where: { $0.animal == .fox }) {
        let a = sample(.fox, .sit, 0)
        func tailLag() -> Float {
            let rest = buildRig(a.pose, style: style, heading: a.heading, eyes: a.eyes, spinner: -1, time: a.time)
            let d = rigFrame(a, style).tailTip - rest.tailTip
            return hypot(d.x, d.y)
        }
        a.heading = -0.45
        a.step(1 / 60)
        let lag = tailLag()
        for _ in 0..<60 { a.step(1 / 60) }
        check(lag > 3 && tailLag() < 1, "fox tail trails a turn and settles")
        a.heading = 0
        a.step(1 / 60)
        a.seek(0)
        check(tailLag() == 0, "seeking clears tail inertia")
    }
    let puppy = sample(.dog, .sit, 0.6).pose, cub = sample(.bear, .sit, 0.6).pose
    check(puppy.fl.z < 6 && cub.fl.z > 18 && cub.fl.y > puppy.fl.y, "sitting bear raises its broad paws")
    let start = sample(.bunny, .run, 0.16).pose, peak = sample(.bunny, .run, 0.48).pose
    let land = sample(.bunny, .run, 0.79).pose
    check(start.hl.z == 5 && start.hr.z == 5 && peak.fl.z == peak.fr.z && peak.hl.z == peak.hr.z &&
          peak.hl.z > 15 && peak.fl.z > 15 && land.fl.z == 5 && land.hl.z > 5,
          "rabbit takes off in pairs and lands forepaws first")
    var large = Style(animal: .bunny, head: 1.25, ears: 1.5, hero: .quake)
    large.outlineWidth = 1.4
    large.proportions.length = 1.3
    var visible = true
    for act in [Act.sit, .loading, .leftPaw, .bothPaws, .meow] {
        let a = sample(.bunny, act, 0.05)
        for i in 0..<12 {
            a.heading = Float(i) * .pi / 6
            let frame = rigFrame(a, large)
            if frame.earTop.y + frame.u.p1.y >= canvasH - 25 { visible = false }
        }
    }
    check(visible, "oversized rabbit ears stay within the preview during special moves")

    let rabbit = sample(.bunny, .sleep, 1)
    rabbit.play(.walk)
    check(rabbit.phase == 0, "rabbit starts from takeoff")
    rabbit.step(0.03)
    let phase = rabbit.phase
    rabbit.play(.run)
    check(phase > 0 && rabbit.phase == phase, "rabbit keeps hop phase when accelerating")
    rabbit.play(.idle)
    rabbit.species = .cat
    rabbit.step(1 / 60)
    check(abs(rabbit.pose.hip.z - Pose().hip.z) < 0.01, "species change clears old spring velocities")

    for style in [Style.pip, .eous] { checkBipedRig(style, check) }
    checkEousJoints(check)
    let robot = sample(.pip, .run, 0.2)
    robot.species = .eous
    let eous = rigFrame(robot, .eous)
    robot.species = .pip
    let pip = rigFrame(robot, .pip)
    check(eous.u.p3.w == RigMaterial.eous.rawValue && pip.u.p3.w == RigMaterial.pip.rawValue &&
          eous.spine.count == 9 && pip.spine.isEmpty && eous.bones != pip.bones && robot.act == .run,
          "switching bipeds updates the geometry and material during a run")

    for style in Style.builtins where style.animal.bodyPlan == .quadruped {
        let a = sample(style.animal, .run, 0.28)
        let frame = rigFrame(a, style)
        let legs = frame.bones.prefix(4)
        check(frame.bones.count == 8 && legs.allSatisfy { $0.count == 5 } &&
              frame.prims.count <= 100, "\(style.id) fits the renderer with all four articulated limbs")
        for i in 0...1 {
            let ears = frame.prims.filter { $0.info.x == Part.ear.rawValue && $0.info.w == (i == 0 ? 1 : -1) }
            let path = frame.bones[6 + i]
            let aligned = path.dropFirst(2).elementsEqual(ears.map { V2($0.b.x, $0.b.y) })
            check(!ears.isEmpty && aligned, "\(style.id) ear \(i) guide follows projected joints")
        }
        if style.power != .none { checkHeroRig(style, check) }
    }

    for hz in [30, 60, 180] {
        for animal in [Animal.cat, .fox, .dog, .bear, .bunny] {
            let a = Animator()
            a.species = animal; a.gait = 2.7; a.play(.run)
            var flights = 0, flying = false, lag = false
            var low: Float = 0, high: Float = 0
            for _ in 0..<(2 * hz) {
                a.step(1 / Float(hz))
                let p = a.pose
                let up = min(p.fl.z, p.fr.z, p.hl.z, p.hr.z) > 7
                if up && !flying { flights += 1 }
                flying = up
                if abs(p.earSwing - p.earBack) > 0.08 { lag = true }
                low = min(low, p.chest.y); high = max(high, p.chest.y)
            }
            if animal == .bear {
                check(flights == 0 && low < -2 && high > 2, "bear shifts weight while grounded at \(hz) Hz")
            } else {
                check(flights >= 4 && (animal != .dog || lag), "\(animal) gallop or bound at \(hz) Hz")
            }
        }
    }
}

private func checkBipedRig(_ style: Style, _ check: (Bool, String) -> Void) {
    let a = Animator()
    a.species = style.animal
    a.heading = -.pi / 2
    func hasLimbs(_ f: RigFrame) -> Bool {
        f.bones.count >= 4 && f.bones.prefix(4).allSatisfy { $0.count >= 2 }
    }
    let standing = rigFrame(a, style)
    guard hasLimbs(standing) else { check(false, "\(style.name) exposes four limb guides"); return }
    let left = standing.paw(.leftPaw), right = standing.paw(.rightPaw)
    check(style.animal.bodyPlan == .biped && Style.builtins.contains(style) &&
          standing.head.y > standing.chest.y && standing.chest.y > standing.hip.y &&
          min(left.y, right.y) > standing.hindFeet.y && abs(left.x - right.x) > 10,
          "\(style.name) stands upright with separate hand anchors above the feet")
    if style.animal == .eous {
        check(standing.tailEnd == nil && standing.leftEar != nil && standing.rightEar != nil &&
              abs(standing.earTip(true).x - standing.earTip(false).x) > 6 &&
              min(standing.earTip(true).y, standing.earTip(false).y) > standing.head.y,
              "Eous has two ear anchors above its display and no tail")
        // A custom Pip may carry its boot size into the editor. Eous has a
        // single tapered leg on each side, with no separate boot to enlarge.
        func legRadii(_ frame: RigFrame) -> [Float] {
            frame.prims.filter { $0.info.x == Part.paw.rawValue }.map { $0.b.w }
        }
        var resized = style
        resized.proportions.pawSize = 1.5
        let boots = rigFrame(a, resized), feet = legRadii(standing)
        resized.proportions.thickness = 1.4
        let thicker = legRadii(rigFrame(a, resized))
        check(feet.count == 2 && legRadii(boots) == feet && boots.bones == standing.bones &&
              thicker.count == 2 && zip(thicker, feet).allSatisfy { $0 > $1 },
              "Eous legs respond to thickness and ignore boot size")
        let tap = Animator()
        tap.species = .eous
        tap.play(.bothPaws)
        let aligned = (0..<8).allSatisfy { i in
            tap.heading = Float(i) * .pi / 4
            tap.seek(0.16)
            let midpoint = rigFrame(tap, style).paw(.bothPaws) - originU
            return simd_distance(midpoint, tap.strategy.pointerOffset(tap.heading)) < 0.1
        }
        check(aligned, "Eous reaches the pointer at every heading with its lower camera")
        tap.play(.meow)
        tap.seek(0.08)
        let folded = rigFrame(tap, style)
        tap.seek(0.43)
        let jump = rigFrame(tap, style)
        check(jump.earTop.y - jump.head.y > folded.earTop.y - folded.head.y + 10 &&
              jump.hindFeet.y > folded.hindFeet.y + 8,
              "Eous folds its ears before a greeting and springs up off both feet")
    }
    var tall = style
    tall.proportions.length = 1.3
    let raised = rigFrame(a, tall)
    let minRise: Float = style.animal == .eous ? 2 : 3
    let planted = hasLimbs(raised) && (2...3).allSatisfy { raised.bones[$0].last == standing.bones[$0].last }
    check(raised.chest.y > standing.chest.y + minRise && planted,
          "\(style.name)'s leg length adjusts standing height while keeping both feet planted")
    a.play(.sit)
    a.seek(1)
    check(rigFrame(a, tall).hip == rigFrame(a, style).hip,
          "\(style.name) folds the extra leg length away while seated")

    // Exercise transitions through the same springs as the desktop at different
    // headings. The effects layer reads these anchors even without a tail.
    for act in Act.allCases {
        a.play(act)
        var stable = true
        for i in 0..<60 {
            a.heading = Float(i) * .pi / 30
            a.step(1 / 60)
            let f = rigFrame(a, style)
            guard hasLimbs(f) else { stable = false; break }
            let anchors = [f.head, f.chest, f.hip, f.earTop, f.mouth, f.hindFeet,
                           f.paw(.leftPaw), f.paw(.rightPaw), f.paw(.bothPaws)]
            let visible = anchors.allSatisfy {
                (0...canvasW).contains($0.x) && (0...canvasH).contains($0.y)
            }
            if !visible || !validGeometry(f) { stable = false; break }
        }
        check(stable, "\(style.name) keeps its joints and effect anchors on canvas during \(act)")
    }
    for act in [Act.walk, .run] {
        a.play(act)
        a.gait = act == .walk ? 1.5 : 2.7
        a.seek(0)
        var leftUp = false, rightUp = false
        for _ in 0..<60 {
            a.step(1 / 60)
            let lift = a.pose.hl.z - a.pose.hr.z
            if lift > 1 { leftUp = true }
            if lift < -1 { rightUp = true }
        }
        check(leftUp && rightUp, "\(style.name) alternates its feet during \(act)")
    }
}

private func validGeometry(_ f: RigFrame) -> Bool {
    func finite(_ p: SIMD4<Float>) -> Bool { p.x.isFinite && p.y.isFinite && p.z.isFinite && p.w.isFinite }
    if f.u.p3.w == RigMaterial.eous.rawValue {
        // The shader inverts the scaled rotation in zw at every section.
        guard f.spine.count == 9, f.spine.allSatisfy({ finite($0) && hypot($0.z, $0.w) > 0.5 }) else { return false }
    }
    guard (1...RigBounds.capacity).contains(f.prims.count),
          f.bones.allSatisfy({ path in path.allSatisfy { $0.x.isFinite && $0.y.isFinite } }) else { return false }
    return f.prims.allSatisfy { p in
        p.a.w > 0 && p.b.w > 0 && [p.a, p.b, p.up, p.sh, p.info].allSatisfy(finite)
    }
}

private func checkEousJoints(_ check: (Bool, String) -> Void) {
    let a = Animator()
    a.species = .eous
    a.heading = -0.45
    let samples: [(Act, Float)] = [(.idle, 0), (.bothPaws, 0.16), (.meow, 0.08), (.meow, 0.43),
                                    (.run, 0.12), (.run, 0.37), (.sleep, 1), (.stretch, 0.6)]
    var frames = samples.map { act, time in
        a.play(act); a.seek(time)
        return rigFrame(a, .eous)
    }
    a.play(.run)
    for i in 0..<12 {
        a.heading -= 0.13
        a.step(1 / 60)
        if i % 3 == 0 { frames.append(rigFrame(a, .eous)) }
    }
    // Two arms, two legs, spine, ears, scarf ends, shoulder and hip bridges.
    let minimum = [8, 8, 4, 4, 9, 10, 10, 5, 5, 3, 3]
    let complete = frames.allSatisfy { f in
        f.spine.count == 9 && f.bones.count >= minimum.count && zip(f.bones, minimum).allSatisfy { $0.count >= $1 }
    }
    check(complete, "Eous exposes a joint chain for each limb, spine, ear and scarf end")
    guard complete else { return }
    let attached = frames.allSatisfy { f in
        let b = f.bones
        return b[4].first == f.hip && b[4][4] == f.chest && b[10][1] == f.hip &&
               b[9].first == b[0].first && b[9].last == b[1].first &&
               b[10].first == b[2].first && b[10].last == b[3].first &&
               b[5].first == b[4][7] && b[6].first == b[4][7] &&
               b[5].last == f.leftEar && b[6].last == f.rightEar && b[7].first == b[8].first
    }
    check(attached, "Eous shoulders, hips, ear tips and scarf knot stay attached")
    // The Studio guides must trace real geometry, including the contact end
    // of each hand and foot. The first ear link runs inside the hood.
    let matched = frames.allSatisfy { f in
        for i in [0, 1, 2, 3, 5, 6, 7, 8] {
            let path = f.bones[i]
            for j in (i == 5 || i == 6 ? 1 : 0)..<(path.count - 1) {
                let part: Part
                switch i {
                case 0, 1: part = j == 0 ? .foreleg : .forelow
                case 2, 3: part = j == path.count - 2 ? .paw : .hindleg
                case 5, 6: part = .ear
                default: part = .ribbon
                }
                guard f.prims.contains(where: { p in
                    p.info.x == part.rawValue && V2(p.a.x, p.a.y) == path[j] && V2(p.b.x, p.b.y) == path[j + 1]
                }) else { return false }
            }
        }
        return true
    }
    check(matched, "Eous articulated paths match the rendered segments through a tap, stride and jump")

    // Measure how far a joint bows out of its end-to-end chord. Merely
    // subdividing a straight link cannot make it pass this check.
    let groups = [("arms", 0...1), ("legs", 2...3), ("spine", 4...4), ("ears", 5...6), ("scarf ends", 7...8)]
    for (name, indices) in groups {
        let flexes = indices.allSatisfy { index in
            let bends = frames.map { f -> Float in
                let path = f.bones[index].dropFirst((5...6).contains(index) ? 1 : 0)
                let start = path.first!, chord = path.last! - start
                let normal = V2(-chord.y, chord.x) / max(0.01, simd_length(chord))
                return path.map { abs(simd_dot($0 - start, normal)) }.max() ?? 0
            }
            let peak = bends.max() ?? 0
            return peak > 0.7 && peak - (bends.min() ?? 0) > 0.25
        }
        check(flexes, "Eous shows variable curvature in the \(name) between poses")
    }
    checkEousInertia(check)

    var small = Style.eous, large = Style.eous
    small.chub = 0.8; small.head = 0.8; small.ears = 0.5
    small.proportions.length = 0.75; small.proportions.thickness = 0.7
    large.chub = 1.35; large.head = 1.25; large.ears = 1.5
    large.proportions.length = 1.3; large.proportions.thickness = 1.4
    a.play(.idle)
    a.heading = -.pi / 2
    a.seek(0)
    let hanging = [small, Style.eous, large].allSatisfy { style in
        let f = rigFrame(a, style)
        return f.bones.count >= 2 && f.bones.prefix(2).allSatisfy { arm in
            guard arm.count >= 4 else { return false }
            let spread = arm.map { abs($0.x - f.hip.x) }
            let end = arm.count - 1
            let descends = zip(arm, arm.dropFirst()).allSatisfy { $0.y > $1.y }
            let opens = zip(spread, spread.dropFirst()).allSatisfy { $0 < $1 }
            return descends && opens && abs(arm[end].y - f.hip.y) < 3 &&
                spread[end] - spread[end - 2] > 2 * (spread[2] - spread[0])
        }
    }
    check(hanging, "Eous arms hang to the hem and flare out more at the tips than at the shoulders")
    a.play(.bothPaws)
    let aligned = (0..<8).allSatisfy { i in
        a.heading = Float(i) * .pi / 4
        a.seek(0.16)
        let target = originU + a.strategy.pointerOffset(a.heading)
        return [small, large].allSatisfy { simd_distance(rigFrame(a, $0).paw(.bothPaws), target) < 0.5 }
    }
    check(aligned, "Eous still taps within half a unit of the pointer at both size limits")
    for act in Act.allCases {
        a.play(act)
        let valid = (0..<12).allSatisfy { i in
            a.heading = Float(i) * .pi / 6
            a.seek(Float(i) / 12 * (act.duration ?? 1.5))
            return validGeometry(rigFrame(a, small)) && validGeometry(rigFrame(a, large))
        }
        check(valid, "Eous at both size limits stays finite and fits the renderer during \(act)")
    }
}

private func checkEousInertia(_ check: (Bool, String) -> Void) {
    // Both headings produce the same idle gaze. The only difference after
    // the turn is the history of the secondary motion.
    let turn = Animator(), steady = Animator()
    for a in [turn, steady] {
        a.species = .eous
        a.heading = a === turn ? 0.35 : -0.95
        a.seek(0)
        a.step(1 / 60)
    }
    turn.heading = steady.heading
    var earLag: Float = 0, scarfLag: Float = 0, gap: Float = 0
    for step in 0..<96 {
        turn.step(1 / 60); steady.step(1 / 60)
        let f = rigFrame(turn, .eous), g = rigFrame(steady, .eous)
        if step == 3 {
            let again = rigFrame(turn, .eous)
            check(f.bones == again.bones && f.spine == again.spine && f.prims.count == again.prims.count &&
                  zip(f.prims, again.prims).allSatisfy { $0.a == $1.a && $0.b == $1.b && $0.up == $1.up },
                  "redrawing Eous during a turn does not advance the joints")
        }
        gap = 0
        for i in 5...8 {
            guard f.bones.count > i, g.bones.count > i, let p = f.bones[i].last, let q = g.bones[i].last else {
                check(false, "Eous keeps its ear and scarf joints during turns")
                return
            }
            let d = simd_distance(p, q)
            gap = max(gap, d)
            if i < 7 { earLag = max(earLag, d) } else { scarfLag = max(scarfLag, d) }
        }
    }
    check(earLag > 1 && scarfLag > 1 && gap < 0.01, "Eous ears and scarf trail a turn and then settle")
    turn.heading = 0.35; turn.step(1 / 60)
    turn.heading = steady.heading
    turn.seek(0.2); steady.seek(0.2)
    check(rigFrame(turn, .eous).bones == rigFrame(steady, .eous).bones, "seeking clears Eous joint inertia")
}

private func checkHeroRig(_ style: Style, _ check: (Bool, String) -> Void) {
    let a = Animator()
    a.species = style.animal
    a.heading = -0.72
    a.play(.run)
    a.seek(0.18)
    let frame = rigFrame(a, style), strips = frame.prims.filter { $0.info.x == Part.acc.rawValue }
    let path = frame.cape ?? []
    let attached = zip(path, path.dropFirst()).allSatisfy { start, end in
        strips.contains { V2($0.a.x, $0.a.y) == start && V2($0.b.x, $0.b.y) == end }
    }
    check(path.count == 6 && strips.count == 35 && attached, "\(style.id) cape follows the collar and hem")
    for _ in 0..<2 { a.heading += 0.3; a.step(1 / 60) }
    let turn = rigFrame(a, style)
    check(a.cape.bend.x > 0.1 && turn.bones == rigFrame(a, style).bones && turn.hem == rigFrame(a, style).hem,
          "\(style.id) motion reacts to turns and stays still during redraws")
    a.seek(0.18)
    check(a.cape.bend == .zero, "\(style.id) seeking resets cape inertia")
    var plain = style
    plain.power = .none
    var matched = true
    for act in Act.allCases {
        a.play(act)
        a.seek(0.19)
        let normal = rigFrame(a, plain), hero = rigFrame(a, style)
        let same = hero.bones.prefix(4).elementsEqual(normal.bones.prefix(4))
        if same != (act != .bothPaws) || hero.prims.count > 100 { matched = false }
    }
    check(matched, "\(style.id) layers its gesture over the two-paw strike only")
}
