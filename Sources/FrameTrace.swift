import Foundation
import QuartzCore
import Metal

/// Optional desktop timings. Completed GPU frames may arrive out of order.
final class FrameTrace: @unchecked Sendable {
    private let writer = DispatchQueue(label: "TinyTails.frameTrace", qos: .utility)
    private let file: FileHandle
    private var remaining = 60_000

    init?() {
        guard CommandLine.arguments.contains("--frame-trace") else { return nil }
        let url = Store.folder.appendingPathComponent("frames.csv")
        do {
            try Data("start_us,path,pet_us,pet_gpu_us\n".utf8).write(to: url, options: .atomic)
            file = try FileHandle(forWritingTo: url)
            try file.seekToEnd()
        } catch { return nil }
    }

    func record(_ start: Double, path: String, buffer: MTLCommandBuffer? = nil) {
        let cpu = Int((CACurrentMediaTime() - start) * 1e6)
        let prefix = "\(Int(start * 1e6)),\(path),\(cpu),"
        guard let buffer else { append(prefix); return }
        buffer.addCompletedHandler { [self] command in
            let gpu = command.gpuEndTime - command.gpuStartTime
            append(prefix + (gpu > 0 && command.status == .completed ? String(Int(gpu * 1e6)) : ""))
        }
    }

    private func append(_ row: String) {
        writer.async { [self] in
            guard remaining > 0 else { return }
            do { try file.write(contentsOf: Data((row + "\n").utf8)); remaining -= 1 }
            catch { remaining = 0 }
        }
    }
}
