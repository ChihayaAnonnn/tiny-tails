import AppKit
import CoreAudio
import QuartzCore

/// Hides the real arrow system-wide. A background app needs this window-server property for the hide to stick.
enum SystemPointer {
    private typealias Conn = @convention(c) () -> Int32
    private typealias SetProp = @convention(c) (Int32, Int32, CFString, CFTypeRef) -> Int32
    private static var hidden = 0
    private static let ready: Bool = {
        let h = dlopen(nil, RTLD_NOW)
        guard let a = dlsym(h, "_CGSDefaultConnection") ?? dlsym(h, "CGSMainConnectionID"), let b = dlsym(h, "CGSSetConnectionProperty") else { return false }
        let c = unsafeBitCast(a, to: Conn.self)()
        return unsafeBitCast(b, to: SetProp.self)(c, c, "SetsCursorInBackground" as CFString, kCFBooleanTrue) == 0
    }()
    private static let isVisible: (@convention(c) () -> UInt32)? = dlsym(dlopen(nil, RTLD_NOW), "CGCursorIsVisible").map { unsafeBitCast($0, to: (@convention(c) () -> UInt32).self) }
    static var visible: Bool { (isVisible?() ?? 1) != 0 }

    static func hide() {
        guard ready else { return }
        if hidden == 0 { if CGDisplayHideCursor(CGMainDisplayID()) == .success { hidden = 1 } }
        else if visible {       // macOS brings the arrow back when apps activate: release our hide and take it again
            CGDisplayShowCursor(CGMainDisplayID()); CGDisplayHideCursor(CGMainDisplayID())
        }
    }
    static func show() { if hidden > 0 { CGDisplayShowCursor(CGMainDisplayID()); hidden = 0 } }
}

enum SystemVolume {
    static func read() -> Float? {
        var dev = AudioDeviceID(0), n = UInt32(MemoryLayout<AudioDeviceID>.size)
        var a = AudioObjectPropertyAddress(mSelector: kAudioHardwarePropertyDefaultOutputDevice, mScope: kAudioObjectPropertyScopeGlobal, mElement: kAudioObjectPropertyElementMain)
        guard AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject), &a, 0, nil, &n, &dev) == noErr else { return nil }
        var v = Float32(0); n = 4
        a = AudioObjectPropertyAddress(mSelector: AudioObjectPropertySelector(0x766D7663) /* 'vmvc' main volume */, mScope: kAudioDevicePropertyScopeOutput, mElement: kAudioObjectPropertyElementMain)
        guard AudioObjectGetPropertyData(dev, &a, 0, nil, &n, &v) == noErr else { return nil }
        var mute = UInt32(0); n = 4
        a.mSelector = kAudioDevicePropertyMute
        if AudioObjectGetPropertyData(dev, &a, 0, nil, &n, &mute) == noErr, mute == 1 { return 0 }
        return v
    }
}

func overlayWindow(_ size: CGSize, level: Int) -> NSWindow {
    let w = NSPanel(contentRect: CGRect(origin: .zero, size: size), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    w.isOpaque = false; w.backgroundColor = .clear; w.hasShadow = false; w.ignoresMouseEvents = true; w.hidesOnDeactivate = false; w.isReleasedWhenClosed = false
    w.level = NSWindow.Level(level); w.animationBehavior = .none
    w.collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]
    return w
}

final class Overlay: NSObject {
    private(set) var pet: PetController = Follower()
    private var tracker: WindowTracker?
    private var clock = FrameClock()
    private let cat = CatView(frame: .zero)
    private let win = overlayWindow(CGSize(width: 100, height: 100), level: 2001)
    private let dotWin = overlayWindow(CGSize(width: 96, height: 96), level: 2002)
    private let dot = CALayer(), glyph = CALayer()
    private var link: CADisplayLink?, before: CFTimeInterval = 0, slow: Double = 0, tick = 0
    private var betweenDisplays = false
    private var counts: [UInt32] = [0, 0, 0], keys: UInt32 = 0, typingHidden = false, fade: CGFloat = 1
    private var scroll: CGFloat = 0, monitors: [Any] = [], volume: Float?, volumeEvent: Float?, busyUntil: CFTimeInterval = 0, menuOpen = false, observers: [NSObjectProtocol] = []
    private var arrowSig = "", glyphSig = ""
    let yarn = Yarn(), power = PowerLayer()
    /// Self-test only: replaces the real mouse.
    var script: ((Double) -> MouseSample?)?
    private var scriptT = 0.0
    private(set) var running = false
    var model: Model!

    override init() {
        super.init()
        win.contentView = cat
        cat.trace = FrameTrace()
        let v = NSView(); v.wantsLayer = true; dotWin.contentView = v
        dot.bounds = CGRect(x: 0, y: 0, width: 9, height: 9); dot.cornerRadius = 4.5; dot.position = CGPoint(x: 48, y: 48)
        dot.borderWidth = 1.5; dot.borderColor = NSColor.white.cgColor; dot.backgroundColor = NSColor(white: 0.25, alpha: 0.95).cgColor
        dot.shadowOpacity = 0.3; dot.shadowRadius = 1.5; dot.shadowOffset = .zero
        v.layer!.addSublayer(dot); v.layer!.addSublayer(glyph)
    }

    func start() {
        guard !running else { return }
        running = true
        model.stats.reset()
        before = 0
        scriptT = 0
        switchController(previous: nil)
        win.orderFrontRegardless()
        NotificationCenter.default.addObserver(self, selector: #selector(displaysChanged(_:)),
                                               name: NSApplication.didChangeScreenParametersNotification, object: nil)
        makeLink()
    }
    func stop() {
        guard running else { return }
        running = false
        NotificationCenter.default.removeObserver(self, name: NSApplication.didChangeScreenParametersNotification, object: nil)
        link?.invalidate()
        link = nil
        disconnectInput()
        win.orderOut(nil)
        yarn.remove()
    }

    private var autonomous: Bool { script == nil && model.mode == .autonomous }

    /// Both controllers use AppKit points, so display scale changes need no
    /// conversion. Keep the overlay and yarn alive across a live mode switch.
    private func switchController(previous: PetController?) {
        disconnectInput()
        typingHidden = false
        fade = 1
        slow = 1
        tick = 0
        clock = FrameClock()
        if autonomous {
            let area = NSScreen.main?.visibleFrame ?? .zero
            let start = previous?.pos ?? CGPoint(x: area.midX, y: area.minY + 48)
            pet = AutonomousController(start: start)
            tracker = WindowTracker()
        } else {
            let pointer = Follower(), p = NSEvent.mouseLocation
            pointer.jump(to: previous?.pos ?? CGPoint(x: p.x + 60, y: p.y + 30))
            pet = pointer
            if script == nil { listen() }
        }
        if let previous { pet.anim.heading = previous.anim.heading }
    }

    private func disconnectInput() {
        tracker = nil
        monitors.forEach(NSEvent.removeMonitor)
        monitors.removeAll()
        observers.forEach(NSWorkspace.shared.notificationCenter.removeObserver)
        observers.removeAll()
        dotWin.orderOut(nil)
        SystemPointer.show()
        power.hide()
    }

    private func listen() {
        scroll = 0
        volumeEvent = nil
        busyUntil = 0
        menuOpen = false
        counts = readCounts(); keys = CGEventSource.counterForEventType(.combinedSessionState, eventType: .keyDown)
        volume = SystemVolume.read(); arrowSig = Self.signature(NSCursor.arrow)
        let onScroll: (NSEvent) -> Void = { [weak self] e in self?.scroll += e.scrollingDeltaY == 0 ? e.scrollingDeltaX : e.scrollingDeltaY }
        if let g = NSEvent.addGlobalMonitorForEvents(matching: .scrollWheel, handler: onScroll) { monitors.append(g) }
        if let l = NSEvent.addLocalMonitorForEvents(matching: .scrollWheel, handler: { onScroll($0); return $0 }) { monitors.append(l) }
        let nc = NSWorkspace.shared.notificationCenter
        observers = [nc.addObserver(forName: NSWorkspace.willLaunchApplicationNotification, object: nil, queue: .main) { [weak self] _ in self?.busyUntil = CACurrentMediaTime() + 12 },
                     nc.addObserver(forName: NSWorkspace.didLaunchApplicationNotification, object: nil, queue: .main) { [weak self] _ in self?.busyUntil = min(self?.busyUntil ?? 0, CACurrentMediaTime() + 0.8) }]
    }
    @objc private func displaysChanged(_ notification: Notification) {
        if running { makeLink() }
    }

    private func makeLink() {
        link?.invalidate()
        // A window display link stops firing completely while the pet crosses
        // a gap in a multi-monitor layout. Keep the simulation alive there.
        betweenDisplays = win.screen == nil
        if betweenDisplays {
            link = NSScreen.screens.first?.displayLink(target: self, selector: #selector(frame(_:)))
        } else {
            link = win.displayLink(target: self, selector: #selector(frame(_:)))
        }
        link?.add(to: .main, forMode: .common)       // .common keeps the cat alive while menus are open
    }

    private func readCounts() -> [UInt32] {
        [.leftMouseDown, .rightMouseDown, .otherMouseDown].map { CGEventSource.counterForEventType(.combinedSessionState, eventType: $0) }
    }
    private static func signature(_ c: NSCursor) -> String { "\(c.image.size)\(c.hotSpot)" }

    private func sample() -> MouseSample {
        var m = MouseSample(); m.p = NSEvent.mouseLocation
        let b = NSEvent.pressedMouseButtons; m.left = b & 1 != 0; m.right = b & 2 != 0; m.other = b & 4 != 0
        let c = readCounts()
        m.leftClicks = Int(c[0] &- counts[0]); m.rightClicks = Int(c[1] &- counts[1]); m.otherClicks = Int(c[2] &- counts[2]); counts = c
        m.scroll = scroll; scroll = 0; m.volume = volumeEvent; volumeEvent = nil
        m.busy = CACurrentMediaTime() < busyUntil; m.small = menuOpen
        let count = CGEventSource.counterForEventType(.combinedSessionState, eventType: .keyDown)
        m.typed = count != keys
        keys = count
        return m
    }

    /// Things that only need checking a few times a second.
    private func slowPoll() {
        if let v = SystemVolume.read() { if let o = volume, abs(o - v) > 0.004 { volumeEvent = v }; volume = v }
        let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
        menuOpen = list.contains { ($0[kCGWindowLayer as String] as? Int) == 101 }
        // Only the arrow is replaced. Text, hand and resize pointers carry meaning, so show those as they are.
        if model.showDot, let c = NSCursor.currentSystem {
            let sig = Self.signature(c)
            if sig != glyphSig {
                glyphSig = sig
                CATransaction.begin(); CATransaction.setDisableActions(true)
                if sig == arrowSig { glyph.isHidden = true; dot.isHidden = false }
                else {
                    var r = CGRect(origin: .zero, size: c.image.size)
                    glyph.contents = c.image.cgImage(forProposedRect: &r, context: nil, hints: [.ctm: NSAffineTransform(transform: AffineTransform(scale: 2))])
                    glyph.frame = CGRect(x: 48 - c.hotSpot.x, y: 48 - (c.image.size.height - c.hotSpot.y), width: c.image.size.width, height: c.image.size.height)
                    glyph.isHidden = false; dot.isHidden = true
                }
                CATransaction.commit()
            }
        }
    }

    private func stepPointer(_ f: Follower, _ dt: Double) {
        let m: MouseSample
        if let script {
            scriptT += dt
            guard let input = script(scriptT) else { NSApp.terminate(nil); return }
            m = input
        } else {
            if slow > 0.2 { slow = 0; slowPoll() }
            m = sample()
        }
        f.step(dt, m)
        if m.typed && model.hideTyping && script == nil && f.idle > 0.3 { typingHidden = true }
        if !model.hideTyping || f.idle < 0.05 || (f.calm > 30 && f.anim.act == .play) { typingHidden = false }
        if model.hidePointer && script == nil {
            if tick % 6 == 0 { SystemPointer.hide() }
        } else { SystemPointer.show() }
        // Keep the cursor glyph responsive even when drawing a sleeping pet at 5 FPS.
        if model.showDot && model.hidePointer && !typingHidden && script == nil {
            let origin = CGPoint(x: m.p.x - 48, y: m.p.y - 48)
            if dotWin.frame.origin != origin { dotWin.setFrameOrigin(origin) }
            if !dotWin.isVisible { dotWin.orderFrontRegardless() }
        } else if dotWin.isVisible { dotWin.orderOut(nil) }
        yarn.step(dt, pointer: m.p, held: m.left)
    }

    private func stepAutonomous(_ free: AutonomousController, _ dt: Double, _ style: Style) {
        let screens = NSScreen.screens
        func screen(at p: CGPoint) -> NSScreen? {
            screens.first { $0.frame.contains(p) } ?? screens.min { a, b in
                hypot(a.frame.midX - p.x, a.frame.midY - p.y) < hypot(b.frame.midX - p.x, b.frame.midY - p.y)
            }
        }

        let held = NSEvent.pressedMouseButtons & 1 != 0
        let sample = tracker?.sample(held: held && !yarn.grabbed && free.anim.strategy.canBrace)
        guard let home = screen(at: free.pos) else { return }
        var target: CGRect?
        if let w = sample?.frame, let other = screen(at: CGPoint(x: w.midX, y: w.midY)), other !== home {
            target = other.visibleFrame
        }
        free.outlineWidth = CGFloat(style.outlineWidth)
        free.step(dt, sample, home.visibleFrame, targetScreen: target)
        yarn.step(dt, pointer: nil, held: held)
    }

    private func place(_ k: CGFloat) {
        let size = CGSize(width: CGFloat(canvasW) * k, height: CGFloat(canvasH) * k)
        let feet = CGPoint(x: CGFloat(originU.x) * k, y: CGFloat(originU.y) * k)
        let origin = CGPoint(x: pet.pos.x - feet.x, y: pet.pos.y - feet.y)
        if win.frame.size != size { win.setFrame(CGRect(origin: origin, size: size), display: false) }
        else if win.frame.origin != origin { win.setFrameOrigin(origin) }
        if betweenDisplays != (win.screen == nil) { makeLink() }

        // Shrink over menus about the feet. Keep the Metal drawable at the
        // same resolution throughout the transition, including sticker and FX layers.
        if let layer = cat.layer {
            let r = pet.shrink < 0.995 ? pet.shrink : 1
            let dx = (feet.x - layer.anchorPoint.x * size.width) * (1 - r)
            let dy = (feet.y - layer.anchorPoint.y * size.height) * (1 - r)
            let t = CATransform3DMakeAffineTransform(CGAffineTransform(a: r, b: 0, c: 0, d: r, tx: dx, ty: dy))
            if !CATransform3DEqualToTransform(layer.sublayerTransform, t) {
                CATransaction.begin()
                CATransaction.setDisableActions(true)
                layer.sublayerTransform = t
                CATransaction.commit()
            }
        }
    }

    @objc private func frame(_ link: CADisplayLink) {
        let now = link.timestamp, dt = before == 0 ? 1 / 60.0 : max(0.001, min(0.05, now - before))
        before = now
        if autonomous != (pet is AutonomousController) { switchController(previous: pet) }
        slow += dt

        let style = model.current, k = CGFloat(model.size) / 100, was = pet.pos
        pet.size = k
        pet.allowSleep = model.naps
        pet.toy = model.toy
        pet.anim.species = style.animal
        if let f = pet as? Follower { stepPointer(f, dt) }
        else if let free = pet as? AutonomousController { stepAutonomous(free, dt, style) }
        tick += 1
        if script == nil, let cue = pet.cue { model.sound(cue) }

        fade += ((typingHidden ? 0 : 1) - fade) * CGFloat(1 - exp(-10 * dt))
        let alpha = fade * CGFloat(model.opacity), zoom = k * pet.shrink
        if win.alphaValue != alpha { win.alphaValue = alpha }
        let frame = power.step(dt, style, pet, k: zoom, quiet: alpha < 0.5)
        let quiet = pet.idle > 1.5 && hypot(pet.pos.x - was.x, pet.pos.y - was.y) < 0.05 && !yarn.moving && power.empty
        let hidden = fade <= 0.01 && script == nil
        let fps = hidden ? 0 : FrameClock.rate(pet.anim, quiet: quiet, fading: fade < 0.99 || typingHidden, limit: model.desktopFps)
        if script != nil || clock.due(now, fps) {
            let start = CACurrentMediaTime()
            place(k)
            let drawn = cat.render(pet.anim, style, frame: frame)
            power.present(style, pet, k: zoom, alpha: alpha)
            if drawn || !power.empty { model.stats.record(start) }
        }
        model.stats.update(now)

        // Even when drawing at 5 FPS, sample input and advance the springs
        // at least 30 times per second. Active input follows the display.
        guard self.link === link else { return }
        let maximum = Float(max(30, win.screen?.maximumFramesPerSecond ?? 60))
        let preferred: Float = fps < 30 ? 30 : maximum
        if link.preferredFrameRateRange.preferred != preferred || link.preferredFrameRateRange.maximum != maximum {
            link.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: maximum, preferred: preferred)
        }
    }

    var windowNumber: Int { win.windowNumber }
}

/// A ball of yarn that lives on the screen. Drag it, throw it, or let the cat bump into it.
final class Yarn: NSObject {
    private var win: NSWindow?, view: YarnView?
    private var c = CGPoint.zero, v = CGVector.zero, spin: CGFloat = 0, lastP = CGPoint.zero
    private(set) var grabbed = false
    private let r: CGFloat = 17
    var moving: Bool { win != nil && (grabbed || hypot(v.dx, v.dy) > 3) }
    var present: Bool { win != nil }

    func toss(from p: CGPoint) {
        if win == nil {
            let w = overlayWindow(CGSize(width: 64, height: 64), level: 2000); w.ignoresMouseEvents = false
            let y = YarnView(frame: CGRect(x: 0, y: 0, width: 64, height: 64)); y.owner = self
            w.contentView = y; win = w; view = y
        }
        lastP = p
        c = p; v = CGVector(dx: .random(in: 380...620) * (Bool.random() ? 1 : -1), dy: .random(in: -300...300))
        win?.orderFrontRegardless(); place()
    }
    func remove() { win?.orderOut(nil); win = nil; view = nil; grabbed = false }
    func recolor() { view?.needsDisplay = true }
    func grab() { grabbed = true; v = .zero; lastP = NSEvent.mouseLocation }
    private func place() { win?.setFrameOrigin(CGPoint(x: c.x - 32, y: c.y - 32)) }

    func step(_ dt: Double, pointer: CGPoint?, held: Bool) {
        guard win != nil else { return }
        // In autonomous mode a direct grab still works, but passing the
        // cursor over the ball leaves it alone.
        let p = pointer ?? (grabbed ? NSEvent.mouseLocation : c)
        let d = CGFloat(dt), pv = CGVector(dx: (p.x - lastP.x) / d, dy: (p.y - lastP.y) / d); lastP = p
        if grabbed {
            if held {
                v.dx += (pv.dx - v.dx) * 0.35; v.dy += (pv.dy - v.dy) * 0.35
                spin -= (p.x - c.x) / r; c = p
            } else { grabbed = false; let s = hypot(v.dx, v.dy); if s > 1600 { v.dx *= 1600 / s; v.dy *= 1600 / s } }
        } else {
            let ox = c.x - p.x, oy = c.y - p.y, dd = hypot(ox, oy), sp = hypot(pv.dx, pv.dy)
            if pointer != nil, !held, dd < r + 4, sp > 420 { let n = max(dd, 1), push = min(700, sp * 0.45); v = CGVector(dx: ox / n * push * 0.4 + pv.dx / sp * push, dy: oy / n * push * 0.4 + pv.dy / sp * push) }
            c.x += v.dx * d; c.y += v.dy * d; spin -= v.dx * d / r
            let f = CGFloat(exp(-1.5 * dt)); v.dx *= f; v.dy *= f
            if hypot(v.dx, v.dy) < 3 { v = .zero }
            let scr = (NSScreen.screens.first { $0.frame.contains(c) } ?? NSScreen.screens.min { a, b in hypot(a.frame.midX - c.x, a.frame.midY - c.y) < hypot(b.frame.midX - c.x, b.frame.midY - c.y) })?.visibleFrame ?? .zero
            let b = scr.insetBy(dx: r, dy: r)
            if c.x < b.minX { c.x = b.minX; v.dx = abs(v.dx) * 0.7 }; if c.x > b.maxX { c.x = b.maxX; v.dx = -abs(v.dx) * 0.7 }
            if c.y < b.minY { c.y = b.minY; v.dy = abs(v.dy) * 0.7 }; if c.y > b.maxY { c.y = b.maxY; v.dy = -abs(v.dy) * 0.7 }
        }
        if moving { place(); view?.spin = spin; view?.needsDisplay = true }
    }
}

final class YarnView: NSView {
    weak var owner: Yarn?
    var spin: CGFloat = 0
    override func acceptsFirstMouse(for e: NSEvent?) -> Bool { true }
    override func hitTest(_ p: NSPoint) -> NSView? { hypot(p.x - 32, p.y - 32) < 20 ? self : nil }
    override func mouseDown(with e: NSEvent) { owner?.grab() }
    override func rightMouseDown(with e: NSEvent) { owner?.remove() }
    override func draw(_ d: NSRect) {
        let c = NSGraphicsContext.current!.cgContext, r: CGFloat = 16, gold = NSColor(hex: Look.now.accentHex).cgColor, dark = NSColor(hex: Look.now == .yarn ? "8E2239" : "B98A1E").cgColor
        c.setFillColor(NSColor(white: 0, alpha: 0.14).cgColor); c.fillEllipse(in: CGRect(x: 20, y: 11, width: 34, height: 11))
        let tail = CGMutablePath(); tail.move(to: CGPoint(x: 38, y: 18)); tail.addCurve(to: CGPoint(x: 61, y: 15), control1: CGPoint(x: 48, y: 8), control2: CGPoint(x: 52, y: 22))
        c.setLineCap(.round)
        c.addPath(tail); c.setStrokeColor(.white); c.setLineWidth(4.6); c.strokePath()
        c.setFillColor(.white); c.fillEllipse(in: CGRect(x: 32 - r - 1.8, y: 32 - r - 1.8, width: 2 * r + 3.6, height: 2 * r + 3.6))
        c.addPath(tail); c.setStrokeColor(gold); c.setLineWidth(2); c.strokePath()
        c.translateBy(x: 32, y: 32); c.rotate(by: spin)
        c.addEllipse(in: CGRect(x: -r, y: -r, width: 2 * r, height: 2 * r)); c.clip(); c.setFillColor(gold); c.fill(CGRect(x: -r, y: -r, width: 2 * r, height: 2 * r))
        c.setStrokeColor(dark); c.setLineWidth(1.1)
        for (g, n) in [(0.5, 5), (-1.0, 4), (2.2, 4)] as [(CGFloat, Int)] {
            c.saveGState(); c.rotate(by: g)
            for i in 0..<n { let y = 3 + CGFloat(i) * 3.2; c.move(to: CGPoint(x: -r, y: y - 5)); c.addQuadCurve(to: CGPoint(x: r * 0.7, y: y - 3), control: CGPoint(x: 0, y: y + 7)); c.strokePath() }
            c.restoreGState()
        }
    }
}
