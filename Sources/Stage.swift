import SwiftUI
import QuartzCore

/// The Studio owns its own animation and controller. Looping a short action repeats
/// the gesture and particles. Audio is triggered only by the original button press.
final class Stage: ObservableObject {
    static weak var shown: Stage? // for filming the window
    let anim = Animator(), powers = Powers()
    @Published private(set) var act = Act.idle
    @Published private(set) var demo: WindowPreview?
    @Published var bones = false
    private var cue: Act?

    init() { Stage.shown = self }

    func sync(_ style: Style, mode: PetMode) {
        anim.species = style.animal
        guard let demo else { return }
        if mode != .autonomous || !RigRegistry.forSpecies(style.animal).canBrace {
            stopPreview()
        } else if !demo.matches(style) {
            preview(demo.edge, style: style)
        }
    }

    func preview(_ edge: WindowEdge, style: Style) {
        guard RigRegistry.forSpecies(style.animal).canBrace else { stopPreview(); return }
        cue = nil
        powers.clear()
        demo = WindowPreview(style: style, edge: edge)
    }

    func stopPreview() {
        guard demo != nil else { return }
        powers.clear()
        demo = nil
    }

    func play(_ a: Act) {
        stopPreview()
        act = a
        cue = a
        anim.play(a, restart: true)
    }

    @discardableResult
    func step(_ dt: Double, style: Style) -> Act? {
        if let demo {
            demo.step(dt, outline: Double(style.outlineWidth))
            return demo.pet.cue
        }
        anim.species = style.animal
        if anim.finished {
            anim.play(act, restart: true)
            cue = act
        }
        anim.gait = act == .run ? 2.7 : 1.5
        anim.step(Float(dt))
        defer { cue = nil }
        return cue
    }
}

struct StageView: NSViewRepresentable {
    let stage: Stage, model: Model
    final class Host: NSView {
        let stage: Stage, model: Model
        private let cat = CatView(frame: .zero), sparks = SparkView(frame: .zero)
        private let card = MiniWindow(frame: .zero), clock = FrameClock()
        private var link: CADisplayLink?
        private var last: CFTimeInterval = 0
        private var lit = false

        init(stage: Stage, model: Model) {
            self.stage = stage
            self.model = model
            super.init(frame: .zero)
            wantsLayer = true
            card.isHidden = true
            addSubview(card)
            addSubview(sparks)
            addSubview(cat)
        }

        required init?(coder: NSCoder) { fatalError() }

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            link?.invalidate()
            link = nil
            last = 0
            if window != nil {
                link = displayLink(target: self, selector: #selector(tick(_:)))
                link?.add(to: .main, forMode: .common)
            }
        }

        override func mouseDown(with event: NSEvent) { stage.stopPreview() }
        override func mouseDragged(with event: NSEvent) {
            stage.anim.heading = wrapAngle(stage.anim.heading + Float(event.deltaX) * 0.014)
        }
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
        override var mouseDownCanMoveWindow: Bool { false }

        @objc func tick(_ link: CADisplayLink) {
            guard let window, !window.isMiniaturized, window.occlusionState.contains(.visible),
                  bounds.width > 4, bounds.height > 4 else { last = 0; return }
            let move = stage.demo == nil ? stage.act : Act.walk
            guard clock.previewDue(link.timestamp, foreground: window.isKeyWindow, move: move, limit: model.previewFps) else { return }
            let dt = last == 0 ? 1 / 60.0 : min(0.05, max(0.001, link.timestamp - last))
            last = link.timestamp

            let style = model.current, cue = stage.step(dt, style: style)
            let demo = stage.demo, a = demo?.pet.anim ?? stage.anim
            let scale = bounds.width / CGFloat(canvasW), k = scale * (demo?.pet.size ?? 1)
            let origin = CGPoint(x: CGFloat(originU.x), y: CGFloat(originU.y))
            let pos = demo?.pet.pos ?? origin
            let feet = CGPoint(x: pos.x * scale, y: pos.y * scale)

            // The miniature window and the feet share the same y-up stage space.
            card.isHidden = demo == nil
            if let demo {
                card.frame = demo.window.applying(CGAffineTransform(scaleX: scale, y: scale))
                card.look = model.look
            }
            cat.frame = CGRect(x: feet.x - origin.x * k, y: feet.y - origin.y * k,
                               width: CGFloat(canvasW) * k, height: CGFloat(canvasH) * k)
            let frame = rigFrame(a, style)
            cat.render(a, style, bones: stage.bones, frame: frame)

            // Only the in-place run needs synthetic trail motion.
            let speed: Float = demo == nil && a.act == .run ? -420 : 0
            let drift = projectGround(cos(a.heading) * speed, sin(a.heading) * speed)
            let powers = stage.powers
            powers.step(dt, style: style, feet: feet, k: k, anim: a, cue: cue,
                        drift: CGVector(dx: CGFloat(drift.x) * k, dy: CGFloat(drift.y) * k), frame: frame)
            if lit || !powers.empty {
                lit = !powers.empty
                sparks.frame = bounds
                sparks.show(powers.sparks(style, k: k), bounds)
            }
        }
    }

    func makeNSView(context: Context) -> Host { Host(stage: stage, model: model) }
    func updateNSView(_ view: Host, context: Context) {}
}

/// The card moves with the sampled window. Moving the existing view lets
/// AppKit reuse the drawing while the pet and particles animate independently.
private final class MiniWindow: NSView {
    var look = Look.yarn { didSet { if oldValue != look { needsDisplay = true } } }
    override var isFlipped: Bool { true }
    override func hitTest(_ point: NSPoint) -> NSView? { nil }
    override func draw(_ rect: NSRect) {
        let accent = NSColor(hex: look.accentHex)
        let wide = bounds.width > bounds.height
        let w: CGFloat = wide ? 94 : 56, h: CGFloat = wide ? 44 : 84
        guard let c = NSGraphicsContext.current?.cgContext else { return }
        c.scaleBy(x: bounds.width / w, y: bounds.height / h)
        func box(_ x: CGFloat, _ y: CGFloat, _ width: CGFloat, _ height: CGFloat, _ r: CGFloat, _ colour: NSColor) {
            colour.setFill()
            NSBezierPath(roundedRect: CGRect(x: x, y: y, width: width, height: height), xRadius: r, yRadius: r).fill()
        }
        func oval(_ x: CGFloat, _ y: CGFloat, _ rx: CGFloat, _ ry: CGFloat, _ colour: NSColor) {
            colour.setFill()
            NSBezierPath(ovalIn: CGRect(x: x - rx, y: y - ry, width: rx * 2, height: ry * 2)).fill()
        }
        box(0, 0, w, h, 5, accent)
        box(1, 11, w - 2, h - 12, 4, .white)
        for i in 0..<3 { oval(6 + 5 * CGFloat(i), 6, 1.25, 1.25, .white) }
        let y: CGFloat = wide ? 31 : 37
        let tint = accent.withAlphaComponent(0.15)
        box(7, wide ? 15 : 18, w - 14, wide ? 25 : 31, 3, tint)
        oval(w / 2, y, 6, 4.5, accent)
        for i in 0..<4 { oval(w / 2 - 9 + 6 * CGFloat(i), y - (i == 0 || i == 3 ? 6 : 10), 2.2, 2.8, accent) }
        if !wide {
            for i in 0..<3 { box(7, 56 + 7 * CGFloat(i), i == 2 ? 26 : 42, 3, 1.5, tint) }
        }
    }
}
