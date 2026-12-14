// JBL Volume Controls for macOS: a menu bar app (no Dock icon).

import AppKit
import Combine
import SwiftUI

@main
@MainActor
enum Main {
    static func main() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.accessory)
        withExtendedLifetime(delegate) { app.run() }
    }
}

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private var controller: VolumeController!
    private var statusItem: NSStatusItem!
    private var settingsWindow: NSWindow?
    private var changes: AnyCancellable?

    private let statusLine = NSMenuItem(title: "Starting…", action: nil, keyEquivalent: "")
    private let sliderItem = NSMenuItem()
    private let slider = NSSlider(value: 0, minValue: 0, maxValue: 1, target: nil, action: nil)
    private let pauseItem = NSMenuItem(title: "Pause", action: #selector(togglePause), keyEquivalent: "")

    func applicationDidFinishLaunching(_ notification: Notification) {
        if let id = Bundle.main.bundleIdentifier,
           NSRunningApplication.runningApplications(withBundleIdentifier: id).count > 1 {
            NSApp.terminate(nil)                // already running
            return
        }

        controller = VolumeController()
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        statusItem.menu = buildMenu()
        changes = controller.objectWillChange.sink { [weak self] _ in
            DispatchQueue.main.async { self?.refresh() }    // after the change has happened
        }
        refresh()
    }

    func applicationWillTerminate(_ notification: Notification) {
        controller?.stop()
    }

    private func buildMenu() -> NSMenu {
        let menu = NSMenu()
        menu.delegate = self
        statusLine.isEnabled = false
        menu.addItem(statusLine)

        // A volume slider in the menu, for a speaker that has no macOS volume slider of its own.
        slider.target = self
        slider.action = #selector(sliderMoved)
        slider.isContinuous = true
        slider.frame = NSRect(x: 18, y: 4, width: 200, height: 24)
        let holder = NSView(frame: NSRect(x: 0, y: 0, width: 236, height: 32))
        holder.addSubview(slider)
        sliderItem.view = holder
        menu.addItem(sliderItem)

        menu.addItem(.separator())
        let settings = NSMenuItem(title: "Settings…", action: #selector(openSettings), keyEquivalent: ",")
        settings.target = self
        menu.addItem(settings)
        pauseItem.target = self
        menu.addItem(pauseItem)
        menu.addItem(.separator())
        menu.addItem(NSMenuItem(title: "Quit JBL Volume Controls", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"))
        return menu
    }

    func menuWillOpen(_ menu: NSMenu) {
        controller.refreshOutputs()
        refresh()
    }

    private func refresh() {
        guard let controller, let button = statusItem?.button else { return }

        let working: Bool
        switch controller.status {
        case .working(let name):
            working = true
            statusLine.title = controller.paused ? "\(name): paused" : "\(name): \(describeLevel())"
        case .notCurrentOutput(let name):
            working = false
            statusLine.title = "\(name) isn't the sound output"
        case .notFound:
            working = false
            statusLine.title = "Waiting for \(controller.deviceName)"
        case .failed:
            working = false
            statusLine.title = "Not working: open Settings"
        }

        let symbol = !working || controller.paused ? "speaker.slash" : (controller.muted ? "speaker.slash.fill" : "speaker.wave.2.fill")
        button.image = NSImage(systemSymbolName: symbol, accessibilityDescription: "JBL Volume Controls")
        button.toolTip = "JBL Volume Controls: " + statusLine.title

        sliderItem.isHidden = !(working && !controller.speakerHasOwnSlider)
        slider.doubleValue = controller.ownLevel
        pauseItem.state = controller.paused ? .on : .off
    }

    private func describeLevel() -> String {
        if controller.muted { return "muted" }
        if controller.level < 0.001 { return "0% (silent)" }
        return String(format: "%.0f%%", controller.level * 100)
    }

    @objc private func sliderMoved() {
        controller.ownMuted = false
        controller.ownLevel = slider.doubleValue
    }

    @objc private func togglePause() {
        controller.paused.toggle()
    }

    @objc private func openSettings() {
        if settingsWindow == nil {
            let window = NSWindow(contentViewController: NSHostingController(rootView: SettingsView(controller: controller)))
            window.title = "JBL Volume Controls"
            window.styleMask = [.titled, .closable, .miniaturizable]
            window.isReleasedWhenClosed = false
            window.center()
            settingsWindow = window
        }
        NSApp.activate(ignoringOtherApps: true)
        settingsWindow?.makeKeyAndOrderFront(nil)
    }
}
