import AVFoundation

/// Short sounds for what the cat does. The files are made by promo/sound.py.
final class Sounds {
    static let shared = Sounds()
    static let names = ["tap", "tap2", "roll", "purr", "fall"] + Animal.allCases.map { "voice-\($0.rawValue)" }

    static func name(_ a: Act, _ animal: Animal) -> String? {
        switch a {
        case .leftPaw, .bothPaws: return "tap"
        case .rightPaw: return "tap2"
        case .purr where animal.bodyPlan == .biped: return "voice-\(animal.rawValue)"
        case .roll, .purr, .fall: return a.rawValue
        case .meow: return "voice-\(animal.rawValue)"
        default: return nil
        }
    }

    private let queue = DispatchQueue(label: "sounds", qos: .userInteractive)   // waking the speakers must never stall the cat
    private var players: [String: [AVAudioPlayer]] = [:]
    private var session = UUID()
    private let lock = NSLock()

    func play(_ a: Act, _ animal: Animal, volume: Double) {
        guard let n = Self.name(a, animal) else { return }
        let token = lock.withLock { session }
        queue.async { _ = self.start(n, Float(volume), token: token) }
    }
    func stop() {
        lock.withLock { session = UUID() }
        queue.async {
            for group in self.players.values {
                for p in group where p.isPlaying { p.stop(); p.currentTime = 0 }
            }
        }
    }
    /// For the tests: loads and plays every sound silently, and returns the ones that failed.
    func broken() -> [String] { queue.sync { Self.names.filter { !start($0, 0) } } }

    private func start(_ n: String, _ volume: Float, token: UUID? = nil) -> Bool {
        if players[n] == nil {
            guard let u = Bundle.main.url(forResource: n, withExtension: "wav", subdirectory: "Sounds") else { return false }
            players[n] = (0..<(n.hasPrefix("tap") ? 4 : 1)).compactMap { _ in try? AVAudioPlayer(contentsOf: u) }
        }
        guard let l = players[n], let p = l.first(where: { !$0.isPlaying }) ?? l.first else { return false }
        if let token, lock.withLock({ token != session }) { return false }
        if p.isPlaying { if l.count == 1, p.currentTime < 0.45 { return true }; p.currentTime = 0 }   // holding a volume key must not stutter
        p.volume = volume
        return p.play()
    }
}
