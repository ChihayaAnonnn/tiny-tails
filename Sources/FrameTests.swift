import Foundation

func frameTests(_ check: (Bool, String) -> Void) {
    for fps in FrameClock.limits {
        let clock = FrameClock()
        let draws = (0..<1000).filter { clock.due(Double($0) / 1000, fps) }
        check(draws.count == fps, "desktop pacing at \(fps) FPS")
    }
    let clock = FrameClock(), anim = Animator()
    check(!clock.due(1, 0) && clock.due(1.001, 60), "wake draws immediately")
    check(clock.due(4, 60) && !clock.due(4.001, 60), "no catch-up burst after stall")
    check(clock.due(4.002, 30) && clock.due(4.003, 120), "new frame rate applies immediately")
    check(FrameClock.rate(anim, quiet: true, fading: false, limit: 144) == 15 &&
          FrameClock.rate(anim, quiet: false, fading: false, limit: 144) == 144, "input wakes a resting pet")
    anim.play(.sleep); anim.seek(4)
    check(FrameClock.rate(anim, quiet: true, fading: false, limit: 30) == 5 &&
          FrameClock.rate(anim, quiet: true, fading: true, limit: 30) == 30, "sleep and fade rates")
    func frames(_ hz: Int, _ limit: Int, _ active: Bool, _ act: Act) -> Int {
        let p = FrameClock()
        return (0..<hz).filter { p.previewDue(Double($0) / Double(hz), foreground: active, move: act, limit: limit) }.count
    }
    check(frames(165, 0, true, .idle) == 165 && frames(144, 120, true, .run) == 120 &&
          frames(60, 144, true, .walk) == 60, "preview follows display up to the requested limit")
    check(frames(144, 0, false, .run) == 60 && frames(144, 144, false, .idle) == 30 &&
          frames(144, 30, false, .walk) == 30, "background preview preserves lower limits")

    let style = Style.builtins[0], frame = rigFrame(Animator(), style)
    var cache = FrameCache()
    func hit(_ x: Float) -> Bool {
        var shifted = frame
        shifted.u.headC.x += x
        return cache.reuse(shifted, style, scale: 1)
    }
    check(!hit(0) && hit(0) && hit(0.12) && !hit(0.24), "small movements accumulate against the last drawn pose")
    var blink = frame
    blink.u.p1.w = 0
    check(!hit(0) && !cache.reuse(blink, style, scale: 1) && !hit(0), "blinking invalidates the cached face")
    check(!cache.reuse(frame, style, scale: 2) && !cache.reuse(frame, Style.builtins[1], scale: 2),
          "display scale and style changes invalidate the cache")

    check(MemoryLayout<BoundedPrim>.stride == 112 && MemoryLayout<Uniforms>.stride == 272,
          "Metal and Swift agree on primitive and uniform layouts")
    let box = RigBounds(frame, width: 480, height: 440, scale: 2)
    check(box.width > 0 && box.width < 480 && box.height > 0 && box.height < 440 &&
          [box.x, box.y, box.width, box.height].allSatisfy { $0 % 2 == 0 }, "scissor preserves complete derivative quads")
    let outside = RigBounds(frame, width: 240, height: 220, scale: 1, offset: V2(400, 0))
    check(outside.width == 0, "cropping away the pet leaves a clear surface")
    let covers = box.prims.allSatisfy { p in
        min(-p.box.x, -p.footprint.x) * 2 >= Float(box.x) &&
        max(p.box.z, p.footprint.z) * 2 <= Float(box.x + box.width) &&
        440 - max(p.box.w, p.footprint.w / 2.1) * 2 >= Float(box.y) &&
        440 + max(p.box.y, p.footprint.y / 2.1) * 2 <= Float(box.y + box.height)
    }
    check(covers, "scissor contains projected capsules and ground shadow")

    for hero in Style.builtins where hero.power != .none {
        let a = Animator(), powers = Powers(), feet = CGPoint(x: 126, y: 82)
        a.species = hero.animal; a.held = true
        for act in [Act.leftPaw, .rightPaw, .bothPaws] {
            a.play(act); a.seek(0); powers.clear()
            var impacts = 0, anchored = false
            for i in 0..<102 {
                a.step(1 / 60)
                guard let impact = powers.step(1 / 60, style: hero, feet: feet, k: 0.75, anim: a, cue: i == 0 ? act : nil) else { continue }
                impacts += 1
                let paw = (impact.paw(act) - originU) * 0.75 + V2(126, 82)
                if let spark = powers.sparks(hero, k: 0.75).first {
                    anchored = a.t >= 0.13 && abs(spark.ab.x - paw.x) < 0.001 && abs(spark.ab.y - paw.y) < 0.001
                }
            }
            check(impacts == 1 && anchored && powers.empty, "\(hero.id) emits once on contact with \(act.rawValue)")
        }
    }
}
