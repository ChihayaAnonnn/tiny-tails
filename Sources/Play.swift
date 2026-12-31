import SwiftUI

/// How the settings look and move. Yarn is what everybody starts with.
enum Look: String, CaseIterable, Identifiable {
    case yarn, parts
    var id: String { rawValue }
    static var now = Look.yarn                                           // for drawings that don't know the model
    var accentHex: String { self == .yarn ? "C23A54" : "E5B437" }
    var pageHex: String { self == .yarn ? "EDC5C3" : "F1E0B2" }
    var accent: Color { .hex(accentHex) }
    var page: Color { .hex(pageHex) }                                    // behind the cards
    var card: Color { self == .yarn ? .hex("FBF1E6") : .hex("FFFAEC") }
    var tile: Color { self == .yarn ? .white : .hex("F7EBC8") }          // on a card
    var soft: Color { self == .yarn ? .hex("7B4349") : .hex("6E5A2B") }  // quiet text on the page
    var badge: String { self == .yarn ? "D9566D" : "F3CB57" }
    var icon: (String, String) { self == .yarn ? ("DE5F76", "A92C46") : ("F3CB57", "DDA526") }     // app icon, top and bottom
    var ink: Color { self == .yarn ? .white : .black }                    // on top of the accent
}
extension Color { static func hex(_ h: String) -> Color { Color(nsColor: NSColor(hex: h)) } }

/// The small drawings: handles of the "cat parts" sliders, and the tabs. Drawn on a square of 52.
enum Bit {
    case coat, eyeSize, pupilSize, body, head, ears, tail, fluff, extras, edge, size, opacity, volume
    case legLength, legThickness, pawSize

    var isLimb: Bool { self == .legLength || self == .legThickness || self == .pawSize }

    func draw(_ g: GraphicsContext, _ side: CGFloat, _ f: CGFloat, _ s: Style) {
        var c = g; c.scaleBy(x: side / 52, y: side / 52)
        let fur = Color.hex(s.fur), two = Color.hex(s.fur2), dark = Color.hex(s.pupil), rim = GraphicsContext.Shading.color(.black.opacity(0.2))
        func oval(_ x: CGFloat, _ y: CGFloat, _ rx: CGFloat, _ ry: CGFloat) -> Path { Path(ellipseIn: CGRect(x: x - rx, y: y - ry, width: rx * 2, height: ry * 2)) }
        func poly(_ p: [(CGFloat, CGFloat)]) -> Path { Path { q in q.addLines(p.map { CGPoint(x: $0.0, y: $0.1) }); q.closeSubpath() } }
        func line(_ p: Path, _ k: Color, _ w: CGFloat) { c.stroke(p, with: .color(k), style: StrokeStyle(lineWidth: w, lineCap: .round, lineJoin: .round)) }
        func curve(_ a: CGPoint, _ b: CGPoint, _ d: CGPoint, _ e: CGPoint) -> Path { Path { $0.move(to: a); $0.addCurve(to: e, control1: b, control2: d) } }
        func paw(_ z: CGFloat, _ k: Color) {
            if s.animal.bodyPlan == .biped {
                Bit.face(c, 26, 29, z, s)
                return
            }
            var h = c; h.translateBy(x: 26, y: 27); h.scaleBy(x: z, y: z)
            for (x, y, rx, ry) in [(0, 7, 13, 10.5), (-15, -4, 4.8, 6.5), (-5.5, -12, 4.8, 6.5), (5.5, -12, 4.8, 6.5), (15, -4, 4.8, 6.5)] as [(CGFloat, CGFloat, CGFloat, CGFloat)] { h.fill(oval(x, y, rx, ry), with: .color(k)); h.stroke(oval(x, y, rx, ry), with: rim, lineWidth: 1) }
        }
        if s.animal.bodyPlan == .biped {
            let trim = Color.hex(s.accessoryColor)
            switch self {
            case .eyeSize, .pupilSize:
                Bit.visor(c, 26, 26, 1.26, self == .eyeSize ? 0.6 + f * 0.8 : CGFloat(s.eyeSize), s)
                return
            case .ears:
                if s.animal == .eous {
                    Bit.earPair(c, 26, 42, 1.42, 11 + 15 * f, s)
                    return
                }
                let tip = CGPoint(x: 26, y: 29 - 18 * f)
                line(Path { $0.move(to: CGPoint(x: 26, y: 40)); $0.addLine(to: tip) }, dark, 3.5)
                let ball = oval(tip.x, tip.y, 7, 7), base = oval(26, 40, 12, 5)
                c.fill(ball, with: .color(trim)); c.stroke(ball, with: rim, lineWidth: 1)
                c.fill(base, with: .color(fur)); c.stroke(base, with: rim, lineWidth: 1)
                return
            case .pawSize:
                let k = 0.60 + 0.54 * f
                let shoe = Path(roundedRect: CGRect(x: 26 - 17 * k, y: 27 - 6 * k, width: 34 * k, height: 17 * k), cornerRadius: 8 * k)
                let cuff = Path(roundedRect: CGRect(x: 26 - 17 * k, y: 27 - 14 * k, width: 19 * k, height: 18 * k), cornerRadius: 5 * k)
                c.fill(cuff, with: .color(trim)); c.stroke(cuff, with: rim, lineWidth: 1)
                c.fill(shoe, with: .color(fur)); c.stroke(shoe, with: rim, lineWidth: 1)
                return
            case .coat:
                if s.animal == .eous {
                    c.fill(Path(roundedRect: CGRect(x: 7, y: 10, width: 38, height: 32), cornerRadius: 9), with: .color(two))
                    Bit.scarf(c, 26, 10, 1.1, s)
                    return
                }
                let parcel = Path(roundedRect: CGRect(x: 5, y: 10, width: 42, height: 32), cornerRadius: 6)
                c.fill(parcel, with: .color(two)); line(parcel, fur, 3)
                line(Path { $0.addLines([CGPoint(x: 7, y: 14), CGPoint(x: 26, y: 28), CGPoint(x: 45, y: 14)]) }, trim, 3.5)
                return
            case .body where s.animal == .eous:
                let width = 23 + 18 * f
                for x in [26 - width / 4, 26 + width / 4] {
                    let leg = Path(roundedRect: CGRect(x: x - 4, y: 31, width: 8, height: 13), cornerRadius: 3)
                    c.fill(leg, with: .color(fur)); c.stroke(leg, with: rim, lineWidth: 1)
                }
                c.fill(Path(roundedRect: CGRect(x: 26 - width / 2, y: 10, width: width, height: 26), cornerRadius: 7), with: .color(two))
                Bit.scarf(c, 26, 10, width / 34, s)
                return
            default: break
            }
        }
        switch self {
        case .eyeSize: let r = 8 + 13 * f; c.fill(oval(26, 26, r, r), with: .color(.hex(s.eye))); c.stroke(oval(26, 26, r, r), with: rim, lineWidth: 1.5); c.fill(oval(26, 26, r * 0.6, r * 0.6), with: .color(dark)); c.fill(oval(28 + 3 * f, 23 - 3 * f, 2 + 2 * f, 2 + 2 * f), with: .color(.white))
        case .pupilSize: c.fill(oval(26, 26, 20, 20), with: .color(.hex(s.eye))); c.stroke(oval(26, 26, 20, 20), with: rim, lineWidth: 1.5); c.fill(oval(26, 26, 3 + 13 * f, 16), with: .color(dark)); c.fill(oval(31, 19, 3.5, 3.5), with: .color(.white))
        case .body:
            let p = Path(roundedRect: CGRect(x: 16 - 10 * f, y: 13, width: 20 + 20 * f, height: 26), cornerRadius: 13)
            for x in [20 - 6 * f, 32 + 6 * f] { c.fill(oval(x, 39, 4.5, 4.5), with: .color(two)); c.stroke(oval(x, 39, 4.5, 4.5), with: rim, lineWidth: 1) }
            c.fill(p, with: .color(fur)); c.stroke(p, with: rim, lineWidth: 1)
        case .head: Bit.face(c, 26, 29, 0.62 + 0.5 * f, s)
        case .ears:
            let t = 30 - 25 * f
            for x in [14.0, 38.0] as [CGFloat] { let e = poly([(x - 9, 42), (x, t), (x + 9, 42)]); line(e, .black.opacity(0.2), 6); line(e, fur, 4); c.fill(e, with: .color(fur)); c.fill(poly([(x - 4, 40), (x, t + 10), (x + 4, 40)]), with: .color(.hex(s.inner))) }
        case .tail: let p = curve(CGPoint(x: 10, y: 42), CGPoint(x: 14 + 22 * f, y: 46), CGPoint(x: 22 + 22 * f, y: 40 - 10 * f), CGPoint(x: 18 + 18 * f, y: 34 - 26 * f)); line(p, .black.opacity(0.2), 9.5); line(p, fur, 8)
        case .fluff:
            let p = curve(CGPoint(x: 13, y: 40), CGPoint(x: 32, y: 43), CGPoint(x: 39, y: 30), CGPoint(x: 32, y: 15))
            line(p, .black.opacity(0.2), 6.5 + 17 * f); line(p, fur, 5 + 17 * f); line(Path { $0.move(to: CGPoint(x: 33, y: 18)); $0.addLine(to: CGPoint(x: 32, y: 14)) }, two, 3 + 14 * f)
        case .edge: let r = 13 + 4 * f; line(oval(26, 26, r, r), .black.opacity(0.22), 2.5 + 8 * f); line(oval(26, 26, r, r), .hex(s.outline), 1 + 8 * f); c.fill(oval(26, 26, 12, 12), with: .color(fur))
        case .legLength, .legThickness:
            let width: CGFloat = self == .legThickness ? 9 + 12 * f : 15
            let top: CGFloat = self == .legLength ? 22 - 16 * f : 10
            let leg = Path(roundedRect: CGRect(x: 24 - width / 2, y: top, width: width, height: 44 - top), cornerRadius: width / 2)
            c.fill(leg, with: .color(fur)); c.stroke(leg, with: rim, lineWidth: 1)
            if s.animal == .eous { return }
            let foot = oval(28, 39, width / 2 + 4, 7)
            c.fill(foot, with: .color(fur)); c.stroke(foot, with: rim, lineWidth: 1)
        case .size, .pawSize: paw(0.45 + 0.6 * f, fur)
        case .opacity: c.opacity = 0.15 + 0.85 * f; paw(0.95, fur)
        case .volume:
            c.fill(oval(14, 26, 4 + 3 * f, 4 + 3 * f), with: .color(dark))
            for i in 0..<3 { let x = 23 + CGFloat(i) * 7, h = 7 + CGFloat(i) * 4; line(Path { $0.move(to: CGPoint(x: x, y: 26 - h)); $0.addQuadCurve(to: CGPoint(x: x, y: 26 + h), control: CGPoint(x: x + 7, y: 26)) }, dark.opacity(f > CGFloat(i) * 0.33 ? 1 : 0.15), 4) }
        case .coat:
            let p = Path(roundedRect: CGRect(x: 8, y: 11, width: 36, height: 30), cornerRadius: 12); c.fill(p, with: .color(fur)); c.stroke(p, with: rim, lineWidth: 1); var h = c; h.clip(to: p)
            for x in [17.0, 26, 35] as [CGFloat] { h.stroke(Path { $0.move(to: CGPoint(x: x + 3, y: 9)); $0.addQuadCurve(to: CGPoint(x: x + 1, y: 30), control: CGPoint(x: x - 4, y: 20)) }, with: .color(two), style: StrokeStyle(lineWidth: 4.5, lineCap: .round)) }
        case .extras:
            let k = Color.hex(s.accessoryColor), b = poly([(26, 26), (8, 15), (8, 37)]), d = poly([(26, 26), (44, 15), (44, 37)])
            for p in [b, d] { line(p, .black.opacity(0.2), 6); line(p, k, 4); c.fill(p, with: .color(k)) }; c.fill(oval(26, 26, 6, 6), with: .color(k)); c.stroke(oval(26, 26, 6, 6), with: .color(.black.opacity(0.35)), lineWidth: 1.5)
        }
    }
    /// Asymmetric ears and the overlapping scarf stay legible at switch size.
    private static func earPair(_ g: GraphicsContext, _ x: CGFloat, _ y: CGFloat, _ z: CGFloat, _ length: CGFloat, _ s: Style) {
        for side in [-1, 1] as [CGFloat] {
            var h = g; h.translateBy(x: x, y: y); h.scaleBy(x: z, y: z)
            h.translateBy(x: side * 6.2, y: 0); h.rotate(by: .radians(side * 0.25))
            let ear = Path(roundedRect: CGRect(x: -4.5, y: -length, width: 9, height: length), cornerRadius: 4.5)
            h.fill(ear, with: .color(.hex(side < 0 ? s.fur2 : s.fur))); h.stroke(ear, with: .color(.black.opacity(0.28)), lineWidth: 0.9)
            h.fill(Path(roundedRect: CGRect(x: -2.6, y: 1.8 - length, width: 5.2, height: length - 5.5), cornerRadius: 2.6), with: .color(.hex(s.inner)))
            h.fill(Path(ellipseIn: CGRect(x: -1.6, y: 2.8 - length, width: 3.2, height: 3.2)), with: .color(.hex("BFC6CA")))
        }
    }
    private static func scarf(_ g: GraphicsContext, _ x: CGFloat, _ y: CGFloat, _ z: CGFloat, _ s: Style) {
        var h = g; h.translateBy(x: x, y: y); h.scaleBy(x: z, y: z)
        let fabric = Path {
            $0.addLines([CGPoint(x: -17, y: 0), CGPoint(x: 17, y: 0), CGPoint(x: 17, y: 3),
                         CGPoint(x: -2, y: 13), CGPoint(x: -17, y: 5)])
            $0.closeSubpath()
        }
        h.fill(fabric, with: .color(.hex(s.accessoryColor)))
        h.stroke(fabric, with: .color(.black.opacity(0.22)), lineWidth: 0.8)
        h.rotate(by: .degrees(-7))
        h.stroke(Path(roundedRect: CGRect(x: -10, y: 0, width: 4, height: 7), cornerRadius: 1.5), with: .color(.white), lineWidth: 1.7)
        h.fill(Path(CGRect(x: -3, y: 0, width: 2, height: 8)), with: .color(.white))
    }
    private static func visor(_ g: GraphicsContext, _ x: CGFloat, _ y: CGFloat, _ z: CGFloat, _ size: CGFloat, _ s: Style) {
        var h = g; h.translateBy(x: x, y: y); h.scaleBy(x: z, y: z)
        let screen = CGRect(x: -16, y: -10, width: 32, height: 20)
        if s.animal == .eous {
            h.fill(Path(roundedRect: screen, cornerRadius: 9), with: .color(.hex(s.pupil)))
            for m in [-7, 7] as [CGFloat] {
                let radius = 3.8 * size
                let ring = CGRect(x: m - radius, y: -radius, width: 2 * radius, height: 2 * radius)
                h.stroke(Path(ellipseIn: ring), with: .color(.hex(s.eye)), lineWidth: 1.85 * size)
            }
            return
        }
        h.fill(Path(roundedRect: screen, cornerRadius: 8), with: .color(.hex(s.pupil)))
        for m in [-6.5, 6.5] as [CGFloat] {
            let eye = CGRect(x: m - 2.5 * size, y: -5 * size, width: 5 * size, height: 10 * size)
            h.fill(Path(roundedRect: eye, cornerRadius: 2.5 * size), with: .color(.hex(s.eye)))
        }
    }
    static func face(_ g: GraphicsContext, _ x: CGFloat, _ y: CGFloat, _ z: CGFloat, _ s: Style) {
        var h = g; h.translateBy(x: x, y: y); h.scaleBy(x: z, y: z)
        if s.animal == .eous {
            earPair(h, 0, -5, 1, 19, s)
            let shell = Path(roundedRect: CGRect(x: -18, y: -13, width: 36, height: 28), cornerRadius: 14)
            h.fill(shell, with: .color(.hex(s.fur))); h.stroke(shell, with: .color(.black.opacity(0.25)), lineWidth: 1)
            visor(h, 0, 2, 0.94, CGFloat(s.eyeSize), s)
            scarf(h, 0, 8.5, 0.82, s)
            return
        }
        if s.animal == .pip {
            let trim = GraphicsContext.Shading.color(.hex(s.accessoryColor))
            h.fill(Path(CGRect(x: -1.4, y: -21, width: 2.8, height: 9)), with: .color(.hex(s.pupil)))
            h.fill(Path(ellipseIn: CGRect(x: -4, y: -25, width: 8, height: 8)), with: trim)
            h.fill(Path(roundedRect: CGRect(x: -22, y: -6, width: 44, height: 13), cornerRadius: 5), with: trim)
            let frame = Path(roundedRect: CGRect(x: -19, y: -14, width: 38, height: 28), cornerRadius: 11)
            h.fill(frame, with: .color(.hex(s.fur))); h.stroke(frame, with: .color(.black.opacity(0.2)), lineWidth: 1)
            visor(h, 0, 0, 1, CGFloat(s.eyeSize), s)
            return
        }
        let e = Path { $0.addLines([(-17, -2), (-14, -23), (-3, -13), (3, -13), (14, -23), (17, -2)].map { CGPoint(x: $0.0, y: $0.1) }); $0.closeSubpath() }, o = Path(ellipseIn: CGRect(x: -18, y: -15, width: 36, height: 30))
        for (p, k, w) in [(e, Color.black.opacity(0.22), 5.0), (o, .black.opacity(0.22), 2.4), (e, .hex(s.fur), 3)] { h.stroke(p, with: .color(k), style: StrokeStyle(lineWidth: w, lineJoin: .round)) }
        h.fill(e, with: .color(.hex(s.fur))); h.fill(o, with: .color(.hex(s.fur)))
        for m in [-7.5, 7.5] { h.fill(Path(ellipseIn: CGRect(x: m - 4.5, y: -4.5, width: 9, height: 9)), with: .color(.hex(s.eye))); h.fill(Path(ellipseIn: CGRect(x: m - 2.8, y: -2.8, width: 5.6, height: 5.6)), with: .color(.hex(s.pupil))) }
    }
}
struct BitView: View {
    let part: Bit, f: CGFloat, style: Style; var side: CGFloat = 40
    var body: some View { Canvas { g, _ in part.draw(g, side, f, style) }.frame(width: side, height: side).accessibilityHidden(true) }
}
struct FaceView: View {
    let style: Style; var side: CGFloat = 26
    var body: some View { Canvas { g, _ in Bit.face(g, side / 2, side * 0.58, side / 44, style) }.frame(width: side, height: side).accessibilityHidden(true) }
}

// ---- yarn
struct Ball: View {
    var color = Look.yarn.accent, side: CGFloat = 36
    var body: some View { Canvas { g, _ in Ball.draw(g, CGPoint(x: side / 2, y: side / 2), side / 2 - 1, color, 0) }.frame(width: side, height: side).accessibilityHidden(true) }
    static func draw(_ g: GraphicsContext, _ at: CGPoint, _ r: CGFloat, _ color: Color, _ turn: Double) {
        var c = g; c.translateBy(x: at.x, y: at.y); c.rotate(by: .degrees(turn)); c.scaleBy(x: r / 21, y: r / 21)
        let o = Path(ellipseIn: CGRect(x: -21, y: -21, width: 42, height: 42)); c.fill(o, with: .color(color)); c.stroke(o, with: .color(.black.opacity(0.18)), lineWidth: 1); c.clip(to: o)
        func arc(_ a: (CGFloat, CGFloat), _ b: (CGFloat, CGFloat), _ d: (CGFloat, CGFloat), _ k: Color) { c.stroke(Path { $0.move(to: CGPoint(x: a.0, y: a.1)); $0.addQuadCurve(to: CGPoint(x: d.0, y: d.1), control: CGPoint(x: b.0, y: b.1)) }, with: .color(k), style: StrokeStyle(lineWidth: 2.2, lineCap: .round)) }
        for (a, b, d) in [((-6, 20), (-14, 2), (-2, -20)), ((5, 20), (-2, 2), (9, -18))] as [((CGFloat, CGFloat), (CGFloat, CGFloat), (CGFloat, CGFloat))] { arc(a, b, d, .black.opacity(0.22)) }
        for (a, b, d) in [((-18, -8), (2, -18), (18, -4)), ((-20, 1), (2, -11), (21, 4)), ((-17, 10), (2, -2), (18, 11))] as [((CGFloat, CGFloat), (CGFloat, CGFloat), (CGFloat, CGFloat))] { arc(a, b, d, .white.opacity(0.55)) }
    }
}
/// A ball of yarn that rolls along and leaves a strand behind, which wobbles for a moment.
private struct Rope: View {
    let f: CGFloat
    @ViewState private var from = Date.distantPast
    @ViewState private var push = 0.0
    @ViewState private var live = false
    @Environment(\.accessibilityReduceMotion) private var calm
    var body: some View {
        TimelineView(.animation(paused: !live)) { now in
            Canvas { g, z in
                let R: CGFloat = 18, t = now.date.timeIntervalSince(from), w = live ? push * exp(-t * 3.6) * cos(t * 26) : 0, x = R + f * (z.width - 2 * R), y = z.height / 2 + 7, n = max(1, Int((x / 20).rounded()))
                g.stroke(Path { $0.move(to: CGPoint(x: x, y: y)); $0.addLine(to: CGPoint(x: z.width - 4, y: y)) }, with: .color(.hex("D9C6B1")), style: StrokeStyle(lineWidth: 3, lineCap: .round, dash: [1, 8]))
                let p = Path { p in p.move(to: CGPoint(x: 4, y: y)); let s = (x - 4) / CGFloat(n), a = (4.5 + CGFloat(w) * 12) * (1 + (1 - f) * 0.5)
                    for i in 0..<n { p.addQuadCurve(to: CGPoint(x: 4 + s * CGFloat(i + 1), y: y), control: CGPoint(x: 4 + s * (CGFloat(i) + 0.5), y: y + (i % 2 == 0 ? a : -a))) } }
                g.stroke(p, with: .color(Look.yarn.accent), style: StrokeStyle(lineWidth: 5.5, lineCap: .round)); g.stroke(p, with: .color(.white.opacity(0.4)), style: StrokeStyle(lineWidth: 1.8, dash: [3, 6]))
                g.fill(Path(ellipseIn: CGRect(x: 0, y: y - 4.5, width: 9, height: 9)), with: .color(.hex("8B6A4A")))
                Ball.draw(g, CGPoint(x: x, y: z.height / 2), R - 1, Look.yarn.accent, Double(x / R) * 57)
            }
        }.onChange(of: f) { old, new in
            guard !calm else { return }
            let t = Date().timeIntervalSince(from), left = live ? push * exp(-t * 3.6) : 0
            push = max(-1, min(1, left + Double(new - old) * 5)); from = Date(); live = true; let mine = from
            DispatchQueue.main.asyncAfter(deadline: .now() + 1.4) { if from == mine { live = false } }
        }
    }
}
private struct Wedge: Shape {
    func path(in r: CGRect) -> Path { Path { $0.addLines([CGPoint(x: 0, y: r.midY - 1.5), CGPoint(x: r.maxX, y: r.midY - 7), CGPoint(x: r.maxX, y: r.midY + 7), CGPoint(x: 0, y: r.midY + 1.5)]); $0.closeSubpath() } }
}

struct PlaySlider: View {
    let label: String, part: Bit, look: Look, style: Style, range: ClosedRange<Double>
    @Binding var value: Double
    var done: (() -> Void)?
    @ViewState private var grab: CGFloat?
    @FocusState private var focused: Bool
    private var f: CGFloat { CGFloat(max(0, min(1, (value - range.lowerBound) / (range.upperBound - range.lowerBound)))) }
    private func put(_ x: CGFloat) {
        let raw = range.lowerBound + Double(max(0, min(1, x))) * (range.upperBound - range.lowerBound)
        if part.isLimb {
            value = abs(raw - 1) < 0.015 ? 1 : (raw * 100).rounded() / 100
        } else { value = raw }
    }
    private func adjust(_ direction: CGFloat, step: CGFloat = 0.04) {
        if part.isLimb {
            let next = ((value * 100).rounded() + Double(direction)) / 100
            value = min(range.upperBound, max(range.lowerBound, next))
        } else { put(f + direction * step) }
        done?()
    }
    private var percentage: String {
        let percent = part == .size ? value : value * 100
        return "\(Int(percent.rounded()))%"
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 1) {
            HStack {
                Text(label).font(.system(size: 12.5, weight: .semibold))
                if part == .size || part == .volume || part == .opacity || part.isLimb {
                    Spacer()
                    Text(percentage).font(.system(size: 12).monospacedDigit()).foregroundStyle(look.soft)
                }
            }
            GeometryReader { g in
                let R: CGFloat = look == .yarn ? 18 : 20, run = max(1, g.size.width - 2 * R)
                ZStack(alignment: .leading) {
                    if look == .yarn { Rope(f: f) }
                    else {
                        Wedge().fill(Color.hex("E2E0DB")); Wedge().fill(look.accent).mask(alignment: .leading) { Rectangle().frame(width: R + f * run) }
                        BitView(part: part, f: f, style: style, side: 34).padding(3).background(Circle().fill(.white).shadow(color: .black.opacity(0.28), radius: 3, y: 1.5)).offset(x: f * run)
                    }
                }.contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0).onChanged { d in
                    if grab == nil { let off = d.startLocation.x - (R + f * run); grab = abs(off) <= R ? off : 0 }
                    put((d.location.x - (grab ?? 0) - R) / run)
                }.onEnded { _ in grab = nil; done?() })
                .simultaneousGesture(TapGesture(count: 2).onEnded { if part.isLimb { value = 1 } },
                                     including: part.isLimb ? .all : .subviews)
            }.frame(height: 40)
            .overlay { if focused { RoundedRectangle(cornerRadius: 10).stroke(Color.accentColor, lineWidth: 2) } }
            .focusable(interactions: .edit).focused($focused).focusEffectDisabled()
            .onMoveCommand { d in if d == .left || d == .right { adjust(d == .right ? 1 : -1) } }
        }.accessibilityElement(children: .ignore).accessibilityLabel(label).accessibilityValue(percentage)
        .accessibilityAdjustableAction { d in adjust(d == .increment ? 1 : -1, step: 0.05) }
    }
}

struct PlayToggle: ToggleStyle {
    let look: Look, style: Style; var plain = false          // plain: the label sits right beside it
    @Environment(\.isEnabled) private var enabled
    @Environment(\.accessibilityReduceMotion) private var calm
    func makeBody(configuration c: Configuration) -> some View {
        Button { withAnimation(calm ? nil : .spring(duration: 0.4, bounce: 0.35)) { c.isOn.toggle() } } label: {
            HStack(spacing: 10) {
                c.label.multilineTextAlignment(.leading); if !plain { Spacer(minLength: 0) }
                ZStack(alignment: .leading) {
                    if look == .yarn { Capsule().fill(c.isOn ? look.accent : .hex("D9C6B1")).frame(width: 48, height: 4).offset(x: 3); Ball(color: c.isOn ? look.accent : .hex("B9A58F"), side: 27).rotationEffect(.degrees(c.isOn ? 250 : 0)).offset(x: c.isOn ? 27 : 0) }
                    else { Capsule().fill(c.isOn ? look.accent : .hex("D2CFC8")).frame(width: 50, height: 26).offset(x: 2); FaceView(style: style, side: 30).offset(x: c.isOn ? 25 : -1, y: -1) }
                }.frame(width: 54, height: 30, alignment: .leading)
            }.contentShape(Rectangle()).opacity(enabled ? 1 : 0.45)
        }.buttonStyle(.plain).accessibilityRepresentation { Toggle(isOn: c.$isOn) { c.label } }
    }
}

/// Both panels use the same controls and update the same saved mode.
struct ModePicker: View {
    @ObservedObject var model: Model

    static func autonomousHint(_ character: Animal) -> String {
        switch character.bodyPlan {
        case .sticker: return "mode.stickerHint"
        case .biped: return "mode.robotHint"
        case .quadruped: return "mode.autonomousHint"
        }
    }

    private func choice(_ mode: PetMode, _ key: String, _ symbol: String) -> some View {
        let selected = model.mode == mode, look = model.look
        let hint = L(mode == .autonomous ? Self.autonomousHint(model.current.animal) : key + "Hint")
        return Button {
            if !selected { model.mode = mode }
        } label: {
            HStack(spacing: 6) {
                Image(systemName: symbol).font(.system(size: 13))
                Text(L(key)).font(.system(size: 12.5, weight: .semibold)).lineLimit(1).minimumScaleFactor(0.75)
            }.padding(.horizontal, 5).frame(maxWidth: .infinity).frame(height: 31)
                .foregroundStyle(selected ? look.ink : .black)
                .background(Capsule().fill(selected ? look.accent : .clear)).contentShape(Capsule())
        }.buttonStyle(.plain).help(hint).accessibilityLabel(L(key)).accessibilityHint(hint)
            .accessibilityAddTraits(selected ? .isSelected : [])
    }

    var body: some View {
        HStack(spacing: 3) {
            choice(.pointer, "mode.pointer", "cursorarrow")
            choice(.autonomous, "mode.autonomous", model.current.animal.bodyPlan == .biped ? "figure.walk" : "pawprint.fill")
        }.padding(3).background(Capsule().fill(.black.opacity(0.065)))
    }
}

/// Choices as pictures of the character itself.
struct Tiles: View {
    struct Item: Identifiable { let id: String, label: String; var style: Style? = nil, symbol: String? = nil, picture: NSImage? = nil, on: Bool, pick: () -> Void }
    let label: String, look: Look, tint: Color, items: [Item]
    var across = 4
    var body: some View {
        VStack(alignment: .leading, spacing: 5) {
            Text(label).font(.system(size: 12.5, weight: .semibold))
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 6), count: across), spacing: 6) {
                ForEach(items) { i in
                    Button(action: i.pick) {
                        VStack(spacing: 1) {
                            if let s = i.style { Image(nsImage: Thumbs.image(s, 50)).frame(width: 50, height: 50) } else if let p = i.picture { Image(nsImage: p).frame(width: 46, height: 46) } else { Image(systemName: i.symbol ?? "circle").font(.system(size: 21)).foregroundStyle(tint).shadow(color: .black.opacity(0.35), radius: 0.6).frame(height: 38) }
                            Text(i.label).font(.system(size: 10.5, weight: i.on ? .bold : .regular)).multilineTextAlignment(.center).lineLimit(2).minimumScaleFactor(0.8).fixedSize(horizontal: false, vertical: true).foregroundStyle(i.on ? look.ink : .black)
                        }.padding(4).frame(maxWidth: .infinity, maxHeight: .infinity).background(RoundedRectangle(cornerRadius: 10).fill(i.on ? look.accent : look.tile)).contentShape(Rectangle())
                    }.buttonStyle(.plain).accessibilityLabel(i.label).accessibilityAddTraits(i.on ? .isSelected : [])
                }
            }
        }
    }
}

// ---- languages
extension Animal {
    var greetingKey: String {
        switch self {
        case .pip: return "word.beep"
        case .eous: return "word.enna"
        default: return "word.meow"
        }
    }
}

/// A speech bubble with a tail.
struct Bubble: Shape {
    func path(in r: CGRect) -> Path {
        let b = CGRect(x: r.minX, y: r.minY, width: r.width, height: r.height - 6)
        return Path(roundedRect: b, cornerRadius: min(13, b.height / 2)).union(Path { $0.addLines([CGPoint(x: b.minX + b.width * 0.24, y: b.maxY - 3), CGPoint(x: b.minX + b.width * 0.2, y: r.maxY), CGPoint(x: b.minX + b.width * 0.42, y: b.maxY - 3)]); $0.closeSubpath() })
    }
}
/// Every language shows a sample greeting.
struct LanguagePicker: View {
    @ObservedObject var model: Model
    var close: () -> Void
    private func say(_ l: Language?) -> String {
        let key = model.current.animal.greetingKey
        return l?.texts[key] ?? Lang.english?.texts[key] ?? L(key)
    }
    private func card(_ id: String, _ word: String, _ name: String) -> some View {
        let on = model.language == id
        return Button { model.language = id; close() } label: {
            VStack(alignment: .leading, spacing: 3) {
                Text(word).font(.system(size: 17, weight: .black, design: .rounded)).lineLimit(1).minimumScaleFactor(0.6).padding(.horizontal, 10).padding(.bottom, 6).frame(maxWidth: .infinity).frame(height: 44)
                    .background(Bubble().fill(on ? model.look.accent : .white)).background(Bubble().stroke(.black.opacity(0.14), lineWidth: 1)).foregroundStyle(on ? model.look.ink : .black)
                HStack(spacing: 5) { FaceView(style: model.current, side: 22); Text(name).font(.system(size: 12.5, weight: on ? .bold : .medium)).lineLimit(1).minimumScaleFactor(0.75) }
            }.contentShape(Rectangle())
        }.buttonStyle(.plain).accessibilityElement(children: .ignore).accessibilityLabel(name).accessibilityAddTraits(on ? [.isButton, .isSelected] : .isButton)
    }
    private func act(_ t: String, _ icon: String, _ a: @escaping () -> Void) -> some View { Button { close(); DispatchQueue.main.async(execute: a) } label: { Label(t, systemImage: icon).font(.system(size: 12, weight: .semibold)).padding(.horizontal, 10).frame(maxWidth: .infinity, minHeight: 30, alignment: .leading).background(RoundedRectangle(cornerRadius: 9).fill(.black.opacity(0.06))).contentShape(Rectangle()) }.buttonStyle(.plain) }
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(L("language.title")).font(.system(size: 15, weight: .bold))
            ScrollView {
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 12), count: 2), alignment: .leading, spacing: 12) {
                    card("", say(Lang.match(Locale.preferredLanguages) ?? Lang.english), L("language.auto"))
                    ForEach(Lang.all) { l in card(l.id, say(l), l.file == nil || l.author.isEmpty ? l.name : "\(l.name) (\(l.author))") }
                }.padding(1)
            }.frame(height: min(330, CGFloat((Lang.all.count + 2) / 2) * 81 - 10))
            VStack(spacing: 6) {
                act(L("language.add"), "plus") { model.addLanguage() }; act(L("language.create"), "pencil") { model.createLanguage() }
                if Lang.now?.file != nil { act(L("language.remove"), "trash") { model.removeLanguage() } }
            }
        }.padding(16).frame(width: 316).background(model.look.card).foregroundStyle(.black).preferredColorScheme(.light)
    }
}

// ---- the menu in the menu bar
/// A card with cat ears.
private struct Ears: Shape {
    static let up: CGFloat = 24
    func path(in r: CGRect) -> Path {
        let y = r.minY + Self.up; var p = Path(roundedRect: CGRect(x: r.minX, y: y, width: r.width, height: r.height - Self.up), cornerRadius: 24)
        let ears: [(CGFloat, CGFloat, CGFloat)] = [(r.minX + 6, r.minX + 22, r.minX + 78), (r.maxX - 6, r.maxX - 22, r.maxX - 78)]
        for (a, tip, b) in ears {
            let base = y + 24, s: CGFloat = a < b ? 1 : -1
            let p1 = CGPoint(x: a - 6 * s, y: base), p2 = CGPoint(x: tip - 5 * s, y: r.minY + 7), p3 = CGPoint(x: tip + 7 * s, y: r.minY + 5), top = CGPoint(x: tip - 2 * s, y: r.minY - 4), p4 = CGPoint(x: b, y: base)
            let ear = Path { q in q.move(to: p1); q.addLine(to: p2); q.addQuadCurve(to: p3, control: top); q.addLine(to: p4); q.closeSubpath() }
            p = p.union(ear)
        }
        return p
    }
}
private struct FrameInfo: View {
    @ObservedObject var stats: FrameStats
    var body: some View {
        Text(stats.summary).font(.system(size: 11).monospacedDigit()).lineLimit(1)
    }
}

private struct MenuGallery: View {
    @ObservedObject var model: Model
    @ViewState private var centered: String?
    private var styles: [Style] { model.custom.reversed() + Style.builtins }

    private func arrow(_ forward: Bool) -> some View {
        Button {
            let all = styles
            let index = all.firstIndex { $0.id == (centered ?? model.selected) } ?? 0
            let next = min(all.count - 1, max(0, index + (forward ? 3 : -3)))
            withAnimation { centered = all[next].id }
        } label: {
            Image(systemName: forward ? "chevron.right" : "chevron.left")
                .font(.system(size: 12, weight: .bold)).foregroundStyle(model.look.soft)
                .frame(width: 23, height: 45).contentShape(Rectangle())
        }.buttonStyle(.plain).accessibilityLabel(L("menu.style") + (forward ? " →" : " ←"))
    }

    var body: some View {
        HStack(spacing: 2) {
            arrow(false)
            ScrollView(.horizontal, showsIndicators: false) {
                LazyHStack(spacing: 4) {
                    ForEach(styles) { s in
                        let selected = s.id == model.selected
                        Button { model.selected = s.id } label: {
                            Image(nsImage: Thumbs.image(s, 44)).frame(width: 44, height: 44)
                                .background(RoundedRectangle(cornerRadius: 12).fill(selected ? model.look.accent.opacity(0.25) : .black.opacity(0.05)))
                                .overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(selected ? model.look.accent : .clear, lineWidth: 1.5))
                        }.buttonStyle(.plain).id(s.id).help(s.title).accessibilityLabel(s.title)
                            .accessibilityAddTraits(selected ? .isSelected : [])
                    }
                }.scrollTargetLayout()
            }.frame(height: 46).scrollPosition(id: $centered, anchor: .center)
                .onChange(of: model.selected, initial: true) { _, id in centered = id }
            arrow(true)
        }.padding(.horizontal, 7)
    }
}

struct CatMenu: View {
    @ObservedObject var model: Model
    var yarnOut: Bool, throwYarn: () -> Void, customize: () -> Void, quit: () -> Void
    var hasYarn: (() -> Bool)? = nil
    static let edge: CGFloat = 18 // room for the shadow

    private var header: some View {
        HStack(spacing: 6) {
            Image(nsImage: Thumbs.image(model.current, 70)).frame(width: 70, height: 70)
                .opacity(model.enabled ? 1 : 0.45).accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 3) {
                Text("TinyTails").font(.system(size: 12, weight: .semibold)).foregroundStyle(model.look.soft)
                Text(model.current.title).font(.system(size: 17, weight: .bold, design: .rounded))
                    .lineLimit(1).minimumScaleFactor(0.7).help(model.current.title)
            }
            Spacer(minLength: 0)
            Toggle(isOn: $model.enabled) {
                Text(L(model.enabled ? "state.on" : "state.off")).font(.system(size: 12, weight: .semibold))
            }.toggleStyle(PlayToggle(look: model.look, style: model.current, plain: true))
                .accessibilityLabel("TinyTails").help("⌃⌥⌘C")
        }.padding(.leading, 8).padding(.trailing, 16).padding(.top, Ears.up).padding(.bottom, 4)
    }

    private var yarn: some View {
        let out = hasYarn?() ?? yarnOut
        return Button(action: throwYarn) {
            HStack(spacing: 10) {
                Ball(color: model.look == .yarn ? .hex("F3CB57") : Look.yarn.accent, side: 30)
                Text(L(out ? "menu.yarnAway" : "menu.yarnThrow"))
                    .font(.system(size: 13.5, weight: .bold)).lineLimit(2).multilineTextAlignment(.leading)
            }.padding(.horizontal, 10).frame(maxWidth: .infinity).frame(height: 44)
                .background(RoundedRectangle(cornerRadius: 14).fill(model.look.accent))
                .foregroundStyle(model.look.ink).contentShape(Rectangle())
        }.buttonStyle(.plain).disabled(!model.enabled).opacity(model.enabled ? 1 : 0.45)
    }

    var body: some View {
        let s = model.current, look = model.look
        VStack(spacing: 0) {
            header
            VStack(alignment: .leading, spacing: 10) {
                MenuGallery(model: model)
                Group {
                    ModePicker(model: model)
                    yarn
                    PlaySlider(label: L("cursor.size"), part: .size, look: look, style: s, range: 36...150, value: $model.size)
                    Toggle(isOn: Binding(get: { model.sounds }, set: { model.sounds = $0; model.sound(.meow) })) { Text(L("menu.sounds")).font(.system(size: 12.5, weight: .semibold)) }.toggleStyle(PlayToggle(look: look, style: s))
                    HStack {
                        Text("⌃⌥⌘C").font(.system(size: 12))
                        Spacer()
                        if model.enabled { FrameInfo(stats: model.stats) }
                    }.foregroundStyle(look.soft)
                    HStack(spacing: 8) {
                        foot(L("menu.customize"), "paintbrush.fill", customize).keyboardShortcut(",", modifiers: .command)
                        foot(L("menu.quit"), "power", quit).keyboardShortcut("q", modifiers: .command)
                    }
                }.padding(.horizontal, 16)
            }.padding(.vertical, 14).background(look.card)
        }.frame(width: 300).foregroundStyle(.black).background(look.page).clipShape(Ears())
            .background(Ears().fill(look.page).shadow(color: .black.opacity(0.35), radius: 9, y: 4))
            .overlay(Ears().stroke(.black.opacity(0.12), lineWidth: 1))
            .padding(Self.edge).preferredColorScheme(.light)
    }

    private func foot(_ t: String, _ icon: String, _ a: @escaping () -> Void) -> some View {
        Button(action: a) { HStack(spacing: 6) { Image(systemName: icon).font(.system(size: 11)); Text(t).font(.system(size: 12, weight: .semibold)).lineLimit(2).minimumScaleFactor(0.75).multilineTextAlignment(.leading) }.padding(.horizontal, 6).frame(maxWidth: .infinity).frame(height: 36).background(RoundedRectangle(cornerRadius: 12).fill(.black.opacity(0.07))).contentShape(Rectangle()) }.buttonStyle(.plain)
    }
}

/// Holds the menu under the icon, and closes it when you click anywhere else.
final class MenuPanel: NSPanel {
    private var eyes: [Any] = [], gone: (() -> Void)?
    override var canBecomeKey: Bool { true }
    private static func holding(_ p: CGPoint) -> NSScreen? { NSScreen.screens.first { $0.frame.contains(p) } }
    static func screen(_ r: CGRect) -> CGRect { (holding(CGPoint(x: r.midX, y: r.midY)) ?? NSScreen.main)?.visibleFrame ?? .zero }
    /// Where the icon is. macOS sometimes says it is off the screen; then it is where the mouse just clicked.
    private static func place(_ b: NSStatusBarButton) -> CGRect {
        let r = b.window?.convertToScreen(b.convert(b.bounds, to: nil)) ?? .zero; if holding(CGPoint(x: r.midX, y: r.midY)) != nil { return r }
        let m = NSEvent.mouseLocation, s = (holding(m) ?? NSScreen.main)?.visibleFrame ?? .zero; return CGRect(x: m.x - 14, y: s.maxY, width: 28, height: 24)
    }
    init<V: View>(_ v: V, under b: NSStatusBarButton, gone: @escaping () -> Void) {
        let h = NSHostingView(rootView: v), z = h.fittingSize, at = MenuPanel.place(b), s = MenuPanel.screen(at)
        super.init(contentRect: CGRect(x: max(s.minX - 8, min(s.maxX - z.width + 8, at.midX - z.width / 2)), y: min(at.minY, s.maxY) - z.height + CatMenu.edge - 3, width: z.width, height: z.height), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        self.gone = gone; contentView = h; isOpaque = false; backgroundColor = .clear; hasShadow = false; level = .popUpMenu; isReleasedWhenClosed = false; collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        let clicks: NSEvent.EventTypeMask = [.leftMouseDown, .rightMouseDown]
        if let m = NSEvent.addGlobalMonitorForEvents(matching: clicks, handler: { [weak self] _ in if !at.contains(NSEvent.mouseLocation) { self?.close() } }) { eyes.append(m) }
        if let m = NSEvent.addLocalMonitorForEvents(matching: clicks, handler: { [weak self, weak b] e in if let self, e.window !== self, e.window !== b?.window { self.close() }; return e }) { eyes.append(m) }
    }
    override func cancelOperation(_ sender: Any?) { close() }
    override func close() { guard gone != nil else { return }; eyes.forEach(NSEvent.removeMonitor); eyes = []; super.close(); let g = gone; gone = nil; g?() }
}
