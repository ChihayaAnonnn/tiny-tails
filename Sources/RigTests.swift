import Foundation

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
    for var style in Style.builtins where style.animal != .picture && style.power == .none {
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

    for style in Style.builtins where style.animal != .picture {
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
