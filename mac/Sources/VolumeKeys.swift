// Reads the keyboard volume keys (volume up, volume down, mute) for a speaker that has no macOS volume
// slider of its own; macOS ignores the keys for such a speaker. Needs the Accessibility permission.

import AppKit
import CoreGraphics

@MainActor
final class VolumeKeys {
    enum Key { case up, down, mute }

    /// Called for each key press, with `fine` true when Shift and Option are held (smaller steps).
    /// Return true to keep macOS from handling the key too.
    var onKey: ((Key, Bool) -> Bool)?

    private var tap: CFMachPort?
    private var source: CFRunLoopSource?

    private static let systemDefinedEvent: UInt32 = 14      // NX_SYSDEFINED
    private static let auxControlButtons: Int16 = 8         // NX_SUBTYPE_AUX_CONTROL_BUTTONS
    private static let soundUp = 0, soundDown = 1, mute = 7 // NX_KEYTYPE_SOUND_UP, _SOUND_DOWN, _MUTE

    func start() {
        guard tap == nil else { return }
        let mask = CGEventMask(1) << CGEventMask(Self.systemDefinedEvent)
        guard let tap = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
                                          eventsOfInterest: mask, callback: VolumeKeys.callback,
                                          userInfo: Unmanaged.passUnretained(self).toOpaque()) else { return }
        self.tap = tap
        source = CFMachPortCreateRunLoopSource(nil, tap, 0)
        CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
    }

    func stop() {
        guard let tap else { return }
        CGEvent.tapEnable(tap: tap, enable: false)
        if let source { CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes) }
        CFMachPortInvalidate(tap)
        self.tap = nil
        source = nil
    }

    private static let callback: CGEventTapCallBack = { _, type, event, userInfo in
        // The tap runs on the main run loop, so this is the main thread.
        MainActor.assumeIsolated {
            guard let userInfo else { return Unmanaged.passUnretained(event) }
            let keys = Unmanaged<VolumeKeys>.fromOpaque(userInfo).takeUnretainedValue()

            if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
                if let tap = keys.tap { CGEvent.tapEnable(tap: tap, enable: true) }
                return Unmanaged.passUnretained(event)
            }
            return keys.handle(event) ? nil : Unmanaged.passUnretained(event)
        }
    }

    private func handle(_ event: CGEvent) -> Bool {
        guard let nsEvent = NSEvent(cgEvent: event), nsEvent.type == .systemDefined,
              nsEvent.subtype.rawValue == Self.auxControlButtons else { return false }

        let keyCode = (nsEvent.data1 & 0xFFFF_0000) >> 16
        let keyDown = ((nsEvent.data1 & 0xFF00) >> 8) == 0xA
        let key: Key
        switch keyCode {
        case Self.soundUp: key = .up
        case Self.soundDown: key = .down
        case Self.mute: key = .mute
        default: return false
        }
        guard keyDown else { return true }             // swallow the key-up too
        let fine = nsEvent.modifierFlags.contains([.shift, .option])
        return onKey?(key, fine) ?? false
    }
}
