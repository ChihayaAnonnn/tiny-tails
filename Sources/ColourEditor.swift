import SwiftUI

/// HEX and RGB fields can hold an incomplete entry while the preview keeps
/// the last valid colour. Nothing is written to the profile until Apply.
struct ColourDraft {
    private(set) var hex = "000000"
    private(set) var fields = ["", "", "", ""]
    private(set) var invalid: Int?
    private(set) var hue: CGFloat = 0, saturation: CGFloat = 0, brightness: CGFloat = 0
    var valid: Bool { invalid == nil }

    init(_ initial: String) {
        select(Self.normalized(initial) ?? "000000")
    }

    private static func normalized(_ text: String) -> String? {
        guard text.utf8.count == 6, text.allSatisfy(\.isHexDigit), UInt32(text, radix: 16) != nil else { return nil }
        return text.uppercased()
    }

    func withRecent(_ previous: [String]) -> [String] {
        var values = [hex]
        for entry in previous {
            guard let colour = Self.normalized(entry), !values.contains(colour) else { continue }
            values.append(colour)
            if values.count == 8 { break }
        }
        return values
    }

    mutating func edit(_ index: Int, _ text: String) {
        fields[index] = text
        invalid = index
        if index == 0 {
            var input = text.trimmingCharacters(in: .whitespacesAndNewlines)
            if input.hasPrefix("#") { input.removeFirst() }
            if let value = Self.normalized(input) { select(value, editing: index) }
        } else {
            let channels = fields.dropFirst().compactMap { field -> UInt8? in
                guard field.utf8.allSatisfy({ (48...57).contains($0) }) else { return nil }
                return UInt8(field)
            }
            if channels.count == 3 {
                select(channels.map { String(format: "%02X", $0) }.joined(), editing: index)
            }
        }
    }

    mutating func select(_ value: String, editing index: Int? = nil) {
        guard let value = Self.normalized(value) else { return }
        let c = NSColor(hex: value)
        if c.saturationComponent > 0 { hue = c.hueComponent }
        saturation = c.saturationComponent
        brightness = c.brightnessComponent
        update(value, editing: index)
    }

    mutating func setHSV(_ h: CGFloat, _ s: CGFloat, _ v: CGFloat) {
        hue = min(1, max(0, h))
        saturation = min(1, max(0, s))
        brightness = min(1, max(0, v))
        update(NSColor(hue: hue, saturation: saturation, brightness: brightness, alpha: 1).hex)
    }

    private mutating func update(_ value: String, editing index: Int? = nil) {
        hex = value
        invalid = nil
        let rgb = UInt32(value, radix: 16) ?? 0
        let values = ["#" + hex, String(rgb >> 16), String((rgb >> 8) & 255), String(rgb & 255)]
        for i in fields.indices where i != index { fields[i] = values[i] }
    }
}

struct Swatches: View {
    @ObservedObject var model: Model
    let label: String, key: WritableKeyPath<Style, String>
    @ViewState private var editing = false
    private static let all = ["050505", "FFFFFF", "8A5A3C", "F08A2C", "F3CB57", "D8382E", "F2A0B5", "8E4FD0", "3E86D0"]
    static let hues = (0...6).map { Color(hue: Double($0) / 6, saturation: 1, brightness: 1) }

    var body: some View {
        let hex = model.current[keyPath: key]
        VStack(alignment: .leading, spacing: 5) {
            Text(label).font(.system(size: 12.5, weight: .semibold))
            HStack(spacing: 4) {
                Button { editing = true } label: {
                    ZStack {
                        Circle().fill(AngularGradient(colors: Self.hues, center: .center))
                        Circle().fill(Color.hex(hex)).padding(5).overlay(Circle().stroke(.white, lineWidth: 1.5).padding(5))
                    }.frame(width: 27, height: 27)
                }.buttonStyle(.plain).help(L("edit.anyColour"))
                    .accessibilityLabel(label + " · " + L("edit.anyColour"))
                    .sheet(isPresented: $editing) { ColourEditor(model: model, title: label, key: key) }
                ForEach(Self.all, id: \.self) { h in
                    let on = h.caseInsensitiveCompare(hex) == .orderedSame
                    Button { model.edit { $0[keyPath: key] = h } } label: {
                        Group {
                            if model.look == .yarn { Ball(color: .hex(h), side: 24) }
                            else { Circle().fill(Color.hex(h)).overlay(Circle().stroke(.black.opacity(0.18))).frame(width: 24, height: 24) }
                        }.padding(1).overlay { if on { Circle().stroke(.black, lineWidth: 2).padding(-2) } }
                    }.buttonStyle(.plain).accessibilityLabel("\(label) #\(h)").accessibilityAddTraits(on ? .isSelected : [])
                }
            }
        }
    }
}

private struct ColourEditor: View {
    @ObservedObject var model: Model
    let title: String, key: WritableKeyPath<Style, String>
    @ViewState private var original: Style
    @ViewState private var draft: ColourDraft
    @ViewState private var portrait: NSImage?
    @Environment(\.dismiss) private var dismiss
    @FocusState private var focus: Bool
    private static let names = ["HEX", "R", "G", "B"]

    init(model: Model, title: String, key: WritableKeyPath<Style, String>) {
        self.model = model
        self.title = title
        self.key = key
        _original = State(initialValue: model.current)
        _draft = State(initialValue: ColourDraft(model.current[keyPath: key]))
    }

    private var field: some View {
        GeometryReader { g in
            let h = Color(hue: Double(draft.hue), saturation: 1, brightness: 1)
            ZStack {
                LinearGradient(colors: [.white, h], startPoint: .leading, endPoint: .trailing)
                LinearGradient(colors: [.black.opacity(0), .black], startPoint: .top, endPoint: .bottom)
                Circle().stroke(.white, lineWidth: 2).frame(width: 12, height: 12)
                    .shadow(radius: 2).position(x: draft.saturation * g.size.width, y: (1 - draft.brightness) * g.size.height)
            }.clipShape(RoundedRectangle(cornerRadius: 7)).contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0).onChanged { d in
                    focus = true
                    draft.setHSV(draft.hue, d.location.x / g.size.width, 1 - d.location.y / g.size.height)
                })
        }.frame(height: 148).focusable(interactions: .edit).focused($focus)
            .onMoveCommand { direction in
                let dx: CGFloat = direction == .right ? 0.01 : direction == .left ? -0.01 : 0
                let dy: CGFloat = direction == .up ? 0.01 : direction == .down ? -0.01 : 0
                draft.setHSV(draft.hue, draft.saturation + dx, draft.brightness + dy)
            }.help(L("colour.sv")).accessibilityLabel(L("colour.sv"))
    }

    private var preview: some View {
        VStack(spacing: 8) {
            Image(nsImage: portrait ?? NSImage()).frame(width: 112, height: 112)
            HStack(spacing: 6) {
                RoundedRectangle(cornerRadius: 6).fill(Color.hex(draft.hex))
                    .overlay(RoundedRectangle(cornerRadius: 6).stroke(.black.opacity(0.12)))
                ColorPicker(L("edit.anyColour"), selection: Binding(get: { Color.hex(draft.hex) }, set: { draft.select(NSColor($0).hex) }), supportsOpacity: false)
                    .labelsHidden()
            }.frame(width: 112, height: 28)
        }.task(id: draft.hex) {
            // Coalesce rapid changes without filling the gallery thumbnail cache.
            await Task.yield()
            guard !Task.isCancelled else { return }
            var sample = original
            sample[keyPath: key] = draft.hex
            portrait = Thumbs.draw(sample, 112)
        }
    }

    private var inputs: some View {
        HStack(spacing: 8) {
            ForEach(Self.names.indices, id: \.self) { i in
                let name = Self.names[i]
                VStack(alignment: .leading, spacing: 5) {
                    Text(name).font(.system(size: 12, weight: .medium)).foregroundStyle(model.look.soft)
                    TextField(name, text: Binding(get: { draft.fields[i] }, set: { draft.edit(i, $0) }))
                        .font(.system(size: 13).monospacedDigit()).textFieldStyle(.roundedBorder)
                        .overlay { if draft.invalid == i { RoundedRectangle(cornerRadius: 5).stroke(.red) } }
                }.frame(width: i == 0 ? 112 : 76)
            }
        }
    }

    private var recent: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(L("colour.recent")).font(.system(size: 12)).foregroundStyle(model.look.soft)
            HStack(spacing: 9) {
                ForEach(Array(model.recentColours.prefix(8).enumerated()), id: \.offset) { _, hex in
                    Button { draft.select(hex) } label: {
                        RoundedRectangle(cornerRadius: 8).fill(Color.hex(hex))
                            .frame(width: 32, height: 32)
                            .overlay(RoundedRectangle(cornerRadius: 8).stroke(.black.opacity(0.18)))
                    }.buttonStyle(.plain).help("#" + hex).accessibilityLabel("#" + hex)
                }
            }
        }
    }

    private func apply() {
        guard draft.valid, model.current == original else { return }
        model.recentColours = draft.withRecent(model.recentColours)
        model.edit { $0[keyPath: key] = draft.hex }
        dismiss()
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text(title).font(.system(size: 17, weight: .bold))
            HStack(spacing: 16) { field; preview }
            VStack(spacing: 2) {
                Capsule().fill(LinearGradient(colors: Swatches.hues, startPoint: .leading, endPoint: .trailing)).frame(height: 8)
                Slider(value: Binding(get: { draft.hue }, set: { draft.setHSV($0, draft.saturation, draft.brightness) }), in: 0...1) {
                    Text(L("colour.hue"))
                }.labelsHidden()
            }
            inputs
            if !model.recentColours.isEmpty { recent }
            HStack {
                Spacer()
                Button(L("colour.cancel")) { dismiss() }.keyboardShortcut(.cancelAction)
                Button(L("colour.apply"), action: apply).keyboardShortcut(.defaultAction)
                    .disabled(!draft.valid || model.current != original)
            }
        }.padding(22).frame(width: 408).background(model.look.card)
            .preferredColorScheme(.light).tint(model.look.accent)
    }
}
