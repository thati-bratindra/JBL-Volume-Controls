// Keeps the speaker's level in line with the volume, using the same decibel curve as the Windows app:
// 1% = Minimum volume (min dB), 100% = Maximum volume (max dB, at most 0 dB), 0% or muted = silent.

import AppKit
import ApplicationServices
import Combine
import Foundation

enum DecibelCurve {
    static func decibels(_ level: Double, minDb: Double, maxDb: Double) -> Double {
        minDb + (maxDb - minDb) * min(level, 1)
    }

    /// The gain (0 to 1) to use for this volume.
    static func gain(_ level: Double, muted: Bool, minDb: Double, maxDb: Double) -> Float {
        if muted || level < 0.001 { return 0 }
        return Float(min(1, pow(10, decibels(level, minDb: minDb, maxDb: maxDb) / 20)))
    }
}

enum Defaults {
    static let deviceName = "Zgmicro"
    static let minDb = -50.0
    static let maxDb = 0.0
    static let lowestDb = -96.0
}

@MainActor
final class VolumeController: ObservableObject {
    enum Status: Equatable {
        case notFound
        case notCurrentOutput(String)       // found, but the Mac plays sound somewhere else
        case working(String)
        case failed(String)
    }

    // ----- Settings (saved in UserDefaults) -----

    @Published var deviceName: String { didSet { save(); speaker = nil; router.stop() } }
    @Published var minDb: Double { didSet { keepInRange(); save() } }
    @Published var maxDb: Double { didSet { keepInRange(); save() } }
    @Published var paused: Bool { didSet { save() } }
    /// Use the keyboard volume keys when the speaker has no macOS volume slider of its own.
    @Published var useVolumeKeys: Bool { didSet { save(); updateKeyTap() } }
    /// The app's own volume (0 to 1), used when the speaker has no macOS volume slider of its own.
    @Published var ownLevel: Double { didSet { if ownLevel != min(max(ownLevel, 0), 1) { ownLevel = min(max(ownLevel, 0), 1) }; save() } }
    @Published var ownMuted: Bool { didSet { save() } }

    // ----- What's happening now -----

    @Published private(set) var status: Status = .notFound
    @Published private(set) var level: Double = 0
    @Published private(set) var muted = false
    @Published private(set) var speakerHasOwnSlider = true
    @Published private(set) var outputNames: [String] = []
    @Published private(set) var volumeKeysAllowed = AXIsProcessTrusted()

    private let router = AudioRouter()
    private let keys = VolumeKeys()
    private let store = UserDefaults.standard
    private var speaker: OutputDevice?
    private var timer: Timer?
    private var ticks = 0
    private var nextStartAttempt = Date.distantPast

    init() {
        deviceName = store.string(forKey: "device") ?? Defaults.deviceName
        minDb = store.object(forKey: "min_db") as? Double ?? Defaults.minDb
        maxDb = store.object(forKey: "max_db") as? Double ?? Defaults.maxDb
        paused = store.bool(forKey: "paused")
        useVolumeKeys = store.object(forKey: "volume_keys") as? Bool ?? true
        ownLevel = store.object(forKey: "level") as? Double ?? 0.3
        ownMuted = store.bool(forKey: "muted")
        keepInRange()

        keys.onKey = { [weak self] key, fine in self?.handle(key, fine: fine) ?? false }
        timer = Timer.scheduledTimer(withTimeInterval: 0.1, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.tick() }
        }
        tick()
    }

    func resetToDefaults() {
        deviceName = Defaults.deviceName
        minDb = Defaults.minDb
        maxDb = Defaults.maxDb
    }

    func refreshOutputs() {
        let names = CoreAudioHelpers.outputDevices().map(\.name)
        if names != outputNames { outputNames = names }
    }

    /// Stops capturing, so the Mac plays sound normally again.
    func stop() {
        timer?.invalidate()
        keys.stop()
        router.stop()
    }

    // ----- Every 0.1 s: follow the volume; every second: look for the speaker -----

    private func tick() {
        ticks += 1
        if ticks % 10 == 1 {
            refreshOutputs()
            let found = CoreAudioHelpers.findOutput(named: deviceName)
            if found != speaker { router.stop(); speaker = found }
            let allowed = AXIsProcessTrusted()
            if allowed != volumeKeysAllowed { volumeKeysAllowed = allowed; updateKeyTap() }
        }

        guard let speaker else { setStatus(.notFound); return }
        guard CoreAudioHelpers.defaultOutputID() == speaker.id else {
            router.stop()
            setStatus(.notCurrentOutput(speaker.name))
            return
        }

        if !router.isRunning {
            guard Date() >= nextStartAttempt else { return }
            do {
                try router.start(speaker: speaker)
            } catch {
                nextStartAttempt = Date().addingTimeInterval(5)
                setStatus(.failed("\(error)"))
                return
            }
        }

        let hasSlider = CoreAudioHelpers.hasVolumeSlider(speaker.id)
        if hasSlider != speakerHasOwnSlider { speakerHasOwnSlider = hasSlider; updateKeyTap() }

        let newLevel = Double(hasSlider ? CoreAudioHelpers.volumeSlider(speaker.id) ?? 0 : Float(ownLevel))
        let newMuted = hasSlider ? CoreAudioHelpers.isMuted(speaker.id) : ownMuted
        if newLevel != level { level = newLevel }
        if newMuted != muted { muted = newMuted }

        if !paused {
            router.setGain(DecibelCurve.gain(level, muted: muted, minDb: minDb, maxDb: maxDb))
        }
        setStatus(.working(speaker.name))
    }

    private func setStatus(_ new: Status) {
        if new != status { status = new }
        updateKeyTap()
    }

    // ----- Volume keys, for a speaker that has no macOS volume slider -----

    private var keysWanted: Bool {
        if case .working = status { return useVolumeKeys && !speakerHasOwnSlider }
        return false
    }

    private func updateKeyTap() {
        if keysWanted && volumeKeysAllowed { keys.start() } else { keys.stop() }
    }

    /// Asks macOS for permission to read the volume keys (Privacy & Security > Accessibility).
    func askForVolumeKeyPermission() {
        let options = ["AXTrustedCheckOptionPrompt": true] as CFDictionary
        volumeKeysAllowed = AXIsProcessTrustedWithOptions(options)
        updateKeyTap()
    }

    /// Returns true when the key was used (so macOS doesn't also handle it).
    private func handle(_ key: VolumeKeys.Key, fine: Bool) -> Bool {
        guard keysWanted else { return false }
        let step = fine ? 1.0 / 64 : 1.0 / 16           // the same steps macOS uses
        switch key {
        case .up: ownMuted = false; ownLevel = min(1, ownLevel + step)
        case .down: ownLevel = max(0, ownLevel - step)
        case .mute: ownMuted.toggle()
        }
        return true
    }

    // ----- Saving -----

    private func keepInRange() {
        let fixedMax = min(maxDb, 0)                    // only ever turns sound down
        let fixedMin = max(min(minDb, fixedMax - 1), Defaults.lowestDb)
        if fixedMax != maxDb { maxDb = fixedMax }
        if fixedMin != minDb { minDb = fixedMin }
    }

    private func save() {
        store.set(deviceName, forKey: "device")
        store.set(minDb, forKey: "min_db")
        store.set(maxDb, forKey: "max_db")
        store.set(paused, forKey: "paused")
        store.set(useVolumeKeys, forKey: "volume_keys")
        store.set(ownLevel, forKey: "level")
        store.set(ownMuted, forKey: "muted")
    }
}
