// The Settings window, laid out like the Windows one: speaker, sound, options. Plain words first;
// the dB numbers and the chart are there for anyone who wants them.

import ServiceManagement
import SwiftUI

enum LoginItem {
    static var isOn: Bool { SMAppService.mainApp.status == .enabled }

    static func set(_ on: Bool) {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch {
            NSLog("JBL Volume Controls: couldn't change Open at Login: \(error)")
        }
    }
}

struct SettingsView: View {
    @ObservedObject var controller: VolumeController
    @State private var startAtLogin = LoginItem.isOn

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text("JBL Volume Controls").font(.title2.bold())
                Text("Makes the volume keys work for your speaker. Changes happen right away.")
                    .foregroundStyle(.secondary)
            }

            Card { speaker }
            Card { sound }
            Card { options }

            Button("Restore defaults") { controller.resetToDefaults() }
                .buttonStyle(.link)
        }
        .padding(20)
        .frame(width: 460)
        .onAppear { controller.refreshOutputs() }
    }

    // ----- Speaker -----

    private var speaker: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("Speaker").font(.headline)
            HStack {
                Picker("", selection: $controller.deviceName) {
                    ForEach(speakerChoices, id: \.self) { name in Text(name).tag(name) }
                }
                .labelsHidden()
                Button("Refresh") { controller.refreshOutputs() }
            }
            .help("Only this speaker is changed. Other speakers and headphones are left alone.")

            Label(statusText, systemImage: "circle.fill")
                .foregroundStyle(statusIsGood ? Color.green : Color.orange)
                .font(.callout)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    /// Every plugged-in speaker, plus the chosen one even if it's unplugged right now.
    private var speakerChoices: [String] {
        let names = controller.outputNames
        return names.contains(controller.deviceName) ? names : [controller.deviceName] + names
    }

    private var statusIsGood: Bool {
        if case .working = controller.status { return !controller.paused }
        return false
    }

    private var statusText: String {
        switch controller.status {
        case .notFound:
            return "Not found. Plug in the speaker and turn on cable mode, or pick your speaker from the list."
        case .notCurrentOutput(let name):
            return "Found, but your Mac is playing sound somewhere else. Choose \(name) in the Sound menu in the menu bar."
        case .failed(let reason):
            return "Not working: \(reason). Allow JBL Volume Controls in System Settings > Privacy & Security > " +
                   "Screen & System Audio Recording."
        case .working:
            return controller.paused
                ? "Connected, but paused: the volume keys won't work until you untick Pause."
                : "Connected. The volume keys work."
        }
    }

    // ----- Volume levels -----

    private var sound: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("Volume range").font(.headline)
            Hint("Set how quiet the lowest volume is and how loud the highest volume is. The numbers are in decibels " +
                 "(dB): 0 is the speaker's full volume, and the more negative the number, the quieter (so −60 is quieter " +
                 "than −50). Type a number and press Return. Every 1% of volume changes the sound by the same " +
                 "amount, so turning it up and down always feels even.")

            LevelRow(name: "Minimum volume", value: limited($controller.minDb, Defaults.lowestDb ... -1),
                     word: quietestWord, effect: quietestEffect)
            LevelRow(name: "Maximum volume", value: limited($controller.maxDb, (Defaults.lowestDb + 1) ... 0),
                     word: loudestWord, effect: loudestEffect)

            HStack {
                Text("Quick picks:")
                Button("Quieter minimum") { pick(-60) }.help("Minimum volume −60: the lowest volume is very quiet. Good for listening quietly.")
                Button("Normal (default)") { pick(Defaults.minDb) }.help("Minimum volume −50, maximum volume 0. Good for most people.")
                Button("Louder minimum") { pick(-40) }.help("Minimum volume −40: use this if low volume is too quiet to hear.")
            }
            .padding(.top, 4)

            CurveChart(minDb: controller.minDb, maxDb: controller.maxDb,
                       now: isWorking ? controller.level : nil, muted: controller.muted)
                .frame(height: 180)
            Hint(String(format: "Each 1%% of volume changes the sound by %.2g dB. (10 dB quieter " +
                        "sounds about half as loud.)", step(controller.minDb, controller.maxDb)))
            Text(liveText).bold()
        }
    }

    private var isWorking: Bool {
        if case .working = controller.status { return true }
        return false
    }

    private var quietestWord: String {
        let db = controller.minDb
        return db >= -30 ? "fairly loud" : db >= -45 ? "quiet" : db >= -60 ? "very quiet" : "barely audible"
    }

    private var loudestWord: String {
        let db = controller.maxDb
        return db >= -0.05 ? "full volume" : "about \(Int((100 * pow(2, db / 10)).rounded()))% of full volume"
    }

    /// In plain words: what a higher or lower minimum (10 dB either way) would do.
    private var quietestEffect: String {
        let low = controller.minDb, high = controller.maxDb
        let up = min(low + 10, high - 1), down = max(low - 10, Defaults.lowestDb)
        var lines: [String] = []
        if up > low {
            lines.append("Higher number, like \(number(up)): the lowest volume gets \(loudness(up - low)), and each 1% " +
                         "of volume changes the sound a little less (\(stepText(up, high)) instead of \(stepText(low, high))).")
        }
        if down < low {
            lines.append("Lower number, like \(number(down)): the lowest volume gets \(loudness(down - low)), and each 1% " +
                         "changes the sound a little more (\(stepText(down, high)) instead of \(stepText(low, high))).")
        }
        return lines.joined(separator: "\n")
    }

    /// In plain words: what a higher or lower maximum (10 dB either way) would do.
    private var loudestEffect: String {
        let low = controller.minDb, high = controller.maxDb
        let up = min(high + 10, 0), down = max(high - 10, low + 1)
        var lines: [String] = []
        if up > high {
            lines.append("Higher number, like \(number(up)): the highest volume gets \(loudness(up - high)). " +
                         "0 is the speaker's full volume.")
        } else {
            lines.append("0 is the highest it can go: the speaker's full volume. This app can't make it any louder than that.")
        }
        if down < high {
            lines.append("Lower number, like \(number(down)): the highest volume gets \(loudness(down - high)), " +
                         "so it can never get too loud.")
        }
        return lines.joined(separator: "\n")
    }

    private var liveText: String {
        guard isWorking else { return "Right now: speaker not connected." }
        if controller.muted { return "Right now: muted (silent)." }
        if controller.level < 0.001 { return "Right now: volume at 0% (silent)." }
        let db = DecibelCurve.decibels(controller.level, minDb: controller.minDb, maxDb: controller.maxDb)
        return String(format: "Right now: volume at %.0f%%  →  ", controller.level * 100) + Decibels.text(db) +
               (controller.paused ? "  (paused, so nothing is changed)" : "")
    }

    /// How much 1% of volume changes the level, in dB.
    private func step(_ low: Double, _ high: Double) -> Double { (high - low) / 100 }
    private func stepText(_ low: Double, _ high: Double) -> String { String(format: "%.2g dB", step(low, high)) }
    private func number(_ db: Double) -> String { String(format: "%.0f", db).replacingOccurrences(of: "-", with: "\u{2212}") }

    /// How a change of this many dB sounds: +10 dB is about twice as loud, −10 dB about half.
    private func loudness(_ change: Double) -> String {
        if abs(change - 10) < 0.05 { return "about twice as loud" }
        if abs(change + 10) < 0.05 { return "about half as loud" }
        return "about \(Int((100 * pow(2, change / 10)).rounded()))% as loud"
    }

    private func pick(_ quietest: Double) {
        controller.maxDb = Defaults.maxDb
        controller.minDb = quietest
    }

    /// A binding for a typed value: anything outside the allowed range is pulled back inside it.
    private func limited(_ binding: Binding<Double>, _ range: ClosedRange<Double>) -> Binding<Double> {
        Binding(get: { binding.wrappedValue },
                set: { binding.wrappedValue = min(max($0.rounded(), range.lowerBound), range.upperBound) })
    }

    // ----- Options -----

    private var options: some View {
        VStack(alignment: .leading, spacing: 8) {
            Toggle("Start automatically when the Mac starts", isOn: $startAtLogin)
                .onChange(of: startAtLogin) { _, on in LoginItem.set(on) }
            Toggle("Pause (stop changing the volume for now)", isOn: $controller.paused)

            if !controller.speakerHasOwnSlider {
                Toggle("Use the keyboard volume keys", isOn: $controller.useVolumeKeys)
                Hint("Your speaker has no volume control of its own on the Mac, so this app reads the volume keys itself. " +
                     "You can also use the slider in the menu bar.")
                if controller.useVolumeKeys && !controller.volumeKeysAllowed {
                    Button("Allow the volume keys…") { controller.askForVolumeKeyPermission() }
                    Hint("macOS will ask you to turn on JBL Volume Controls in Privacy & Security > Accessibility.")
                }
            }
        }
    }
}

enum Decibels {
    /// For example "−50 dB", with a real minus sign.
    static func text(_ db: Double) -> String {
        let number = db == db.rounded() ? String(format: "%.0f", db) : String(format: "%.1f", db)
        return number.replacingOccurrences(of: "-", with: "\u{2212}") + " dB"
    }
}

private struct Card<Content: View>: View {
    @ViewBuilder var content: Content

    var body: some View {
        content
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(14)
            .background(RoundedRectangle(cornerRadius: 8).fill(Color(nsColor: .controlBackgroundColor)))
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(Color(nsColor: .separatorColor)))
    }
}

private struct Hint: View {
    let text: String
    init(_ text: String) { self.text = text }

    var body: some View {
        Text(text).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
    }
}

/// Name  [ -50 ] dB  very quiet, then what a higher or lower number would do.
private struct LevelRow: View {
    let name: String
    @Binding var value: Double
    let word: String
    let effect: String

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(spacing: 6) {
                Text(name).frame(width: 120, alignment: .leading)
                TextField("", value: $value, format: .number.precision(.fractionLength(0)))
                    .frame(width: 56)
                    .multilineTextAlignment(.trailing)
                    .help("Type a level in dB and press Return. 0 dB is the speaker's full volume; each 10 dB lower sounds about half as loud.")
                Text("dB")
                Text(word).bold().padding(.leading, 8)
            }
            Hint(effect)
        }
        .padding(.top, 6)
    }
}

/// Volume (across, in %) against level in dB (up), with the current position.
private struct CurveChart: View {
    let minDb: Double
    let maxDb: Double
    let now: Double?
    let muted: Bool

    var body: some View {
        Canvas { context, size in
            let left: CGFloat = 52, right = size.width - 14, top: CGFloat = 8
            let silentRow = size.height - 34, bottom = silentRow - 18
            let range = max(1, maxDb - minDb)
            func x(_ v: Double) -> CGFloat { left + CGFloat(v) * (right - left) }
            func y(_ db: Double) -> CGFloat { top + CGFloat((maxDb - db) / range) * (bottom - top) }

            let gridColor = Color.secondary.opacity(0.25)
            let step = range > 30 ? 10.0 : 5.0
            var db = (minDb / step).rounded(.up) * step
            while db <= maxDb + 0.01 {
                var line = Path(); line.move(to: CGPoint(x: left, y: y(db))); line.addLine(to: CGPoint(x: right, y: y(db)))
                context.stroke(line, with: .color(gridColor))
                if y(minDb) - y(db) >= 13 { label(context, Decibels.text(db), CGPoint(x: left - 6, y: y(db)), .trailing) }
                db += step
            }
            label(context, Decibels.text(minDb), CGPoint(x: left - 6, y: y(minDb)), .trailing)
            label(context, "silent", CGPoint(x: left - 6, y: silentRow), .trailing)

            for percent in stride(from: 0, through: 100, by: 25) {
                let px = x(Double(percent) / 100)
                var line = Path(); line.move(to: CGPoint(x: px, y: top)); line.addLine(to: CGPoint(x: px, y: silentRow))
                context.stroke(line, with: .color(gridColor))
                label(context, "\(percent)%", CGPoint(x: px, y: silentRow + 10), .center)
            }
            label(context, "Volume", CGPoint(x: (left + right) / 2, y: silentRow + 25), .center)

            var jump = Path(); jump.move(to: CGPoint(x: x(0), y: silentRow)); jump.addLine(to: CGPoint(x: x(0.01), y: y(minDb)))
            context.stroke(jump, with: .color(.accentColor), style: StrokeStyle(lineWidth: 1.5, dash: [4, 3]))
            var curve = Path(); curve.move(to: CGPoint(x: x(0.01), y: y(minDb))); curve.addLine(to: CGPoint(x: x(1), y: y(maxDb)))
            context.stroke(curve, with: .color(.accentColor), lineWidth: 2.5)
            for percent in stride(from: 10, through: 100, by: 10) {
                let v = Double(percent) / 100
                let point = CGPoint(x: x(v), y: y(minDb + (maxDb - minDb) * v))
                context.fill(Path(ellipseIn: CGRect(x: point.x - 2.2, y: point.y - 2.2, width: 4.4, height: 4.4)), with: .color(.accentColor))
            }

            if let now {
                let silent = muted || now < 0.001
                let point = CGPoint(x: x(silent ? 0 : min(now, 1)),
                                    y: silent ? silentRow : y(minDb + (maxDb - minDb) * min(now, 1)))
                let dot = Path(ellipseIn: CGRect(x: point.x - 5.5, y: point.y - 5.5, width: 11, height: 11))
                context.fill(dot, with: .color(.orange))
                context.stroke(dot, with: .color(.white), lineWidth: 2)
                context.draw(Text("now").font(.caption).foregroundStyle(.orange),
                             at: CGPoint(x: point.x + 9, y: point.y + 4), anchor: .topLeading)
            }
        }
    }

    private func label(_ context: GraphicsContext, _ text: String, _ point: CGPoint, _ alignment: HorizontalAlignment) {
        let anchor: UnitPoint = alignment == .trailing ? .trailing : .center
        context.draw(Text(text).font(.caption).foregroundStyle(.secondary), at: point, anchor: anchor)
    }
}
