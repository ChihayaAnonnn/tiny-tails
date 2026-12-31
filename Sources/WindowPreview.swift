import Foundation

/// Replays a drag, a hard stop, a reversal and a release through the desktop controller.
final class WindowPreview {
    let pet: AutonomousController
    let edge: WindowEdge
    private(set) var window = CGRect.zero
    private let id: String, power: Power
    private let rim: CGFloat = 101
    private var elapsed = 0.0

    init(style: Style, edge: WindowEdge) {
        id = style.id
        power = style.power
        self.edge = edge
        let k: CGFloat = edge.vertical ? 0.61 : 0.72
        let x = CGFloat(originU.x) - WindowAnchor.dragX * k
        let start: CGPoint
        switch edge {
        case .top: start = CGPoint(x: x, y: rim + WindowAnchor.above * k)
        case .bottom: start = CGPoint(x: x, y: rim - WindowAnchor.below * k)
        case .left: start = CGPoint(x: 78, y: 76)
        case .right: start = CGPoint(x: CGFloat(canvasW) - 78, y: 76)
        }
        pet = AutonomousController(start: start)
        pet.size = k
        pet.anim.heading = edge.vertical ? edge.facing : edge == .left ? -0.45 : -.pi + 0.45
        pet.anim.species = style.animal
    }

    /// Keep a live colour edit moving. A new animal starts with fresh springs.
    func matches(_ style: Style) -> Bool {
        id == style.id && power == style.power && pet.anim.species == style.animal
    }

    func step(_ dt: Double, outline: Double) {
        elapsed = (elapsed + dt).truncatingRemainder(dividingBy: 4.6)
        let forward = CGFloat(max(0, min(1, (elapsed - 0.52) / 0.94)))
        let reverse = CGFloat(smooth(Float((elapsed - 1.92) / 1.06)))
        let reset = CGFloat(smooth(Float((elapsed - 3.88) / 0.7)))
        if edge.vertical {
            let travel = 40 * forward * forward - 47 * reverse + 7 * reset
            let bottom = edge == .top ? rim - 44 - travel : rim + travel
            window = CGRect(x: (CGFloat(canvasW) - 94) / 2, y: bottom, width: 94, height: 44)
        } else {
            let x = 127 + 52 * forward * forward - 62 * reverse + 10 * reset
            window = CGRect(x: edge == .left ? x : CGFloat(canvasW) - x - 56, y: 65, width: 56, height: 84)
        }
        pet.outlineWidth = CGFloat(outline)
        let sample = WindowSample(id: 1, frame: window)
        let stage = CGRect(x: 0, y: 0, width: CGFloat(canvasW), height: CGFloat(canvasH))
        pet.step(dt, elapsed < 3.46 ? sample : nil, stage)
    }
}
