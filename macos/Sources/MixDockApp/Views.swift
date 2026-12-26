import SwiftUI
import UniformTypeIdentifiers
import MixDockCore

struct ConsoleView: View {
    @EnvironmentObject var c: Console
    @State private var showPad = false
    @State private var showMIDI = false

    var body: some View {
        VStack(spacing: 10) {
            topBar
            HStack(alignment: .top, spacing: 10) {
                DeckView(d: 0)
                MixerView().frame(width: 232)
                DeckView(d: 1)
            }
            statusBar
        }
        .padding(.horizontal, 14)
        .padding(.top, 34)
        .padding(.bottom, 12)
        .background(backdrop)
        .foregroundStyle(Theme.text)
        .sheet(isPresented: $showPad) { PadMapView().environmentObject(c) }
        .sheet(isPresented: $showMIDI) { MIDIView().environmentObject(c) }
        .alert("HARP//MXR Audio Notice", isPresented: Binding(get: { c.startupAlert != nil }, set: { if !$0 { c.startupAlert = nil } })) {
            Button("OK") { c.startupAlert = nil }
        } message: {
            Text(c.startupAlert ?? "")
        }
    }

    private var backdrop: some View {
        ZStack {
            Theme.bg
            RadialGradient(colors: [Theme.orange.opacity(0.11), Color.clear], center: .topLeading, startRadius: 0, endRadius: 560)
            RadialGradient(colors: [Theme.cyan.opacity(0.05), Color.clear], center: .bottomTrailing, startRadius: 0, endRadius: 560)
            VStack(spacing: 0) {
                Rectangle()
                    .fill(LinearGradient(colors: [Color.clear, Theme.orange.opacity(0.55), Theme.amber.opacity(0.55), Color.clear], startPoint: .leading, endPoint: .trailing))
                    .frame(height: 1)
                Spacer(minLength: 0)
            }
        }
        .ignoresSafeArea()
    }

    private var topBar: some View {
        HStack(spacing: 10) {
            HStack(spacing: 7) {
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                    .fill(LinearGradient(colors: [Theme.amber, Theme.orange], startPoint: .topLeading, endPoint: .bottomTrailing))
                    .frame(width: 24, height: 24)
                    .overlay(Image(systemName: "waveform").font(.system(size: 12, weight: .bold)).foregroundStyle(Theme.onAccent))
                    .shadow(color: Theme.orange.opacity(0.55), radius: 6, x: 0, y: 0)
                HStack(spacing: 0) {
                    Text("HARP").font(.system(size: 18, weight: .heavy)).foregroundStyle(Theme.text)
                    Text("//").font(.system(size: 18, weight: .heavy)).foregroundStyle(Theme.orange)
                    Text("MXR").font(.system(size: 18, weight: .heavy)).foregroundStyle(Theme.text)
                }
            }
            status(c.padName ?? "No controller", icon: "gamecontroller.fill", on: c.padName != nil)
            status(c.midiNames.isEmpty ? "No MIDI" : c.midiNames.joined(separator: ", "), icon: "pianokeys", on: !c.midiNames.isEmpty)
            Spacer(minLength: 6)
            masterCluster
            Pill("CONTROLLER", Theme.orange) { showPad = true }
            Pill("MIDI", Theme.orange) { showMIDI = true }
            Pill(c.muted ? "RESTORE AUDIO" : "KILL AUDIO", Theme.red, active: c.muted) { c.panic() }
        }
        .frame(height: 32)
    }

    private func status(_ s: String, icon: String, on: Bool) -> some View {
        HStack(spacing: 6) {
            Circle().fill(on ? Theme.green : Theme.muted.opacity(0.5)).frame(width: 6, height: 6)
                .shadow(color: on ? Theme.green.opacity(0.8) : Color.clear, radius: 3)
            Image(systemName: icon).font(.system(size: 10, weight: .semibold)).foregroundStyle(Theme.muted)
            Text(s).font(.system(size: 11.5, weight: .semibold)).foregroundStyle(on ? Theme.text : Theme.muted).lineLimit(1)
        }
        .padding(.horizontal, 10)
        .frame(height: 26)
        .background(Capsule().fill(Theme.panelBottom.opacity(0.92)))
        .overlay(Capsule().stroke(Color.white.opacity(0.08), lineWidth: 1))
    }

    private var masterCluster: some View {
        HStack(spacing: 8) {
            Text("MASTER").font(.system(size: 9.5, weight: .heavy)).foregroundStyle(Theme.muted)
            HFader(value: $c.master, left: Theme.green, right: Theme.green, capSize: CGSize(width: 15, height: 18))
                .frame(width: 120, height: 24)
            Text("\(Int((c.master * 100).rounded()))%")
                .font(.system(size: 11, weight: .bold, design: .rounded)).monospacedDigit()
                .foregroundStyle(Theme.text.opacity(0.9)).frame(width: 38, alignment: .trailing)
        }
        .padding(.horizontal, 10)
        .frame(height: 30)
        .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Theme.panelBottom.opacity(0.92)))
        .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).stroke(Color.white.opacity(0.08), lineWidth: 1))
        .help("Master volume with the limiter on the output")
    }

    private var statusBar: some View {
        HStack(spacing: 8) {
            Circle().fill(Theme.orange.opacity(0.85)).frame(width: 5, height: 5)
            Text(c.message).font(.system(size: 11.5, weight: .medium)).foregroundStyle(Theme.muted).lineLimit(1)
            Spacer(minLength: 8)
            Text("HARP//MXR · MAC").font(.system(size: 9.5, weight: .heavy)).foregroundStyle(Theme.muted.opacity(0.65))
        }
        .padding(.horizontal, 6)
    }
}

struct DeckView: View {
    @EnvironmentObject var c: Console
    let d: Int
    var s: DeckState { c.decks[d] }
    var accent: Color { Theme.accent(d) }
    var focused: Bool { c.focus == d }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            header
            WaveformView(peaks: s.peaks, progress: s.progress, live: s.isLive, level: s.level, accent: accent) { f in
                c.graph.decks[d].seek(seconds: c.graph.decks[d].duration * f)
            }.frame(height: 92)
            transportRow
            padRow
            if s.isFile { tempoRow }
            Spacer(minLength: 0)
        }
        .padding(13)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .background(HarpCard(radius: 16))
        .overlay(
            RoundedRectangle(cornerRadius: 16, style: .continuous)
                .stroke(LinearGradient(colors: [focused ? accent.opacity(0.85) : Color.white.opacity(0.04), Color.white.opacity(0.03)], startPoint: .top, endPoint: .bottom), lineWidth: focused ? 1.6 : 1)
        )
        .overlay(alignment: .topLeading) {
            RoundedRectangle(cornerRadius: 2)
                .fill(LinearGradient(colors: [accent, accent.opacity(0.0)], startPoint: .leading, endPoint: .trailing))
                .frame(width: 96, height: 3)
                .padding(.leading, 18)
                .opacity(focused ? 1 : 0.5)
                .shadow(color: accent.opacity(focused ? 0.8 : 0.3), radius: 5)
        }
        .onDrop(of: [.fileURL], isTargeted: nil) { providers in
            guard let p = providers.first else { return false }
            _ = p.loadObject(ofClass: URL.self) { url, _ in if let url { Task { @MainActor in c.loadSong(d, url) } } }
            return true
        }
    }

    private var header: some View {
        HStack(spacing: 10) {
            Button { c.setFocus(d) } label: {
                Text(d == 0 ? "A" : "B")
                    .font(.system(size: 17, weight: .heavy, design: .rounded))
                    .frame(width: 34, height: 34)
                    .foregroundStyle(focused ? Theme.onAccent : accent)
                    .background(
                        RoundedRectangle(cornerRadius: 9, style: .continuous)
                            .fill(LinearGradient(colors: focused ? [accent, accent.opacity(0.82)] : [Theme.raisedTop, Theme.raised], startPoint: .top, endPoint: .bottom))
                    )
                    .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).stroke(Color.white.opacity(focused ? 0.4 : 0.12), lineWidth: 1))
                    .shadow(color: focused ? accent.opacity(0.6) : .black.opacity(0.4), radius: focused ? 8 : 3, x: 0, y: 2)
            }
            .buttonStyle(.plain)
            .help("Highlighted = the deck your controller is driving (LB / RB)")

            VStack(alignment: .leading, spacing: 3) {
                Text(s.title).font(.system(size: 16, weight: .bold)).lineLimit(1)
                HStack(spacing: 8) {
                    Text(s.bpm > 0 ? String(format: "%.1f", s.bpm) : "—")
                        .font(.system(size: 15, weight: .bold, design: .rounded)).monospacedDigit().foregroundStyle(accent)
                    Text("BPM").font(.system(size: 9.5, weight: .heavy)).foregroundStyle(Theme.muted)
                    Text(s.time).font(.system(size: 12, weight: .medium, design: .monospaced)).foregroundStyle(Theme.muted).lineLimit(1)
                    if !s.move.isEmpty {
                        Text(s.move).font(.system(size: 10, weight: .heavy)).foregroundStyle(Theme.onAccent)
                            .padding(.horizontal, 6).padding(.vertical, 2)
                            .background(Capsule().fill(accent))
                            .shadow(color: accent.opacity(0.5), radius: 4, x: 0, y: 0)
                    }
                }
            }
            Spacer(minLength: 4)
            sourceMenu
        }
    }

    private var transportRow: some View {
        HStack(spacing: 7) {
            Pill(s.playing ? "PAUSE" : "PLAY", accent, active: s.playing) { c.togglePlay(d) }
            Pill("CUE", accent) { c.cuePress(d, down: true); c.cuePress(d, down: false) }
            Pill("SYNC", accent) { c.sync(d) }
            Pill("TAP", accent) { c.tapBPM(d) }
            Spacer(minLength: 4)
            Pill(s.loopOn ? "LOOP \(MixMath.beatsLabel(s.loopBeats))" : "LOOP", accent, active: s.loopOn) { c.toggleLoop(d) }
            Pill("÷2") { c.loopSize(d, double: false) }
            Pill("×2") { c.loopSize(d, double: true) }
        }
    }

    private var padRow: some View {
        HStack(spacing: 7) {
            ForEach(0..<4, id: \.self) { i in
                Pill(s.hotCues[i] == nil ? "CUE \(i + 1)" : "● \(i + 1)", accent, active: s.hotCues[i] != nil) { c.hotCue(d, i) }
            }
            Spacer(minLength: 4)
            ForEach([0.25, 0.125, 0.0625], id: \.self) { b in
                HoldPill(title: "ROLL \(MixMath.beatsLabel(b))", color: accent) { down in c.roll(d, down ? b : nil) }
            }
        }
    }

    private var tempoRow: some View {
        HStack(spacing: 9) {
            Text("TEMPO").font(.system(size: 9.5, weight: .heavy)).foregroundStyle(Theme.muted)
            HFader(value: Binding(get: { c.decks[d].tempo }, set: { c.decks[d].tempo = $0; c.applyRate(d) }),
                   left: accent, right: accent, capSize: CGSize(width: 14, height: 18))
                .frame(height: 26)
            Text(String(format: "%+.1f%%", (MixMath.tempoRate(s.tempo) - 1) * 100))
                .font(.system(size: 11.5, weight: .bold, design: .rounded)).monospacedDigit()
                .frame(width: 54, alignment: .trailing)
            Pill("0") { c.decks[d].tempo = 0.5; c.applyRate(d) }
        }
        .font(.system(size: 12))
    }

    private var sourceMenu: some View {
        Menu {
            Button("Load a song…") { c.loadSongDialog(d) }
            Divider()
            if AppAudioList.supported {
                if c.apps.isEmpty { Text("No app is playing sound — press Refresh after starting Spotify / a browser") }
                ForEach(c.apps) { app in Button("Use \(app.name) (live)") { c.useApp(d, app) } }
                Button("Refresh playing apps") { c.refreshApps() }
            } else { Text("Live apps need macOS 14.4 or newer") }
            if s.isFile || s.isLive { Divider(); Button("Release deck") { c.release(d) } }
        } label: {
            HStack(spacing: 5) {
                Text("SOURCE").font(.system(size: 10.5, weight: .heavy))
                Image(systemName: "chevron.down").font(.system(size: 8, weight: .bold))
            }
            .padding(.horizontal, 10)
            .frame(height: 28)
            .foregroundStyle(Theme.text.opacity(0.95))
            .background(RoundedRectangle(cornerRadius: 7, style: .continuous).fill(LinearGradient(colors: [Theme.raisedTop, Theme.raised], startPoint: .top, endPoint: .bottom)))
            .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).stroke(Color.white.opacity(0.12), lineWidth: 1))
            .shadow(color: .black.opacity(0.4), radius: 3, x: 0, y: 2)
        }
        .menuStyle(.borderlessButton).fixedSize()
        .simultaneousGesture(TapGesture().onEnded { c.refreshApps() })
    }
}

struct MixerView: View {
    @EnvironmentObject var c: Console
    var body: some View {
        VStack(spacing: 10) {
            HStack(spacing: 7) {
                Text("MIXER").font(.system(size: 9.5, weight: .heavy)).foregroundStyle(Theme.muted)
                Rectangle().fill(Color.white.opacity(0.08)).frame(height: 1)
            }
            HStack(alignment: .top, spacing: 12) { channel(0); channel(1) }
            VStack(spacing: 5) {
                HStack {
                    Text("A").foregroundStyle(Theme.cyan)
                    Spacer()
                    Text("CROSSFADER").foregroundStyle(Theme.muted)
                    Spacer()
                    Text("B").foregroundStyle(Theme.amber)
                }
                .font(.system(size: 9.5, weight: .heavy))
                HFader(value: $c.crossfader, left: Theme.cyan, right: Theme.amber, capSize: CGSize(width: 22, height: 26))
                    .frame(height: 32)
            }
            VStack(spacing: 6) {
                Text("R-STICK FX").font(.system(size: 9.5, weight: .heavy)).foregroundStyle(Theme.muted)
                HStack(spacing: 4) {
                    ForEach(FxType.allCases, id: \.self) { f in
                        Pill(f.rawValue, Theme.orange, active: c.fx == f, compact: true) { c.fx = f }
                    }
                }
            }
            Spacer(minLength: 0)
        }
        .padding(13)
        .frame(maxHeight: .infinity)
        .background(HarpCard(radius: 16))
    }

    private func channel(_ d: Int) -> some View {
        let a = Theme.accent(d)
        return VStack(spacing: 7) {
            HStack(spacing: 5) {
                Circle().fill(a).frame(width: 6, height: 6).shadow(color: a.opacity(0.8), radius: 3)
                Text(d == 0 ? "DECK A" : "DECK B").font(.system(size: 9.5, weight: .heavy)).foregroundStyle(a)
            }
            Knob(label: "GAIN", value: bind(d, \.gain), accent: a)
            knobKill(d, "HIGH", \.high, 2)
            knobKill(d, "MID", \.mid, 1)
            knobKill(d, "LOW", \.low, 0)
            Knob(label: "FILTER", value: bind(d, \.filter), accent: a, filter: true)
            HStack(alignment: .bottom, spacing: 8) {
                Meter(level: c.decks[d].level, accent: a).frame(width: 8, height: 104)
                VSlider(value: bind(d, \.volume), accent: a).frame(width: 30, height: 104)
            }
            .padding(.top, 2)
        }
        .frame(maxWidth: .infinity)
    }

    private func knobKill(_ d: Int, _ label: String, _ kp: WritableKeyPath<DeckState, Double>, _ band: Int) -> some View {
        VStack(spacing: 3) {
            Knob(label: label, value: bind(d, kp), accent: Theme.accent(d))
            Pill(c.decks[d].kills[band] ? "KILLED" : "KILL", Theme.red, active: c.decks[d].kills[band], compact: true) { c.toggleKill(d, band) }
        }
    }

    private func bind(_ d: Int, _ kp: WritableKeyPath<DeckState, Double>) -> Binding<Double> {
        Binding(get: { c.decks[d][keyPath: kp] }, set: { c.decks[d][keyPath: kp] = $0; c.applyDeck(d) })
    }
}

/// The Xbox map, exactly what each input does.
struct PadMapView: View {
    @EnvironmentObject var c: Console
    @Environment(\.dismiss) var dismiss
    let rows: [(String, String, String)] = [
        ("Left stick ↕", "Filter sweep (springs back to where the knob is)", "—"),
        ("Left stick ↔", "Crossfader", "—"),
        ("Right stick", "FX pad: push further = more (SPACE: up reverb, down echo)", "—"),
        ("LT", "Echo throw", "Brake to a stop"),
        ("RT", "Beat roll: light 1/4 … full 1/32", "Reverse"),
        ("A", "Bass kill", "Hot cue 1"),
        ("B", "Loop on / off", "Hot cue 2"),
        ("X", "Roll 1/4 (hold)", "Hot cue 3"),
        ("Y", "Roll 1/8 (hold)", "Hot cue 4"),
        ("LB / RB", "Control deck A / deck B", "RB: crossfader to centre"),
        ("D-pad ↑ ↓", "Loop size ×2 / ÷2", "—"),
        ("D-pad ← →", "Mid kill / high kill", "—"),
        ("L3 (press stick)", "Filter back to off", "—"),
        ("R3 (press stick)", "Next FX type", "—"),
        ("Menu ≡", "Sync to the other deck", "Play / pause (songs)"),
        ("View ⧉", "Tap = tap tempo · hold = SHIFT", "Hold View + Menu ½ s = kill all audio"),
    ]
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("XBOX CONTROLLER").font(.system(size: 18, weight: .heavy))
                Spacer()
                Text(c.padName.map { "Connected: \($0)" } ?? "Not connected").foregroundStyle(c.padName == nil ? Theme.muted : Theme.green)
            }
            Text("Pair it once: hold the pairing button on top of the controller until the Xbox logo flashes fast, then pick it in System Settings › Bluetooth. Same layout as HARP//MXR on Windows and Linux.")
                .font(.system(size: 12)).foregroundStyle(Theme.muted).fixedSize(horizontal: false, vertical: true)
            Grid(alignment: .leading, horizontalSpacing: 18, verticalSpacing: 7) {
                GridRow { Text("INPUT"); Text("DOES"); Text("WITH VIEW HELD (SHIFT)") }.font(.system(size: 10, weight: .heavy)).foregroundStyle(Theme.muted)
                ForEach(rows, id: \.0) { r in
                    GridRow {
                        Text(r.0).fontWeight(.semibold)
                        Text(r.1)
                        Text(r.2).foregroundStyle(Theme.muted)
                    }.font(.system(size: 13))
                }
            }
            .padding(12)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(Theme.well.opacity(0.7)))
            .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).stroke(Color.white.opacity(0.07), lineWidth: 1))
            HStack { Spacer(); Pill("DONE", Theme.orange) { dismiss() } }
        }
        .padding(22).frame(width: 840)
        .background(LinearGradient(colors: [Theme.bgLift, Theme.bg], startPoint: .top, endPoint: .bottom))
        .foregroundStyle(Theme.text)
    }
}

/// MIDI learn: click LEARN next to a function, then move the knob / press the button on the controller.
struct MIDIView: View {
    @EnvironmentObject var c: Console
    @Environment(\.dismiss) var dismiss
    @State private var deck = 0

    var deckActions: [DJAction] { DJAction.allCases.filter { !$0.isGlobal } }
    var globalActions: [DJAction] { DJAction.allCases.filter { $0.isGlobal } }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text("MIDI CONTROLLER").font(.system(size: 18, weight: .heavy))
                Spacer()
                Text(c.midiNames.isEmpty ? "Plug in a USB DJ controller" : c.midiNames.joined(separator: ", "))
                    .foregroundStyle(c.midiNames.isEmpty ? Theme.muted : Theme.green).lineLimit(1)
            }
            Text("Any USB DJ controller works: press LEARN next to a function, then move that fader or press that button. It saves by itself.")
                .font(.system(size: 12)).foregroundStyle(Theme.muted)
            HStack(spacing: 10) {
                Picker("", selection: $deck) { Text("Deck A").tag(0); Text("Deck B").tag(1) }.pickerStyle(.segmented).frame(width: 200)
                Toggle("Learn into the SHIFT layer", isOn: $c.learnShift).toggleStyle(.checkbox)
                Spacer()
                Text(c.lastMIDI.isEmpty ? "Last message: —" : "Last message: \(c.lastMIDI)").font(.system(size: 12, design: .monospaced)).foregroundStyle(Theme.muted)
            }
            if let t = c.learn {
                HStack {
                    Text("Now move or press the control for  \(t.label)").foregroundStyle(Theme.amber).fontWeight(.bold)
                    Spacer()
                    Pill("CANCEL", compact: true) { c.cancelLearn() }
                }
                .padding(8)
                .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Theme.orange.opacity(0.12)))
                .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).stroke(Theme.orange.opacity(0.45), lineWidth: 1))
            }
            ScrollView {
                VStack(alignment: .leading, spacing: 4) {
                    section("DECK \(deck == 0 ? "A" : "B")")
                    ForEach(deckActions, id: \.self) { a in row(Target(a, deck: deck)) }
                    section("MIXER / GLOBAL")
                    ForEach(globalActions, id: \.self) { a in row(Target(a)) }
                }
            }
            .padding(.horizontal, 10)
            .padding(.vertical, 6)
            .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(Theme.well.opacity(0.7)))
            .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).stroke(Color.white.opacity(0.07), lineWidth: 1))
            HStack {
                Pill("CLEAR ALL", Theme.red) { c.clearBindings() }
                Spacer()
                Pill("DONE", Theme.orange) { c.cancelLearn(); dismiss() }
            }
        }
        .padding(22).frame(width: 760, height: 660)
        .background(LinearGradient(colors: [Theme.bgLift, Theme.bg], startPoint: .top, endPoint: .bottom))
        .foregroundStyle(Theme.text)
    }

    private func section(_ s: String) -> some View {
        Text(s).font(.system(size: 10, weight: .heavy)).foregroundStyle(Theme.muted).padding(.top, 8)
    }
    private func row(_ t: Target) -> some View {
        let mine = c.bindings.filter { $0.target == t }
        return HStack(spacing: 10) {
            Text(t.action.label).frame(width: 170, alignment: .leading)
            if mine.isEmpty { Text("not set").foregroundStyle(Theme.muted) }
            ForEach(mine) { b in
                HStack(spacing: 6) {
                    Text("\(b.shiftLayer ? "SHIFT + " : "")\(b.control.description)").font(.system(size: 12, design: .monospaced))
                    if b.mode != .button {
                        Menu(b.mode.rawValue) {
                            ForEach(ControlMode.allCases, id: \.self) { m in Button(m.rawValue) { c.setMode(b, m) } }
                        }.menuStyle(.borderlessButton).fixedSize().font(.system(size: 11))
                        Button(b.invert ? "inverted" : "invert") { c.toggleInvert(b) }.buttonStyle(.plain).font(.system(size: 11)).foregroundStyle(b.invert ? Theme.amber : Theme.muted)
                    }
                    Button("✕") { c.removeBinding(b) }.buttonStyle(.plain).foregroundStyle(Theme.red)
                }
                .padding(.horizontal, 8).padding(.vertical, 3)
                .background(Capsule().fill(Theme.raised))
                .overlay(Capsule().stroke(Color.white.opacity(0.08), lineWidth: 1))
            }
            Spacer()
            Pill(c.learn == t ? "LISTENING…" : "LEARN", Theme.amber, active: c.learn == t, compact: true) { c.learn == t ? c.cancelLearn() : c.startLearn(t) }
        }
        .font(.system(size: 13)).padding(.vertical, 2)
    }
}
