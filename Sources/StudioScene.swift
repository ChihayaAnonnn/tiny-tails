import SwiftUI

/// The sky, hills and flowers stay still behind the Metal stage.
struct StudioScene: View {
    let look: Look

    var body: some View {
        let yarn = look == .yarn
        Canvas { context, size in
            let w = size.width, h = size.height
            func oval(_ x: CGFloat, _ y: CGFloat, _ r: CGFloat, _ colour: Color) {
                let rect = CGRect(x: x - r, y: y - r, width: r * 2, height: r * 2)
                context.fill(Path(ellipseIn: rect), with: .color(colour))
            }
            func cloud(_ x: CGFloat, _ y: CGFloat, _ scale: CGFloat) {
                var p = Path()
                p.move(to: .zero)
                p.addCurve(to: CGPoint(x: 8, y: -14), control1: CGPoint(x: -7, y: -2), control2: CGPoint(x: -5, y: -15))
                p.addCurve(to: CGPoint(x: 53, y: -15), control1: CGPoint(x: 14, y: -37), control2: CGPoint(x: 46, y: -39))
                p.addCurve(to: CGPoint(x: 76, y: 0), control1: CGPoint(x: 64, y: -20), control2: CGPoint(x: 78, y: -11))
                let at = CGAffineTransform(translationX: x * w, y: y * h).scaledBy(x: scale, y: scale)
                context.fill(p.applying(at), with: .color(.white.opacity(0.68)))
            }
            let sun = min(w, h) * 0.09
            oval(w * 0.79, h * 0.32, sun, .white.opacity(0.7))
            oval(w * 0.79, h * 0.32, max(0, sun - 5), Color.hex("FFD08D").opacity(0.7))
            cloud(0.77, 0.39, 0.92)
            cloud(0.08, 0.36, 0.74)
            cloud(0.26, 0.28, 0.38)
            cloud(0.92, 0.52, 0.6)

            var hills = context
            hills.scaleBy(x: w / 520, y: h / 440)
            func hill(_ left: CGFloat, _ right: CGFloat, _ c1: CGPoint, _ c2: CGPoint, _ rose: String, _ gold: String) {
                var p = Path()
                p.move(to: CGPoint(x: 0, y: left))
                p.addCurve(to: CGPoint(x: 520, y: right), control1: c1, control2: c2)
                p.addLine(to: CGPoint(x: 520, y: 440))
                p.addLine(to: CGPoint(x: 0, y: 440))
                hills.fill(p, with: .color(.hex(yarn ? rose : gold)))
            }
            hill(215, 440, CGPoint(x: 98, y: 192), CGPoint(x: 228, y: 296), "FBCDC9", "F5D89D")
            hill(319, 222, CGPoint(x: 208, y: 343), CGPoint(x: 407, y: 185), "F8BCBC", "E2CF88")
            hill(259, 284, CGPoint(x: 109, y: 235), CGPoint(x: 262, y: 354), "FDE0D7", "F8EAC0")
            hill(385, 324, CGPoint(x: 157, y: 314), CGPoint(x: 350, y: 280), "FFD1CC", "E9DA9E")
            hill(339, 360, CGPoint(x: 116, y: 387), CGPoint(x: 289, y: 394), "F9BEBE", "E0CA81")

            func flower(_ x: CGFloat, _ y: CGFloat, _ radius: CGFloat) {
                for i in 0..<5 {
                    let angle = CGFloat(i) * .pi * 0.4
                    oval(x * w + cos(angle) * radius, y * h + sin(angle) * radius, radius * 0.76, .hex("FFFDF4"))
                }
                oval(x * w, y * h, radius * 0.6, .hex("ED9950"))
            }
            flower(0.09, 0.78, 4)
            flower(0.145, 0.81, 2.5)
            flower(0.86, 0.84, 4)
            flower(0.92, 0.8, 3)
            flower(0.23, 0.92, 3)
            flower(0.74, 0.91, 2.5)
        }
        .background(LinearGradient(colors: [.hex(yarn ? "FFDFE1" : "FFE4A8"), .hex("FFFAF0")], startPoint: .top, endPoint: .bottom))
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }
}
