import SwiftUI
import Foundation
import MixDockCore

// HARP//MXR macOS skin (2026-12-27): dark graphite/slate surfaces, warm orange brand + amber second accent, deck A teal / deck B amber
// (the same deck colours as the HARP Server console). No purple, no neon gradients. Every control is drawn locally (Canvas) so there
// are no image assets to load and it stays crisp on Retina and on every window size.

enum Theme {
    static let bg = Color(red: 0.043, green: 0.047, blue: 0.055)
    static let bgLift = Color(red: 0.070, green: 0.076, blue: 0.088)
    static let well = Color(red: 0.026, green: 0.029, blue: 0.036)
    static let surface = Color(red: 0.098, green: 0.110, blue: 0.118)
    static let panelTop = Color(red: 0.132, green: 0.145, blue: 0.166)
    static let panelBottom = Color(red: 0.072, green: 0.080, blue: 0.094)
    static let raised = Color(red: 0.160, green: 0.174, blue: 0.198)
    static let raisedTop = Color(red: 0.220, green: 0.238, blue: 0.268)
    static let edge = Color.white.opacity(0.085)
    static let text = Color(red: 0.935, green: 0.945, blue: 0.968)
    static let muted = Color(red: 0.600, green: 0.645, blue: 0.715)
    static let onAccent = Color(red: 0.050, green: 0.045, blue: 0.040)
    static let cyan = Color(red: 0.290, green: 0.800, blue: 0.840)
    static let amber = Color(red: 0.965, green: 0.690, blue: 0.190)
    static let orange = Color(red: 0.965, green: 0.480, blue: 0.130)
    static let red = Color(red: 0.965, green: 0.375, blue: 0.400)
    static let green = Color(red: 0.490, green: 0.886, blue: 0.745)
    static func accent(_ d: Int) -> Color { d == 0 ? cyan : amber }
}

/// One raised slate card: gradient face, hairline edge with a top highlight, soft drop shadow.
struct HarpCard: View {
    var radius: CGFloat = 16
    var body: some View {
        RoundedRectangle(cornerRadius: radius, style: .continuous)
            .fill(LinearGradient(colors: [Theme.panelTop, Theme.panelBottom], startPoint: .top, endPoint: .bottom))
            .overlay(
                RoundedRectangle(cornerRadius: radius, style: .continuous)
                    .stroke(LinearGradient(colors: [Color.white.opacity(0.14), Color.white.opacity(0.03)], startPoint: .top, endPoint: .bottom), lineWidth: 1)
            )
            .shadow(color: .black.opacity(0.5), radius: 12, x: 0, y: 5)
    }
}

/// The tactile key cap used by every button: gradient face, top gloss, accent skirt, glow when lit, spring on press.
struct KeyCap: ButtonStyle {
    var color: Color = Theme.muted
    var active = false
    var compact = false
    func makeBody(configuration: Configuration) -> some View {
        let pressed = configuration.isPressed
        let face: [Color] = active ? [color, color.opacity(0.80)] : [Theme.raisedTop, Theme.raised]
        return configuration.label
            .font(.system(size: compact ? 10.5 : 11.5, weight: .bold))
            .lineLimit(1)
            .minimumScaleFactor(0.65)
            .padding(.horizontal, compact ? 8 : 11)
            .frame(minHeight: compact ? 26 : 30)
            .foregroundStyle(active ? Theme.onAccent : Theme.text.opacity(0.95))
            .background(
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                    .fill(LinearGradient(colors: face, startPoint: .top, endPoint: .bottom))
                    .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).stroke(Color.white.opacity(active ? 0.38 : 0.12), lineWidth: 1))
                    .overlay(alignment: .top) {
                        RoundedRectangle(cornerRadius: 6, style: .continuous)
                            .fill(LinearGradient(colors: [Color.white.opacity(active ? 0.24 : 0.10), Color.clear], startPoint: .top, endPoint: .center))
                            .padding(1.5)
                            .allowsHitTesting(false)
                    }
                    .shadow(color: .black.opacity(0.45), radius: 3, x: 0, y: 2)
                    .shadow(color: active ? color.opacity(0.5) : Color.clear, radius: 7, x: 0, y: 0)
            )
            .overlay(alignment: .bottom) {
                RoundedRectangle(cornerRadius: 2)
                    .fill(color.opacity(active ? 0.95 : 0.40))
                    .frame(height: 2)
                    .padding(.horizontal, 7)
                    .offset(y: 1.5)
                    .allowsHitTesting(false)
            }
            .scaleEffect(pressed ? 0.95 : 1)
            .brightness(pressed ? -0.04 : 0)
            .offset(y: pressed ? 1 : 0)
            .animation(.spring(response: 0.18, dampingFraction: 0.72), value: pressed)
    }
}

struct Pill: View {
    let title: String, color: Color, active: Bool, compact: Bool, action: () -> Void
    init(_ title: String, _ color: Color = Theme.muted, active: Bool = false, compact: Bool = false, action: @escaping () -> Void) {
        self.title = title; self.color = color; self.active = active; self.compact = compact; self.action = action
    }
    var body: some View {
        Button(action: action) { Text(title) }
            .buttonStyle(KeyCap(color: color, active: active, compact: compact))
    }
}

/// Press-and-hold key (loop roll): lights while held.
struct HoldPill: View {
    let title: String, color: Color, onChange: (Bool) -> Void
    @State private var down = false
    var body: some View {
        Text(title)
            .font(.system(size: 11.5, weight: .bold))
            .lineLimit(1)
            .minimumScaleFactor(0.65)
            .padding(.horizontal, 10)
            .frame(minHeight: 30)
            .foregroundStyle(down ? Theme.onAccent : Theme.text.opacity(0.95))
            .background(
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                    .fill(LinearGradient(colors: down ? [color, color.opacity(0.82)] : [Theme.raisedTop, Theme.raised], startPoint: .top, endPoint: .bottom))
                    .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).stroke(Color.white.opacity(down ? 0.38 : 0.12), lineWidth: 1))
                    .shadow(color: down ? color.opacity(0.5) : .black.opacity(0.4), radius: down ? 7 : 3, x: 0, y: 2)
            )
            .scaleEffect(down ? 0.95 : 1)
            .animation(.spring(response: 0.18, dampingFraction: 0.72), value: down)
            .gesture(DragGesture(minimumDistance: 0)
                .onChanged { _ in if !down { down = true; onChange(true) } }
                .onEnded { _ in down = false; onChange(false) })
    }
}

/// Rotary knob drawn like a hardware pot: recessed bezel, tick ring, groove + lit LED arc with glow, domed cap, pointer and hub.
/// Drag up/down to turn, double-click to centre (same behaviour as before).
struct Knob: View {
    let label: String
    @Binding var value: Double
    let accent: Color
    var filter = false
    @State private var start: Double?
    private let side: CGFloat = 48

    var body: some View {
        VStack(spacing: 3) {
            Canvas { ctx, size in paint(ctx, size) }
                .frame(width: side, height: side)
                .contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 1)
                    .onChanged { g in
                        if start == nil { start = value }
                        var v = min(1, max(0, start! - Double(g.translation.height) / 180))
                        if abs(v - 0.5) < 0.015 { v = 0.5 }
                        value = v
                    }
                    .onEnded { _ in start = nil })
                .onTapGesture(count: 2) { value = 0.5 }
            Text(caption).font(.system(size: 9.5, weight: .heavy)).foregroundStyle(Theme.muted).lineLimit(1)
        }
    }

    private func angle(_ t: Double) -> Angle { .degrees(-225 + 270 * t) }

    private func paint(_ ctx: GraphicsContext, _ size: CGSize) {
        let c = CGPoint(x: size.width / 2, y: size.height / 2)
        let R = min(size.width, size.height) / 2
        // recessed bezel dish
        let dish = CGRect(x: c.x - R, y: c.y - R, width: R * 2, height: R * 2)
        ctx.fill(Path(ellipseIn: dish), with: .radialGradient(Gradient(colors: [Theme.well, Theme.panelBottom, Theme.raised]), center: c, startRadius: R * 0.62, endRadius: R))
        // tick ring: 11 ticks, the lit ones brighter
        for i in 0..<11 {
            let t = Double(i) / 10
            let a = CGFloat(-225 + 270 * t) * .pi / 180
            let p1 = CGPoint(x: c.x + cos(a) * (R - 4.2), y: c.y + sin(a) * (R - 4.2))
            let p2 = CGPoint(x: c.x + cos(a) * (R - 1.4), y: c.y + sin(a) * (R - 1.4))
            var tick = Path()
            tick.move(to: p1)
            tick.addLine(to: p2)
            ctx.stroke(tick, with: .color(Color.white.opacity(t <= value + 0.001 ? 0.46 : 0.16)), style: StrokeStyle(lineWidth: 1.2, lineCap: .round))
        }
        // groove ring + lit value arc
        let rr = R * 0.68
        let gain = label == "GAIN" && !filter
        let lo = gain ? 0.0 : min(0.5, value)
        let hi = gain ? value : max(0.5, value)
        var groove = Path()
        groove.addArc(center: c, radius: rr, startAngle: angle(0), endAngle: angle(1), clockwise: false)
        ctx.stroke(groove, with: .color(Theme.well), style: StrokeStyle(lineWidth: 4.4, lineCap: .round))
        if abs(hi - lo) > 0.004 {
            var arc = Path()
            arc.addArc(center: c, radius: rr, startAngle: angle(lo), endAngle: angle(hi), clockwise: false)
            ctx.drawLayer { l in
                l.addFilter(.shadow(color: accent.opacity(0.85), radius: 3.5))
                l.stroke(arc, with: .color(accent), style: StrokeStyle(lineWidth: 3.2, lineCap: .round))
            }
        }
        // domed cap
        let capR = R * 0.50
        let capRect = CGRect(x: c.x - capR, y: c.y - capR, width: capR * 2, height: capR * 2)
        ctx.fill(Path(ellipseIn: capRect), with: .radialGradient(Gradient(colors: [Theme.raisedTop, Theme.raised, Theme.well]),
                                                                 center: CGPoint(x: c.x - capR * 0.35, y: c.y - capR * 0.40), startRadius: 0, endRadius: capR * 1.7))
        ctx.stroke(Path(ellipseIn: capRect.insetBy(dx: 0.5, dy: 0.5)), with: .color(Color.white.opacity(0.22)), lineWidth: 1)
        // pointer
        let pa = CGFloat(-225 + 270 * value) * .pi / 180
        var ptr = Path()
        ptr.move(to: CGPoint(x: c.x + cos(pa) * capR * 0.92, y: c.y + sin(pa) * capR * 0.92))
        ptr.addLine(to: CGPoint(x: c.x + cos(pa) * capR * 0.28, y: c.y + sin(pa) * capR * 0.28))
        ctx.stroke(ptr, with: .color(Theme.text), style: StrokeStyle(lineWidth: 2.2, lineCap: .round))
        // hub
        let hub = CGRect(x: c.x - 2.2, y: c.y - 2.2, width: 4.4, height: 4.4)
        ctx.fill(Path(ellipseIn: hub), with: .color(accent))
    }

    private var caption: String {
        guard filter else { return label }
        switch MixMath.filter(value) {
        case .off: return "FILTER"
        case .lowPass: return "LOW-PASS"
        case .highPass: return "HIGH-PASS"
        }
    }
}

/// Vertical channel fader: tick scale, recessed groove, accent travel, ribbed cap with a drop shadow.
struct VSlider: View {
    @Binding var value: Double
    let accent: Color
    var body: some View {
        GeometryReader { g in
            let h = g.size.height, w = g.size.width
            let capH: CGFloat = 16
            let travel = max(1, h - capH)
            ZStack(alignment: .top) {
                Canvas { ctx, s in
                    for i in 0...10 {
                        let y = capH / 2 + travel * CGFloat(i) / 10
                        let len: CGFloat = i == 5 ? 6 : (i % 5 == 0 ? 4.5 : 3)
                        for x0 in [s.width * 0.5 - 8 - len, s.width * 0.5 + 8] {
                            let r = CGRect(x: x0, y: y - 0.6, width: len, height: 1.2)
                            ctx.fill(Path(roundedRect: r, cornerRadius: 0.6), with: .color(Color.white.opacity(i == 5 ? 0.32 : 0.15)))
                        }
                    }
                }
                .frame(width: w, height: h)
                // groove
                RoundedRectangle(cornerRadius: 4).fill(Theme.well)
                    .frame(width: 8, height: h)
                    .overlay(RoundedRectangle(cornerRadius: 4).stroke(Color.white.opacity(0.07), lineWidth: 1))
                // travel from the bottom
                VStack(spacing: 0) {
                    Spacer(minLength: 0)
                    RoundedRectangle(cornerRadius: 3)
                        .fill(LinearGradient(colors: [accent.opacity(0.35), accent.opacity(0.92)], startPoint: .top, endPoint: .bottom))
                        .frame(width: 8, height: max(2, h * CGFloat(value)))
                        .shadow(color: accent.opacity(0.6), radius: 4, x: 0, y: 0)
                }
                .frame(width: w, height: h)
                // cap
                RoundedRectangle(cornerRadius: 5, style: .continuous)
                    .fill(LinearGradient(colors: [Theme.raisedTop, Theme.panelBottom], startPoint: .top, endPoint: .bottom))
                    .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).stroke(Color.white.opacity(0.30), lineWidth: 1))
                    .overlay(RoundedRectangle(cornerRadius: 1.2).fill(accent).frame(width: w * 0.62, height: 2))
                    .frame(width: w * 0.88, height: capH)
                    .shadow(color: .black.opacity(0.6), radius: 4, x: 0, y: 2)
                    .offset(y: (1 - CGFloat(value)) * travel)
            }
            .frame(width: w, height: h)
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0).onChanged { v in
                value = min(1, max(0, 1 - Double((v.location.y - capH / 2) / travel)))
            })
        }
    }
}

/// Horizontal fader (crossfader, master, tempo): tick ladder, recessed groove with a colour journey, ribbed cap with accent line.
struct HFader: View {
    @Binding var value: Double
    var left: Color = Theme.cyan
    var right: Color = Theme.amber
    var capSize: CGSize = CGSize(width: 22, height: 26)
    @State private var dragging = false
    var body: some View {
        GeometryReader { geo in
            let w = geo.size.width, h = geo.size.height
            let capW = min(capSize.width, w * 0.5), capH = min(capSize.height, h)
            let travel = max(1, w - capW)
            ZStack(alignment: .leading) {
                Canvas { ctx, s in
                    for i in 0...10 {
                        let x = capW / 2 + travel * CGFloat(i) / 10
                        let len: CGFloat = i == 5 ? 9 : (i % 5 == 0 ? 7 : 4)
                        let r = CGRect(x: x - 0.6, y: s.height - len - 1, width: 1.2, height: len)
                        ctx.fill(Path(roundedRect: r, cornerRadius: 0.6), with: .color(Color.white.opacity(i == 5 ? 0.34 : 0.16)))
                    }
                }
                .frame(width: w, height: h)
                Capsule()
                    .fill(LinearGradient(colors: [left.opacity(0.45), Color.white.opacity(0.10), right.opacity(0.45)], startPoint: .leading, endPoint: .trailing))
                    .frame(width: max(8, w - capW * 0.5), height: 8)
                    .overlay(Capsule().stroke(Color.white.opacity(0.08), lineWidth: 1))
                    .offset(x: capW * 0.25)
                Capsule()
                    .fill(LinearGradient(colors: [left.opacity(0.9), right.opacity(0.9)], startPoint: .leading, endPoint: .trailing))
                    .frame(width: max(3, capW * 0.25 + travel * CGFloat(value)), height: 8)
                    .offset(x: capW * 0.25)
                    .shadow(color: left.opacity(0.5), radius: 4, x: 0, y: 0)
                RoundedRectangle(cornerRadius: 5, style: .continuous)
                    .fill(LinearGradient(colors: [Theme.raisedTop, Theme.panelBottom], startPoint: .top, endPoint: .bottom))
                    .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).stroke(Color.white.opacity(dragging ? 0.55 : 0.28), lineWidth: 1))
                    .overlay(RoundedRectangle(cornerRadius: 1.2).fill(Color.white.opacity(0.85)).frame(width: capW * 0.55, height: 2))
                    .frame(width: capW, height: capH)
                    .shadow(color: .black.opacity(0.6), radius: 4, x: 0, y: 2)
                    .offset(x: travel * CGFloat(value))
            }
            .frame(width: w, height: h)
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0)
                .onChanged { v in
                    dragging = true
                    var nv = Double((v.location.x - capW / 2) / travel)
                    nv = min(1, max(0, nv))
                    if abs(nv - 0.5) < 0.035 { nv = 0.5 }
                    value = nv
                }
                .onEnded { _ in dragging = false })
            .onTapGesture(count: 2) { value = 0.5 }
        }
    }
}

/// Segmented LED level meter: accent blocks below, amber then red at the top, dim blocks unlit.
struct Meter: View {
    let level: Float, accent: Color
    var body: some View {
        Canvas { ctx, s in
            let n = 18
            let gap: CGFloat = 2
            let bh = max(1, (s.height - gap * CGFloat(n - 1)) / CGFloat(n))
            let lit = Int((min(1, max(0, level)) * Float(n)).rounded())
            let amberFrom = Int(Double(n) * 0.72)
            let redFrom = Int(Double(n) * 0.90)
            for i in 0..<n {
                let y = s.height - bh - CGFloat(i) * (bh + gap)
                let r = CGRect(x: 0, y: y, width: s.width, height: bh)
                let c: Color = i >= redFrom ? Theme.red : (i >= amberFrom ? Theme.amber : accent)
                ctx.fill(Path(roundedRect: r, cornerRadius: 1.2), with: .color(i < lit ? c : Color.white.opacity(0.06)))
            }
        }
    }
}

/// The waveform: recessed well, filled bars (bright + glow where played), playhead with a halo, pulsing LIVE chip, or a drop hint.
struct WaveformView: View {
    let peaks: [Float], progress: Double, live: Bool, level: Float, accent: Color
    let seek: (Double) -> Void
    var body: some View {
        GeometryReader { geo in
            ZStack(alignment: .leading) {
                RoundedRectangle(cornerRadius: 9, style: .continuous)
                    .fill(LinearGradient(colors: [Theme.well, Theme.bgLift], startPoint: .top, endPoint: .bottom))
                RoundedRectangle(cornerRadius: 9, style: .continuous).stroke(Color.white.opacity(0.07), lineWidth: 1)
                if !peaks.isEmpty {
                    Canvas { ctx, size in
                        let n = peaks.count
                        let w = size.width / CGFloat(n)
                        let mid = size.height / 2
                        var played = Path(), rest = Path()
                        for i in 0..<n {
                            let h = max(1.5, CGFloat(peaks[i]) * mid * 0.9)
                            let r = CGRect(x: CGFloat(i) * w, y: mid - h, width: max(1, w - 0.6), height: h * 2)
                            let rr = Path(roundedRect: r, cornerRadius: max(0.5, min(1.5, w * 0.35)))
                            if Double(i) / Double(n) < progress { played.addPath(rr) } else { rest.addPath(rr) }
                        }
                        ctx.fill(rest, with: .linearGradient(Gradient(colors: [accent.opacity(0.30), accent.opacity(0.62), accent.opacity(0.30)]),
                                                             startPoint: CGPoint(x: 0, y: 0), endPoint: CGPoint(x: 0, y: size.height)))
                        ctx.drawLayer { l in
                            l.addFilter(.shadow(color: accent.opacity(0.7), radius: 4))
                            l.fill(played, with: .linearGradient(Gradient(colors: [accent, Color.white.opacity(0.92), accent]),
                                                                 startPoint: CGPoint(x: 0, y: 0), endPoint: CGPoint(x: 0, y: size.height)))
                        }
                    }
                    .padding(.horizontal, 2)
                    .padding(.vertical, 5)
                    Rectangle().fill(Color.white).frame(width: 2, height: geo.size.height - 8)
                        .offset(x: max(0, min(geo.size.width - 2, geo.size.width * progress)))
                        .shadow(color: accent.opacity(0.9), radius: 5)
                } else if live {
                    HStack(spacing: 8) {
                        Circle().fill(Theme.orange).frame(width: 7, height: 7).shadow(color: Theme.orange.opacity(0.9), radius: 4)
                        Text("LIVE").font(.system(size: 11, weight: .heavy)).foregroundStyle(Theme.text.opacity(0.92))
                        RoundedRectangle(cornerRadius: 2).fill(accent.opacity(0.85))
                            .frame(width: max(6, (geo.size.width - 150) * CGFloat(min(1, level))), height: 6)
                            .shadow(color: accent.opacity(0.6), radius: 4, x: 0, y: 0)
                    }
                    .padding(.leading, 12)
                } else {
                    VStack(spacing: 4) {
                        Image(systemName: "waveform").font(.system(size: 20, weight: .medium)).foregroundStyle(Theme.muted.opacity(0.7))
                        Text("Drop a song here, or choose SOURCE").font(.system(size: 12, weight: .medium)).foregroundStyle(Theme.muted)
                    }
                    .frame(maxWidth: .infinity)
                }
            }
            .clipShape(RoundedRectangle(cornerRadius: 9, style: .continuous))
            .contentShape(Rectangle())
            .onTapGesture(coordinateSpace: .local) { p in if !peaks.isEmpty { seek(min(1, max(0, Double(p.x / geo.size.width)))) } }
        }
    }
}
