import SwiftUI

// Use the property wrapper even when the SDK also declares a State macro
// whose SwiftUIMacros plug-in is absent from Command Line Tools.
typealias ViewState<Value> = SwiftUI.State<Value>

struct Pill: ButtonStyle {
    let look: Look
    var fill: Color? = nil
    func makeBody(configuration c: Configuration) -> some View {
        c.label.font(.system(size: 12, weight: .medium)).lineLimit(1).fixedSize()
            .padding(.horizontal, 12).frame(height: 28)
            .background(Capsule().fill(fill ?? look.card)).overlay(Capsule().fill(.black.opacity(c.isPressed ? 0.12 : 0)))
            .foregroundStyle(.black).contentShape(Capsule())
    }
}

enum Thumbs {
    private static var cache: [String: NSImage] = [:]
    static func image(_ s: Style, _ side: CGFloat = 72, expression: Act? = nil) -> NSImage {
        var k = s; k.id = ""; k.name = ""
        let key = "\(expression?.rawValue ?? "") \(side) \(k)"; if let i = cache[key] { return i }
        if cache.count > 220 { cache.removeAll() }
        let i = draw(s, side, expression: expression)
        cache[key] = i; return i
    }
    static func draw(_ s: Style, _ side: CGFloat, expression: Act? = nil) -> NSImage {
        let image: CGImage?
        if let expression {
            image = Still.robotImage(s, px: 2 * side, expression: expression)
        } else if s.animal == .eous {
            image = Still.robotImage(s, px: 2 * side, crop: .gallery)
        } else {
            let crop = s.animal == .picture ? CGRect(x: 52, y: 40, width: 136, height: 136) : CGRect(x: 52, y: 38, width: 142, height: 142)
            image = Still.image(s, heading: -2.2, scale: 2 * side / crop.width, crop: crop)
        }
        return image.map { NSImage(cgImage: $0, size: NSSize(width: side, height: side)) } ?? NSImage()
    }
}

struct Studio: View {
    @ObservedObject var model: Model
    @StateObject var stage = Stage()
    @ViewState var tab = CommandLine.arguments.contains("--cursortab") ? 5 : 0
    @ViewState private var confirmDelete: Style?
    @ViewState private var speaking = false

    var body: some View {
        VStack(spacing: 12) {
            header
            GeometryReader { g in
                HStack(spacing: 14) {
                    gallery.frame(width: min(222, max(154, g.size.width * 0.174)))
                    VStack(spacing: 12) {
                        preview
                        actions
                    }
                    Settings(model: model, stage: stage, tab: $tab)
                        .frame(width: min(434, max(344, g.size.width * 0.335)))
                }
            }
        }
        .padding(16).frame(minWidth: 930, minHeight: 610)
        .background(model.look.page).preferredColorScheme(.light).tint(model.look.accent)
        .onChange(of: model.current, initial: true) { _, style in stage.sync(style, mode: model.mode) }
        .onChange(of: model.mode) { _, mode in stage.sync(model.current, mode: mode) }
        .onChange(of: model.toy) { _, toy in if toy != .none { play(.play, sound: false) } }
        .confirmationDialog(L("delete.ask", ["name": confirmDelete?.name ?? ""]), isPresented: Binding(get: { confirmDelete != nil }, set: { if !$0 { confirmDelete = nil } })) {
            Button(L("delete.title"), role: .destructive) { if let s = confirmDelete { model.remove(s) }; confirmDelete = nil }
        } message: { Text(L("delete.warning")) }
    }

    private var header: some View {
        HStack(spacing: 10) {
            StudioBadge(style: model.current, look: model.look).equatable()
            Text("TinyTails").font(.system(size: 17, weight: .bold))
            Spacer()
            looks
            languages
            Toggle(isOn: $model.enabled) {
                Text(L(model.enabled ? "state.on" : "state.off")).font(.system(size: 13, weight: .semibold))
            }.toggleStyle(PlayToggle(look: model.look, style: model.current, plain: true))
                .accessibilityLabel("TinyTails").help("⌃⌥⌘C")
        }.padding(.horizontal, 4)
    }

    private var preview: some View {
        let s = model.current
        return ZStack {
            StudioScene(look: model.look)
            GeometryReader { g in
                let k = min(g.size.width / CGFloat(canvasW), max(0, g.size.height - 70) / 189, 540 / CGFloat(canvasH))
                Group {
                    if CommandLine.arguments.contains("--langsheet"), let image = Still.image(s, scale: 2) {
                        Image(decorative: image, scale: 2).resizable()
                    } else {
                        StageView(stage: stage, model: model)
                    }
                }.frame(width: CGFloat(canvasW) * k, height: CGFloat(canvasH) * k)
                 .position(x: g.size.width / 2, y: g.size.height / 2 + 4)
            }
            VStack {
                HStack(spacing: 8) {
                    VStack(alignment: .leading, spacing: 3) {
                        Text(s.title).font(.system(size: 23, weight: .bold, design: .rounded)).help(s.title)
                        Text(s.animal.bodyPlan == .quadruped ? s.animal.label + " · " + s.pattern.label : s.animal.label)
                            .font(.system(size: 12)).foregroundStyle(model.look.soft)
                    }.lineLimit(1).minimumScaleFactor(0.8)
                    Spacer(minLength: 0)
                    Button { model.duplicate() } label: { Label(L("gallery.copy"), systemImage: "plus.square.on.square") }
                        .buttonStyle(Pill(look: model.look))
                    if !s.isBuiltin {
                        Button { confirmDelete = s } label: { Image(systemName: "trash") }
                            .buttonStyle(Pill(look: model.look)).help(L("gallery.delete")).accessibilityLabel(L("gallery.delete"))
                    }
                }
                Spacer()
                Label(L("stage.turn"), systemImage: "arrow.triangle.2.circlepath")
                    .font(.system(size: 12, weight: .medium)).foregroundStyle(model.look.soft)
                    .allowsHitTesting(false)
            }.padding(16)
        }.clipShape(RoundedRectangle(cornerRadius: 16))
    }

    private func play(_ a: Act, sound: Bool = true) {
        stage.anim.species = model.current.animal
        stage.anim.toys = model.toy
        stage.play(a)
        if sound { model.sound(a) }
    }

    private var actions: some View {
        let s = model.current
        let columns = Array(repeating: GridItem(.flexible(), spacing: 5), count: 6)
        return LazyVGrid(columns: columns, spacing: 5) {
            ForEach(Act.allCases) { a in
                let hero = a == .bothPaws && s.animal.bodyPlan == .quadruped && s.power != .none
                let title = a.title(for: s.animal)
                let hint = hero ? title + " · " + s.power.label : title
                Button { play(a) } label: {
                    ActionLabel(title: title, icon: a.symbol(for: s.animal), look: model.look, selected: stage.demo == nil && stage.act == a)
                }.buttonStyle(.plain).help(hint).accessibilityHint(hint)
            }
            Button { stage.bones.toggle() } label: {
                ActionLabel(title: L("stage.bones"), icon: "cube", look: model.look, selected: stage.bones && s.animal != .picture)
            }.buttonStyle(.plain).help(L("stage.bones"))
                .disabled(s.animal == .picture).opacity(s.animal == .picture ? 0.45 : 1)
        }.padding(9).background(RoundedRectangle(cornerRadius: 16).fill(model.look.card))
    }

    /// Which way the settings look and move.
    private var looks: some View {
        HStack(spacing: 2) {
            ForEach(Look.allCases) { k in
                let selected = model.look == k
                let title = L("look.title") + ": " + L("look.\(k.rawValue)")
                let fill: Color = selected ? .white : .clear
                let shade: Color = .black.opacity(selected ? 0.2 : 0)
                Button { withAnimation(.easeOut(duration: 0.15)) { model.look = k } } label: {
                    Group {
                        if k == .yarn { Ball(side: 22) }
                        else { BitView(part: .ears, f: 0.8, style: model.current, side: 24) }
                    }
                    .frame(width: 36, height: 28)
                    .background(Capsule().fill(fill).shadow(color: shade, radius: 1.5, y: 0.5))
                    .contentShape(Capsule())
                }
                .buttonStyle(.plain).help(title).accessibilityLabel(title)
                .accessibilityAddTraits(selected ? .isSelected : [])
            }
        }.padding(2).background(Capsule().fill(.black.opacity(0.08)))
    }

    /// The character says hello in the selected language.
    private var languages: some View {
        Button { speaking.toggle() } label: {
            HStack(spacing: 6) {
                Text(L(model.current.animal.greetingKey)).font(.system(size: 11.5, weight: .black, design: .rounded)).lineLimit(1).padding(.horizontal, 9).padding(.bottom, 6).frame(height: 28).background(Bubble().fill(.white)).background(Bubble().stroke(.black.opacity(0.14), lineWidth: 1)).offset(y: 2)
                Text(Lang.now?.name ?? "English").font(.system(size: 13, weight: .semibold)).lineLimit(1).frame(maxWidth: 110)
            }.fixedSize().contentShape(Rectangle())
        }.buttonStyle(.plain).foregroundStyle(.black).padding(.horizontal, 6).accessibilityLabel(L("language.title") + ": " + (Lang.now?.name ?? "English"))
        .popover(isPresented: $speaking, arrowEdge: .bottom) { LanguagePicker(model: model) { speaking = false } }
    }

    private var gallery: some View {
        let styles = model.custom.reversed() + Style.builtins
        return VStack(spacing: 10) {
            HStack {
                Text(L("gallery.title")).font(.system(size: 16, weight: .bold))
                Text(String(styles.count)).foregroundStyle(model.look.soft)
                Spacer()
            }.padding(.horizontal, 8)
            ScrollViewReader { sc in
                ScrollView {
                    LazyVStack(spacing: 4) {
                        ForEach(styles) { s in
                            let selected = s.id == model.selected
                            Button { model.selected = s.id } label: {
                                HStack(spacing: 4) {
                                    Image(nsImage: Thumbs.image(s, 44)).frame(width: 44, height: 44)
                                    Text(s.title).font(.system(size: 12, weight: selected ? .bold : .medium))
                                        .lineLimit(1).minimumScaleFactor(0.8)
                                    Spacer(minLength: 0)
                                }.padding(3)
                                    .foregroundStyle(selected ? model.look.ink : .black)
                                    .background(RoundedRectangle(cornerRadius: 11).fill(selected ? model.look.accent : .clear))
                                    .contentShape(Rectangle())
                            }.buttonStyle(.plain).id(s.id).help(s.title).accessibilityLabel(s.title)
                                .accessibilityAddTraits(selected ? .isSelected : [])
                        }
                    }
                }.onAppear {
                    let first = CommandLine.arguments.contains("--film") ? "voltpaw" : model.selected
                    DispatchQueue.main.async { sc.scrollTo(first, anchor: .center) }
                }
                .onChange(of: model.selected) { _, n in withAnimation { sc.scrollTo(n) } }
            }
            Button { model.add(.random()) } label: {
                Label(L("gallery.surprise"), systemImage: "shuffle")
                    .font(.system(size: 12, weight: .semibold)).lineLimit(1).minimumScaleFactor(0.75)
                    .frame(maxWidth: .infinity).frame(height: 32)
                    .background(Capsule().fill(model.look.tile)).contentShape(Capsule())
            }.buttonStyle(.plain)
        }.padding(.horizontal, 9).padding(.vertical, 12)
            .background(RoundedRectangle(cornerRadius: 16).fill(model.look.card))
    }
}

private struct StudioBadge: View, Equatable {
    let style: Style, look: Look
    var body: some View {
        let badge = Still.badge(style, px: 72, look: look)
        Image(nsImage: badge.map { NSImage(cgImage: $0, size: NSSize(width: 36, height: 36)) } ?? NSImage())
            .accessibilityHidden(true)
    }
}

private extension Act {
    func title(for animal: Animal) -> String {
        guard animal.bodyPlan == .biped else { return label }
        switch self {
        case .leftPaw: return L("move.leftHand")
        case .rightPaw: return L("move.rightHand")
        case .bothPaws: return L("move.bothHands")
        case .purr: return L("move.twirl")
        default: return label
        }
    }

    func symbol(for animal: Animal) -> String {
        let upright = animal.bodyPlan == .biped
        switch self {
        case .idle: return upright ? "pause.circle" : "cat"
        case .walk: return upright ? "figure.walk" : "pawprint"
        case .run: return "figure.run"
        case .sit: return upright ? "chair" : "dog"
        case .loading: return "timer"
        case .sleep: return "moon.zzz"
        case .wake: return "sun.max"
        case .leftPaw: return "hand.raised"
        case .rightPaw: return "hand.raised.fill"
        case .bothPaws: return "hands.clap"
        case .drag: return "arrow.up.and.down.and.arrow.left.and.right"
        case .fall: return "tornado"
        case .purr: return "heart"
        case .stretch: return "figure.flexibility"
        case .meow: return "bubble.left"
        case .roll: return "arrow.clockwise"
        case .play: return "soccerball"
        }
    }
}

private struct ActionLabel: View {
    let title: String, icon: String, look: Look, selected: Bool
    var body: some View {
        VStack(spacing: 4) {
            Image(systemName: icon).font(.system(size: 16))
            Text(title).font(.system(size: 11, weight: selected ? .semibold : .regular))
                .lineLimit(1).minimumScaleFactor(0.7)
        }.padding(.horizontal, 2).frame(maxWidth: .infinity).frame(height: 49)
            .background(RoundedRectangle(cornerRadius: 10).fill(selected ? look.accent : look.tile))
            .foregroundStyle(selected ? look.ink : .black).contentShape(Rectangle())
            .accessibilityElement(children: .ignore).accessibilityLabel(title)
            .accessibilityAddTraits(selected ? .isSelected : [])
    }
}

/// The settings, a few at a time. The tabs are drawn from the character itself.
struct Settings: View {
    @ObservedObject var model: Model
    @ObservedObject var stage: Stage
    @Binding var tab: Int
    private var tabs: [(id: Int, key: String, part: Bit?)] {
        let robot = model.current.animal.bodyPlan == .biped
        var items: [(Int, String, Bit?)] = [(0, robot ? "edit.shell" : "edit.coat", .coat)]
        if model.current.animal != .picture {
            items.append((1, robot ? "edit.display" : "edit.face", .pupilSize))
            items.append((2, "edit.shape", .ears))
            if !robot { items.append((3, "edit.extras", .extras)) }
        }
        items.append((4, "edit.sticker", .edge))
        items.append((5, "tab.settings", nil))
        return items
    }

    var body: some View {
        let visible = tabs, open = visible.contains { $0.id == tab } ? tab : 0, look = model.look
        VStack(alignment: .leading, spacing: 9) {
            ModePicker(model: model).padding(.horizontal, 12).padding(.top, 12)
            HStack(spacing: 5) {
                ForEach(visible, id: \.id) { t in
                    let i = t.id
                    Button { tab = i } label: {
                        VStack(spacing: 2) {
                            if let part = t.part {
                                BitView(part: part, f: 0.62, style: model.current, side: 29)
                            } else {
                                Image(systemName: "gearshape").font(.system(size: 19)).frame(height: 29)
                            }
                            Text(L(t.key)).font(.system(size: 11)).lineLimit(1).minimumScaleFactor(0.72)
                        }.padding(.horizontal, 2).frame(maxWidth: .infinity).frame(height: 55)
                            .foregroundStyle(open == i ? look.ink : .black)
                            .background(RoundedRectangle(cornerRadius: 10).fill(open == i ? look.accent : look.tile))
                            .contentShape(Rectangle())
                    }.buttonStyle(.plain).help(L(t.key)).accessibilityLabel(L(t.key)).accessibilityAddTraits(open == i ? .isSelected : [])
                }
            }.padding(.horizontal, 10)
            Divider()
            ScrollView {
                Group {
                    if open == 5 { CursorSettings(model: model, stage: stage) }
                    else { StyleEditor(model: model, stage: stage, tab: open) }
                }.padding(.horizontal, 16).padding(.top, 5).padding(.bottom, 14)
            }.id(open == 5 ? model.mode.rawValue : String(open))
        }.background(RoundedRectangle(cornerRadius: 16).fill(look.card))
    }
}

struct StyleEditor: View {
    @ObservedObject var model: Model
    @ObservedObject var stage: Stage
    let tab: Int
    @ViewState private var shown: Style?
    @ViewState private var wait: DispatchWorkItem?       // the pictures on the tiles follow a moment later, so dragging stays smooth
    private func bind<T>(_ k: WritableKeyPath<Style, T>) -> Binding<T> { Binding(get: { model.current[keyPath: k] }, set: { v in model.edit { $0[keyPath: k] = v } }) }
    private func color(_ t: String, _ k: WritableKeyPath<Style, String>) -> some View {
        Swatches(model: model, label: t, key: k)
    }
    private var expressions: some View {
        let animal = model.current.animal
        let style = shown.flatMap { $0.animal == animal ? $0 : nil } ?? model.current
        let actions: [(Act, String)]
        if animal == .eous {
            actions = [(.idle, L("expression.rings")), (.fall, L("expression.squeeze")),
                       (.purr, L("expression.happy")), (.sleep, L("expression.closed")), (.loading, Act.loading.label)]
        } else {
            actions = [Act.idle, .purr, .sleep, .fall, .loading].map { ($0, $0.title(for: animal)) }
        }
        return Tiles(label: L("edit.expressions"), look: model.look, tint: .black, items: actions.map { act, label in
            .init(id: act.rawValue, label: label, picture: Thumbs.image(style, 46, expression: act),
                  on: stage.act == act, pick: {
                      stage.anim.heading = -.pi / 2
                      stage.play(act)
                  })
        }, across: actions.count)
    }
    private func slider(_ t: String, _ p: Bit, _ k: WritableKeyPath<Style, Float>, _ r: ClosedRange<Double>) -> some View {
        PlaySlider(label: t, part: p, look: model.look, style: model.current, range: r, value: Binding(get: { Double(model.current[keyPath: k]) }, set: { v in model.edit { $0[keyPath: k] = Float(v) } }))
    }
    private func limbControls(_ animal: Animal) -> some View {
        let label = animal == .eous ? "edit.legsOnly" : animal == .pip ? "edit.legs" : "edit.limbs"
        return VStack(alignment: .leading, spacing: 6) {
            HStack {
                Label(L(label), systemImage: animal.bodyPlan == .biped ? "shoeprints.fill" : "pawprint.fill")
                    .font(.system(size: 13, weight: .bold)).foregroundStyle(model.look.soft)
                Spacer()
                Button {
                    model.edit { $0.proportions = LimbProportions() }
                } label: {
                    Label(L("edit.resetLimbs"), systemImage: "arrow.counterclockwise")
                }.buttonStyle(Pill(look: model.look))
            }
            Group {
                slider(L("edit.legLength"), .legLength, \.proportions.length, LimbProportions.lengthRange)
                slider(L("edit.legThickness"), .legThickness, \.proportions.thickness, LimbProportions.thicknessRange)
                if animal != .eous {
                    slider(L(animal == .pip ? "edit.bootSize" : "edit.pawSize"), .pawSize, \.proportions.pawSize, LimbProportions.pawRange)
                }
            }.help(L("edit.resetSlider"))
        }
    }
    private func field(_ t: String, _ b: Binding<String>, _ hint: String) -> some View {
        VStack(alignment: .leading, spacing: 5) { Text(t).font(.system(size: 12.5, weight: .semibold)); TextField(hint, text: b).textFieldStyle(.plain).font(.system(size: 13)).padding(.horizontal, 10).frame(height: 32).background(RoundedRectangle(cornerRadius: 10).fill(.white)).overlay(RoundedRectangle(cornerRadius: 10).stroke(.black.opacity(0.16))).accessibilityLabel(t) }
    }
    private func tiles<T: Identifiable & Equatable>(_ t: String, _ all: [T], _ now: T, _ label: (T) -> String, _ picture: (inout Style, T) -> Void, _ put: @escaping (inout Style, T) -> Void) -> some View where T.ID: LosslessStringConvertible {
        let base = shown ?? model.current
        return Tiles(label: t, look: model.look, tint: .black, items: all.map { x in var p = base; picture(&p, x); return .init(id: String(x.id), label: label(x), style: p, on: x == now, pick: { model.edit { put(&$0, x) } }) })
    }
    private static let powers: [Power: String] = [.none: "circle.slash", .lightning: "bolt.fill", .fire: "flame.fill", .ice: "snowflake", .quake: "mountain.2.fill", .shadow: "cloud.fill", .stars: "sparkles"]

    var body: some View {
        let s = model.current, robot = s.animal.bodyPlan == .biped
        VStack(alignment: .leading, spacing: tab == 0 && s.animal == .eous ? 7 : 13) {
            switch tab {
            case 0:
                VStack(alignment: .leading, spacing: 5) {
                    field(L("edit.name"), Binding(get: { model.current.title }, set: { v in if v != model.current.title { model.edit { $0.name = v } } }), L("edit.name"))
                    if s.isBuiltin { Text(L("edit.copyNote")).font(.system(size: 11)).foregroundStyle(.black.opacity(0.6)) }
                }
                tiles(L("edit.character"), Animal.allCases, s.animal, \.label, {
                    $0.switchCharacter($1)
                    if $1 == .picture, $0.imageFile == nil, $0.emoji.isEmpty { $0.emoji = "🐸" }
                }) { $0.switchCharacter($1) }
                if s.animal == .picture {
                    HStack(alignment: .bottom) { field(L("edit.emoji"), Binding(get: { s.emoji }, set: { v in model.edit { $0.emoji = v.last.map(String.init) ?? ""; $0.imageFile = nil } }), "🐸").frame(width: 90); Button(L("edit.emojiList")) { NSApp.orderFrontCharacterPalette(nil) }.buttonStyle(Pill(look: model.look)) }
                    Button(L("edit.ownPicture")) { model.choosePicture() }.buttonStyle(Pill(look: model.look, fill: .black.opacity(0.08)))
                } else if s.animal == .eous {
                    color(L("edit.shellLegs"), \.fur)
                    color(L("edit.jacketEar"), \.fur2)
                    color(L("edit.scarf"), \.accessoryColor)
                    color(L("edit.insideEars"), \.inner)
                } else if robot {
                    color(L("edit.mainColour"), \.fur)
                    color(L("edit.belly"), \.fur2)
                    color(L("edit.trim"), \.accessoryColor)
                } else {
                    tiles(L("edit.pattern"), Pattern.allCases, s.pattern, \.label, { $0.pattern = $1 }) { $0.pattern = $1 }
                    color(L("edit.mainColour"), \.fur)
                    if s.pattern != .solid || s.animal == .bear { color(L("edit.secondColour"), \.fur2) }
                    color(L("edit.insideEars"), \.inner)
                }
            case 1:
                slider(L("edit.eyeSize"), .eyeSize, \.eyeSize, 0.6...1.4)
                if robot {
                    color(L(s.animal == .eous ? "edit.rings" : "edit.leds"), \.eye)
                    color(L("edit.visor"), \.pupil)
                    expressions
                } else {
                    slider(L("edit.pupilSize"), .pupilSize, \.pupilSize, 0.3...0.95)
                    color(L("edit.eyes"), \.eye); color(L("edit.pupils"), \.pupil)
                    if s.animal == .cat || s.animal == .bunny || s.animal == .bear { Toggle(isOn: bind(\.nose)) { Text(L("edit.nose")).font(.system(size: 12.5, weight: .semibold)) }.toggleStyle(PlayToggle(look: model.look, style: s)) }
                }
            case 2:
                slider(L("edit.body"), .body, \.chub, 0.8...1.35)
                slider(L("edit.head"), .head, \.head, 0.8...1.25)
                slider(L(s.animal == .pip ? "edit.antenna" : "edit.ears"), .ears, \.ears, 0.5...1.5)
                Divider()
                limbControls(s.animal)
                if !robot {
                    Divider()
                    slider(L("edit.tail"), .tail, \.tail, 0.4...1.3)
                    if s.animal != .bunny && s.animal != .bear { slider(L("edit.fluff"), .fluff, \.fluff, 0.8...3) }
                }
            case 3:
                tiles(L("edit.wearing"), Accessory.allCases, s.accessory, \.label, { $0.accessory = $1 }) { $0.accessory = $1 }
                if s.accessory != .none || s.pattern.rawValue >= 6 { color(L("edit.itsColour"), \.accessoryColor) }
                Tiles(label: L("edit.power"), look: model.look, tint: .hex(s.accent), items: Power.allCases.map { p in .init(id: "\(p)", label: p.label, symbol: Self.powers[p], on: p == s.power, pick: { model.edit { $0.power = p } }) })
                if s.power != .none { color(L("edit.powerColour"), \.accent) }
            default:
                slider(L("edit.edgeWidth"), .edge, \.outlineWidth, 0...2); color(L("edit.edgeColour"), \.outline)
                field(L("edit.says"), Binding(get: { model.current.says }, set: { v in if v != model.current.says { model.edit { $0.word = String(v.prefix(10)) } } }), L(s.animal.greetingKey))
                if s.power == .none { color(L(s.animal == .eous ? "edit.backPort" : "edit.hearts"), \.accent) }
            }
        }.font(.system(size: 12.5)).foregroundStyle(.black).frame(maxWidth: .infinity, alignment: .leading)
        .onChange(of: model.current, initial: true) { _, n in
            guard shown != nil else { shown = n; return }
            wait?.cancel(); let w = DispatchWorkItem { shown = n }; wait = w; DispatchQueue.main.asyncAfter(deadline: .now() + 0.18, execute: w)
        }
    }
}

struct CursorSettings: View {
    @ObservedObject var model: Model
    @ObservedObject var stage: Stage
    private var pointer: Bool { model.mode == .pointer }
    private func slider(_ t: String, _ p: Bit, _ b: Binding<Double>, _ r: ClosedRange<Double>, _ done: (() -> Void)? = nil) -> some View { PlaySlider(label: L(t), part: p, look: model.look, style: model.current, range: r, value: b, done: done) }
    private func toggle(_ t: String, _ b: Binding<Bool>) -> some View { Toggle(isOn: b) { Text(L(t)) }.toggleStyle(PlayToggle(look: model.look, style: model.current)) }

    private func note(_ key: String) -> some View {
        Text(L(key)).font(.system(size: 11.5)).foregroundStyle(.black.opacity(0.65))
            .fixedSize(horizontal: false, vertical: true)
    }

    private func rate(_ key: String, _ selection: Binding<Int>, allowDisplay: Bool = false) -> some View {
        HStack {
            Text(L(key)).fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 0)
            Picker(L(key), selection: selection) {
                if allowDisplay { Text(L("fps.display")).tag(FrameClock.followDisplay) }
                ForEach(FrameClock.limits, id: \.self) { fps in Text("\(fps) FPS").tag(fps) }
            }.labelsHidden().frame(width: 152)
        }
    }

    private func previewChoice(_ key: String, _ edge: WindowEdge) -> some View {
        let selected = stage.demo?.edge == edge
        return Button { stage.preview(edge, style: model.current) } label: {
            HStack(spacing: 5) {
                Image(systemName: "play.fill").font(.system(size: 10))
                Text(L(key)).lineLimit(1).minimumScaleFactor(0.7)
            }.padding(.horizontal, 5).frame(maxWidth: .infinity).frame(height: 32)
                .background(RoundedRectangle(cornerRadius: 9).fill(selected ? model.look.accent : model.look.tile))
                .foregroundStyle(selected ? model.look.ink : .black).contentShape(Rectangle())
        }.buttonStyle(.plain).accessibilityLabel(L(key)).accessibilityAddTraits(selected ? .isSelected : [])
    }

    @ViewBuilder private var windowControls: some View {
        note(ModePicker.autonomousHint(model.current.animal))
        if RigRegistry.forSpecies(model.current.animal).canBrace {
            Text(L("mode.preview")).fontWeight(.semibold)
            HStack(spacing: 6) {
                previewChoice("mode.previewSide", .left)
                previewChoice("mode.previewTop", .top)
                previewChoice("mode.previewBottom", .bottom)
            }
        }
        Divider()
    }

    private var toys: some View {
        Tiles(label: L(pointer ? "toy.title" : "mode.toys"), look: model.look, tint: model.look.accent,
              items: Plaything.allCases.map { k in
                  .init(id: k.rawValue, label: k.label, picture: Plaything.picture(k, 46), on: k == model.toy, pick: { model.toy = k })
              }, across: 3)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            if !pointer { windowControls }
            slider("cursor.size", .size, $model.size, 36...150)
            slider("cursor.opacity", .opacity, $model.opacity, 0.3...1)
            Divider()
            rate("fps.desktop", $model.desktopFps)
            rate("fps.preview", $model.previewFps, allowDisplay: true)
            note("fps.note")
            Divider()
            toys
            if pointer { note("toy.note") }
            Divider()
            if pointer {
                toggle("cursor.hideArrow", $model.hidePointer)
                toggle("cursor.dot", $model.showDot).disabled(!model.hidePointer)
                toggle("cursor.typing", $model.hideTyping)
            }
            toggle(pointer ? "cursor.naps" : "mode.naps", $model.naps)
            Divider()
            toggle("cursor.sounds", Binding(get: { model.sounds }, set: { model.sounds = $0; model.sound(.meow) }))
            slider("cursor.volume", .volume, $model.soundVolume, 0.05...1) { model.sound(.meow) }.disabled(!model.sounds).opacity(model.sounds ? 1 : 0.45)
            Divider()
            toggle("cursor.login", Binding(get: { model.atLogin }, set: { model.atLogin = $0 }))
            if let e = model.loginError { Text(e).font(.system(size: 11)).foregroundStyle(.red) }
            Divider()
            if pointer {
                Text(L("cursor.reactsTitle")).font(.system(size: 12.5, weight: .bold))
                let upright = model.current.animal.bodyPlan == .biped
                let cues = [upright ? "tap" : "click", upright ? "hold" : "drag", "scroll", "volume", upright ? "twirl" : "gentle", "hard", "opening", "alone"]
                Text(cues.map { L("reacts.\($0)") }.joined(separator: "\n")).font(.system(size: 12)).lineSpacing(4).foregroundStyle(.black.opacity(0.65))
            }
            Text(L("cursor.shortcut", ["keys": "Control-Option-Command-C"])).font(.system(size: 12)).foregroundStyle(.black.opacity(0.65))
        }.font(.system(size: 12.5, weight: .medium)).foregroundStyle(.black).frame(maxWidth: .infinity, alignment: .leading)
    }
}
