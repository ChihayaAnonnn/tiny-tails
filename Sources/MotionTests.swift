import Foundation

/// Deterministic drag input exercises the same contact solver as the desktop,
/// without requesting events or moving any real window.
func motionTests(_ check: (Bool, String) -> Void) {
    let area = CGRect(x: 0, y: 0, width: 1600, height: 960)
    let rect = CGRect(x: -960, y: -90, width: 600, height: 540)
    let base = WindowMotion.screenFrame(rect, primaryTop: 1080)
    check(base == CGRect(x: -960, y: 630, width: 600, height: 540), "window bounds on a negative display")
    var motion = WindowMotion()
    let start = WindowSample(id: 1, frame: base)
    let moved = WindowSample(id: 1, frame: base.offsetBy(dx: 15, dy: -10))
    let resized = WindowSample(id: 1, frame: moved.frame.insetBy(dx: 1, dy: 1))
    check(motion.update(start) == nil && motion.update(start) == nil, "stationary clicks do not trigger a drag")
    check(motion.update(moved) != nil && motion.update(moved) != nil, "pausing a drag preserves contact")
    check(motion.update(resized) == nil && motion.update(resized) == nil, "resizing cancels contact")
    check(motion.update(nil) == nil && motion.update(start) == nil, "a new drag needs fresh movement")

    guard let cat = RigRegistry.forSpecies(.cat).window else { check(false, "cat can grip"); return }
    let square = CGRect(x: 500, y: 280, width: 400, height: 400)
    let corner = CGPoint(x: 540, y: 630)
    let vertical = WindowAnchor.choose(square, area, corner, 1, cat, drift: CGPoint(x: 0, y: 100))
    let horizontal = WindowAnchor.choose(square, area, corner, 1, cat, drift: CGPoint(x: 100, y: 0))
    check(vertical?.edge == .top && horizontal?.edge == .left, "drag intent breaks a tie at a corner")
    check(WindowAnchor.choose(area, area, corner, 1, cat) == nil, "no room outside a full-screen window")
    let wide = CGRect(x: 30, y: 400, width: 1550, height: 26)
    check(WindowAnchor.choose(wide, area, CGPoint(x: 450, y: 410), 1, cat)?.edge == .top &&
          WindowAnchor.choose(wide, area, CGPoint(x: 450, y: 292), 1, cat)?.edge == .bottom,
          "short windows still have accessible top and bottom edges")

    for animal in Animal.allCases where animal.bodyPlan == .quadruped {
        for hz in [30, 60, 180] {
            guard var style = Style.builtins.first(where: { $0.animal == animal && ($0.power != .none) == (hz == 60) }) else {
                check(false, "missing test style for \(animal)")
                continue
            }
            style.outlineWidth = hz == 30 ? 0.6 : 1.4
            for edge in WindowEdge.allCases { replayDrag(style, edge, hz, area, check) }
            if hz == 60 {
                for proportions in [LimbProportions(length: 0.75, thickness: 1.4, pawSize: 1.5),
                                    LimbProportions(length: 1.3, thickness: 0.7, pawSize: 0.75)] {
                    style.proportions = proportions
                    for edge in WindowEdge.allCases { replayDrag(style, edge, hz, area, check) }
                }
            }
        }
    }

    let pet = AutonomousController(start: CGPoint(x: 378, y: 220))
    let still = WindowSample(id: 2, frame: CGRect(x: 500, y: 220, width: 450, height: 340))
    for _ in 0..<60 { pet.step(1 / 60, still, area) }
    pet.step(1 / 60, nil, area)
    pet.step(1 / 60, still, area)
    let fresh = pet.anim.brace == nil
    for _ in 0..<17 { pet.step(1 / 60, still, area) }
    check(fresh && pet.anim.brace?.grip == 1, "can regrip the same window during release")
    let before = pet.pos
    pet.step(1 / 60, WindowSample(id: 2, frame: still.frame.offsetBy(dx: 380, dy: 0)), area)
    check(pet.anim.brace == nil && abs(pet.pos.x - before.x) < 20, "a snapped window does not teleport the pet")
    for style in Style.builtins where style.power != .none {
        pet.anim.species = style.animal
        pet.step(1 / 60, still, area)
        let reset = pet.anim.brace == nil
        for _ in 0..<60 { pet.step(1 / 60, still, area) }
        let frame = buildRig(pet.anim, style: style)
        check(reset && pet.anim.brace?.grip == 1 && frame.cape != nil && frame.prims.count <= 100,
              "switches to \(style.id) and regrips with the new rig")
    }
    // Change body type while the cat is still gripping. A window crossing the
    // robot must neither pull it out of idle nor stop its next autonomous walk.
    for style in [Style.pip, .eous] {
        let robot = AutonomousController(start: CGPoint(x: 378, y: 220))
        for _ in 0..<60 { robot.step(1 / 60, still, area) }
        let releasedAt = robot.pos, wasHolding = robot.anim.brace?.grip == 1
        robot.anim.species = style.animal
        var free = wasHolding && !robot.anim.strategy.canBrace && robot.anim.brace == nil
        var travelled = false
        for i in 0..<360 {
            let window = WindowSample(id: still.id, frame: still.frame.offsetBy(dx: CGFloat(-i), dy: 0))
            robot.step(1 / 60, window, area)
            if robot.anim.brace != nil || !area.contains(robot.pos) || (i < 120 && robot.pos != releasedAt) { free = false }
            if robot.anim.act == .walk && hypot(robot.pos.x - releasedAt.x, robot.pos.y - releasedAt.y) > 30 { travelled = true }
        }
        check(free && travelled, "\(style.name) releases a held window immediately and roams past moving windows")
    }

    pet.anim.species = .picture
    var walked = false
    for _ in 0..<360 {
        pet.step(1 / 60, still, area)
        if pet.anim.act == .walk { walked = true }
    }
    check(walked && pet.anim.brace == nil, "stickers roam without gripping windows")

    let traveller = AutonomousController(start: CGPoint(x: 800, y: 430))
    for i in 0..<120 {
        let w = wide.offsetBy(dx: CGFloat(max(0, i - 59)), dy: 0)
        traveller.step(1 / 60, WindowSample(id: 3, frame: w), area)
    }
    let top = traveller.anim.brace
    check(top?.edge == .top && top?.grip == 1 && top?.load == 0 && traveller.pos.x > 855,
          "sliding along a sill adds no vertical load")
    for i in 1...145 {
        let w = wide.offsetBy(dx: 60, dy: CGFloat(3 * i))
        traveller.step(1 / 60, WindowSample(id: 3, frame: w), area)
    }
    check(traveller.anim.brace == nil && area.contains(traveller.pos), "lets go before the ears leave the screen")

    for edge in [WindowEdge.left, .top, .bottom] {
        let preview = WindowPreview(style: Style.builtins[0], edge: edge)
        var contacts = 0, attached = false
        for _ in 0..<540 {
            preview.step(1 / 60, outline: 1)
            let pose = preview.pet.anim.brace
            let holding = pose?.edge == edge && pose?.grip == 1
            if holding && !attached { contacts += 1 }
            attached = holding
        }
        check(contacts == 2 && !attached, "Studio loops a grip and release on the \(edge) edge")
    }
}

private func replayDrag(_ style: Style, _ edge: WindowEdge, _ hz: Int, _ area: CGRect,
                        _ check: (Bool, String) -> Void) {
    let inward = edge.inward, dt = 1 / Double(hz)
    let k: CGFloat = edge == .left || edge == .top ? 0.72 : 1.25
    let start = edge.vertical ? CGPoint(x: 800, y: edge == .top ? 735 : 150) : CGPoint(x: 800 - inward * 440, y: 220)
    let pet = AutonomousController(start: start)
    pet.size = k
    pet.outlineWidth = CGFloat(style.outlineWidth)
    pet.anim.species = style.animal
    guard let profile = pet.anim.strategy.window else { check(false, "\(style.id) missing grip profile"); return }

    var held = 0, planted = 0, stable = true, push = false, pull = false
    var worst: CGFloat = 0, slide: Float = 0, impact: Float = 0, previousFoot: Float?
    for i in 0..<(3 * hz) {
        let t = CGFloat(i) / CGFloat(hz)
        let w: CGRect
        if edge.vertical {
            let y = 330 + inward * (min(t, 1.4) - max(0, t - 1.7)) * 132 * k
            w = CGRect(x: 520 + 30 * k * t, y: y, width: 550, height: 290)
        } else {
            let x = 800 + inward * (min(t, 1.5) - max(0, t - 1.75)) * 128 * k
            w = CGRect(x: x - 180, y: 200 + 18 * t, width: 360, height: 400)
        }
        pet.step(dt, WindowSample(id: 1, frame: w), area)
        guard let p = pet.anim.brace, p.grip >= 0.999 else { continue }
        held += 1
        let frame = buildRig(pet.anim, style: style)
        let paws = frame.prims.lazy.filter { $0.info.x == Part.paw.rawValue }.prefix(2)
        let expected: Act = edge.vertical ? .drag : .walk
        if p.edge != edge || pet.anim.act != expected || paws.count != 2 || frame.prims.count > 100 { stable = false }

        // Test the painted rim, including the selected outline, on both paws.
        let offset: CGFloat
        switch edge {
        case .left: offset = w.minX - pet.pos.x
        case .right: offset = w.maxX - pet.pos.x
        case .top: offset = w.maxY - pet.pos.y
        case .bottom: offset = w.minY - pet.pos.y
        }
        for paw in paws {
            func extent(_ v: SIMD4<Float>) -> CGFloat {
                let point = edge.vertical ? v.y - originU.y : v.x - originU.x
                return CGFloat(point) * inward + CGFloat(v.w + frame.u.p1.y)
            }
            let extremity = max(extent(paw.a), extent(paw.b))
            worst = max(worst, abs(offset * inward / k - extremity))
        }
        if !edge.vertical {
            let support = pet.anim.phase > 0.03 && pet.anim.phase < profile.stance - 0.03 && t > 0.9 && t < 1.45
            let leg = frame.bones[2]
            let foot = leg[leg.count - (style.animal == .bunny ? 2 : 1)].x + Float(pet.pos.x / k)
            if support, let previousFoot {
                planted += 1
                slide = max(slide, abs(foot - previousFoot))
            }
            previousFoot = support ? foot : nil
        }
        if t > 1.1 && t < 1.4 && p.load > 0.5 { push = true }
        if t > 2.5 && p.load < -0.5 && (edge.vertical || pet.anim.gait < 0) { pull = true }
        if t >= 1.4 && t < 1.7 { impact = max(impact, p.impact) }
    }
    let label = "\(style.id) \(edge) at \(hz) Hz, paw size \(style.proportions.pawSize)"
    check(stable && held > 2 * hz && worst < 0.05, "both paws on the moving edge \(label) (gap \(worst))")
    if !edge.vertical { check(planted > 1 && slide < 0.28, "hind foot stays planted \(label) (slip \(slide))") }
    check(push && pull && impact > 0.04, "brakes and reverses on the same edge \(label)")
    for _ in 0..<hz { pet.step(dt, nil, area) }
    let pose = pet.anim.pose
    check(pet.anim.brace == nil && pet.anim.act == .idle && pose.fl.z < 7 && pose.fr.z < 7 &&
          abs(pose.rollY) < 0.01, "releases and lowers both paws \(label)")
}
