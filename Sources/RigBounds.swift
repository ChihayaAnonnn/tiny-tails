import Foundation
import simd

/// Mirrors the Metal Prim layout. The boxes store outward extents (-x, -y, x, y).
struct BoundedPrim {
    var prim: Prim
    var box, footprint: SIMD4<Float>
}

struct RigBounds {
    static let capacity = 100
    var prims: [BoundedPrim] = []
    var shadow = SIMD4<Float>(1, 1, -1, -1)
    var x = 0, y = 0, width = 0, height = 0

    init(_ f: RigFrame, width w: Int, height h: Int, scale: Float, offset: V2 = .zero) {
        guard !f.prims.isEmpty, scale > 0 else { return }
        typealias Vec = SIMD4<Float>
        func disc(_ x: Float, _ y: Float, _ r: Float) -> Vec { Vec(r - x, r - y, r + x, r + y) }
        // Mirror the shader's smooth union. A plain union can cut off soft joins.
        func merge(_ a: Vec, _ b: Vec, _ k: Float) -> Vec {
            let outer = simd_max(a, b)
            guard k >= 0.01 else { return outer }
            let overlap = simd_max(Vec(repeating: k) - simd_abs(a - b), .zero)
            return outer + overlap * overlap * (0.25 / k)
        }

        let casts = f.u.p3.x > 0
        var body = Vec(repeating: -.infinity), ground = body
        prims.reserveCapacity(min(Self.capacity, f.prims.count))
        for var p in f.prims.prefix(Self.capacity) {
            p.a -= Vec(offset.x, offset.y, 0, 0)
            p.b -= Vec(offset.x, offset.y, 0, 0)
            p.sh -= Vec(offset.x, offset.y, offset.x, offset.y)
            let box = simd_max(disc(p.a.x, p.a.y, p.a.w), disc(p.b.x, p.b.y, p.b.w))
            body = merge(body, box, p.up.w)
            var footprint = Vec.zero
            if casts {
                footprint = simd_max(disc(p.sh.x, p.sh.y * 2.1, p.a.w * 0.85),
                                     disc(p.sh.z, p.sh.w * 2.1, p.b.w * 0.85))
                ground = merge(ground, footprint, 6)
            }
            prims.append(BoundedPrim(prim: p, box: box, footprint: footprint))
        }
        body += Vec(repeating: max(0, f.u.p1.y) + max(3.5, 0.65 / scale))
        if casts {
            ground = (ground + Vec(repeating: 9)) / Vec(1, 2.1, 1, 2.1)
            shadow = Vec(-ground.x - 1, -ground.y - 1, ground.z + 1, ground.w + 1)
            body = simd_max(body, ground)
        }

        // Account for subpixel taps and leave complete 2x2 quads for fwidth.
        func low(_ v: Float, _ limit: Int) -> Int { min(limit, max(0, Int(floor(v - 1)) & ~1)) }
        func high(_ v: Float, _ limit: Int) -> Int { min(limit, max(0, (Int(ceil(v + 1)) + 1) & ~1)) }
        let pixels = body * scale
        x = low(-pixels.x, w); y = low(Float(h) - pixels.w, h)
        width = max(0, high(pixels.z, w) - x)
        height = max(0, high(Float(h) + pixels.y, h) - y)
    }
}
