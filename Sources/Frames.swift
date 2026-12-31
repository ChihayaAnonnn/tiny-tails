import Combine
import Foundation
import QuartzCore
import simd

/// Display links still drive input and physics. Only the drawing deadline changes.
final class FrameClock {
    static let limits = [30, 60, 75, 90, 120, 144, 165, 180, 240]
    static let defaultDesktop = 60, followDisplay = 0
    private var next = 0.0, rate = 0

    static func rate(_ a: Animator, quiet: Bool, fading: Bool, limit: Int) -> Int {
        guard quiet, !fading, a.toyShow <= 0.02 else { return limit }
        if a.act == .sleep && a.t > 2 { return 5 }
        if a.act == .idle || a.act == .sit && a.t > 0.6 { return 15 }
        return limit
    }

    func previewDue(_ now: Double, foreground: Bool, move: Act, limit: Int) -> Bool {
        if !foreground {
            let cap = move == .idle || move == .sit ? 30 : 60
            return due(now, limit == Self.followDisplay ? cap : min(cap, limit))
        }
        if limit == Self.followDisplay { rate = 0; return true }
        return due(now, limit)
    }

    func due(_ now: Double, _ fps: Int) -> Bool {
        guard fps > 0 else { rate = 0; return false }
        if rate != fps { rate = fps; next = now }
        guard now + 0.000001 >= next else { return false }
        // Preserve fractional deadlines (e.g. 120 on 144 Hz), but drop missed frames.
        let period = 1 / Double(fps)
        next = (now - next >= period ? now : next) + period
        return true
    }
}

/// Observed by the menu only. Publishing every display callback would invalidate Studio.
final class FrameStats: ObservableObject {
    @Published private(set) var summary = ""
    private var since: Double?
    private var count = 0, elapsed = 0.0

    func reset() {
        since = nil; count = 0; elapsed = 0; summary = ""
    }

    func record(_ start: Double) {
        count += 1
        elapsed += CACurrentMediaTime() - start
    }

    func update(_ now: Double) {
        guard let start = since, now >= start else { since = now; return }
        let seconds = now - start
        guard seconds >= 2 else { return }
        summary = String(format: "%.1f FPS   ·   %.2f ms", Double(count) / seconds, elapsed * 1000 / Double(max(1, count)))
        since = now; count = 0; elapsed = 0
    }
}

/// Compare against the last submitted frame so that small movements accumulate.
struct FrameCache {
    private var last: RigFrame?, style: Style?, scale: Float = 0

    mutating func clear() { last = nil }

    mutating func reuse(_ frame: RigFrame, _ s: Style, scale: Float) -> Bool {
        if let last, style == s, self.scale == scale, scale > 0, Self.matches(frame, last, 0.2 / scale) { return true }
        last = frame; style = s; self.scale = scale
        return false
    }

    private static func matches(_ f: RigFrame, _ g: RigFrame, _ d: Float) -> Bool {
        func near(_ a: SIMD4<Float>, _ b: SIMD4<Float>, _ delta: Float) -> Bool {
            simd_abs(a - b).max() <= delta
        }
        let u = f.u, v = g.u
        guard f.prims.count == g.prims.count, f.spine == g.spine, u.p1.z != 3, u.p3 == v.p3,
              near(u.headC, v.headC, d), near(u.headF, v.headF, 0.001),
              near(u.headL, v.headL, 0.001), near(u.headU, v.headU, 0.001),
              near(u.p1, v.p1, 0.001), near(u.p2, v.p2, 0.001) else { return false }
        for (p, q) in zip(f.prims, g.prims) {
            guard near(p.a, q.a, d), near(p.b, q.b, d), near(p.sh, q.sh, d),
                  near(p.up, q.up, 0.005), p.info == q.info else { return false }
        }
        return true
    }
}
