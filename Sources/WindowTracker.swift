import AppKit

/// Geometry only. A stationary pause preserves an established grip, while
/// resizing or losing a window requires a new pair of same-size samples.
struct WindowMotion {
    private var previous: WindowSample?
    private var translating = false

    mutating func update(_ sample: WindowSample?) -> WindowSample? {
        defer { previous = sample }
        guard let current = sample, let before = previous,
              current.id == before.id, !current.frame.isEmpty,
              current.frame.size == before.frame.size else {
            translating = false
            return nil
        }
        if before.frame.origin != current.frame.origin { translating = true }
        return translating ? current : nil
    }

    /// Window Server uses the upper-left of the primary screen. AppKit uses
    /// its lower-left. Both are logical points, including across Retina screens.
    static func screenFrame(_ bounds: CGRect, primaryTop: CGFloat) -> CGRect {
        CGRect(x: bounds.minX, y: primaryTop - bounds.maxY, width: bounds.width, height: bounds.height)
    }
}

/// Select one ordinary, visible window under the initial press. No window
/// contents, titles, accessibility calls or synthetic input are needed.
final class WindowTracker {
    private var press: UInt32?
    private var target: CGWindowID?
    private var pressedAt: CGPoint?
    private var motion = WindowMotion()
    private let ownPID = ProcessInfo.processInfo.processIdentifier

    func sample(held: Bool) -> WindowSample? {
        guard held, let top = NSScreen.screens.first?.frame.maxY else {
            press = nil
            target = nil
            pressedAt = nil
            motion = WindowMotion()
            return nil
        }
        let count = CGEventSource.counterForEventType(.combinedSessionState, eventType: .leftMouseDown)
        if press != count {
            press = count
            motion = WindowMotion()
            target = nil
            let p = NSEvent.mouseLocation
            pressedAt = p
            let options: CGWindowListOption = [.optionOnScreenOnly, .excludeDesktopElements]
            guard let windows = CGWindowListCopyWindowInfo(options, kCGNullWindowID) as? [[String: Any]] else { return nil }
            for info in windows {
                guard let w = read(info, top), w.frame.contains(p) else { continue }
                // An own window under the press also blocks the window behind it.
                guard info[kCGWindowOwnerPID as String] as? Int32 != ownPID else { return nil }
                target = w.id
                return motion.update(w)
            }
            return nil
        }
        guard let target else { return nil }
        // A held click can last for seconds. Wait for real mouse motion
        // before querying geometry again or reacting to an app's own layout.
        if let pressedAt {
            guard NSEvent.mouseLocation != pressedAt else { return nil }
            self.pressedAt = nil
        }
        // A dragged window is normally frontmost. Avoid listing the entire
        // desktop on each frame and never switch targets during a drag.
        let options: CGWindowListOption = [.optionOnScreenAboveWindow, .optionIncludingWindow, .excludeDesktopElements]
        let windows = CGWindowListCopyWindowInfo(options, target) as? [[String: Any]]
        let info = windows?.first { $0[kCGWindowNumber as String] as? CGWindowID == target }
        return motion.update(info.flatMap { read($0, top) })
    }

    private func read(_ info: [String: Any], _ primaryTop: CGFloat) -> WindowSample? {
        guard info[kCGWindowLayer as String] as? Int == 0,
              info[kCGWindowIsOnscreen as String] as? Bool != false,
              let alpha = info[kCGWindowAlpha as String] as? Double, alpha > 0,
              let id = info[kCGWindowNumber as String] as? CGWindowID,
              let bounds = info[kCGWindowBounds as String] as? [String: Any],
              let frame = CGRect(dictionaryRepresentation: bounds as CFDictionary),
              !frame.isEmpty, !frame.isInfinite else { return nil }
        return WindowSample(id: id, frame: WindowMotion.screenFrame(frame, primaryTop: primaryTop))
    }
}
