// macOS has no per-app volume, so the Mac version works differently from the Windows one:
//
//   1. A Core Audio "process tap" (macOS 14.2+) captures the sound every app is playing and mutes
//      the original, so nothing reaches the speaker directly.
//   2. A private aggregate device joins that tap with the speaker.
//   3. Our audio callback copies the captured sound to the speaker, turned down to the chosen level.
//
// The gain is never above 1 (0 dB): the app only turns sound down, like on Windows.
// If the app quits or crashes, macOS removes the tap and sound plays normally again.

import AudioToolbox
import CoreAudio
import Foundation

enum RouterError: Error, CustomStringConvertible {
    case tap(OSStatus), aggregate(OSStatus), ioProc(OSStatus), start(OSStatus)

    var description: String {
        switch self {
        case .tap(let s): return "couldn't capture the Mac's sound (error \(s))"
        case .aggregate(let s): return "couldn't connect to the speaker (error \(s))"
        case .ioProc(let s), .start(let s): return "couldn't start playing to the speaker (error \(s))"
        }
    }
}

/// Values shared with the real-time audio thread. Plain memory, no locks: the audio thread must never wait.
final class RenderState: @unchecked Sendable {
    /// [0] = gain to reach, [1] = gain used at the end of the last buffer (changes are smoothed).
    let gain = UnsafeMutablePointer<Float>.allocate(capacity: 2)
    /// Input buffers that belong to the speaker itself (a microphone), which come before the captured sound.
    var skipInputBuffers = 0

    init() { gain[0] = 0; gain[1] = 0 }
    deinit { gain.deallocate() }
}

@MainActor
final class AudioRouter {
    private var tapID = AudioObjectID(kAudioObjectUnknown)
    private var aggregateID = AudioObjectID(kAudioObjectUnknown)
    private var procID: AudioDeviceIOProcID?
    private let state = RenderState()
    private let queue = DispatchQueue(label: "JBLVolumeControls.audio", qos: .userInteractive)

    private(set) var speakerUID: String?
    var isRunning: Bool { procID != nil }

    /// 0 to 1. Smoothed over the next audio buffer so changes don't click.
    func setGain(_ value: Float) {
        state.gain[0] = max(0, min(1, value))
    }

    func start(speaker: OutputDevice) throws {
        stop()
        state.gain[1] = 0                   // fade in from silence

        let exclude = CoreAudioHelpers.ownProcessObject().map { [$0] } ?? []
        let tapDescription = CATapDescription(stereoGlobalTapButExcludeProcesses: exclude)
        tapDescription.uuid = UUID()
        tapDescription.muteBehavior = .mutedWhenTapped

        var tap = AudioObjectID(kAudioObjectUnknown)
        var status = AudioHardwareCreateProcessTap(tapDescription, &tap)
        guard status == noErr else { throw RouterError.tap(status) }
        tapID = tap

        let description: [String: Any] = [
            kAudioAggregateDeviceNameKey: "JBL Volume Controls",
            kAudioAggregateDeviceUIDKey: UUID().uuidString,
            kAudioAggregateDeviceMainSubDeviceKey: speaker.uid,
            kAudioAggregateDeviceIsPrivateKey: true,
            kAudioAggregateDeviceIsStackedKey: false,
            kAudioAggregateDeviceTapAutoStartKey: true,
            kAudioAggregateDeviceSubDeviceListKey: [[kAudioSubDeviceUIDKey: speaker.uid]],
            kAudioAggregateDeviceTapListKey: [[
                kAudioSubTapDriftCompensationKey: true,
                kAudioSubTapUIDKey: tapDescription.uuid.uuidString,
            ]],
        ]
        var aggregate = AudioObjectID(kAudioObjectUnknown)
        status = AudioHardwareCreateAggregateDevice(description as CFDictionary, &aggregate)
        guard status == noErr else { stop(); throw RouterError.aggregate(status) }
        aggregateID = aggregate

        state.skipInputBuffers = CoreAudioHelpers.streamCount(speaker.id, scope: kAudioObjectPropertyScopeInput)

        let shared = state
        status = AudioDeviceCreateIOProcIDWithBlock(&procID, aggregateID, queue) { _, input, _, output, _ in
            AudioRouter.render(input: input, output: output, state: shared)
        }
        guard status == noErr else { stop(); throw RouterError.ioProc(status) }

        status = AudioDeviceStart(aggregateID, procID)
        guard status == noErr else { stop(); throw RouterError.start(status) }
        speakerUID = speaker.uid
    }

    func stop() {
        if aggregateID != kAudioObjectUnknown, let procID {
            AudioDeviceStop(aggregateID, procID)
            AudioDeviceDestroyIOProcID(aggregateID, procID)
        }
        procID = nil
        if aggregateID != kAudioObjectUnknown {
            AudioHardwareDestroyAggregateDevice(aggregateID)
            aggregateID = AudioObjectID(kAudioObjectUnknown)
        }
        if tapID != kAudioObjectUnknown {
            AudioHardwareDestroyProcessTap(tapID)
            tapID = AudioObjectID(kAudioObjectUnknown)
        }
        speakerUID = nil
    }

    // ----- Real-time audio thread: no allocation, no locks -----

    /// Copies the captured sound (32-bit float, interleaved per buffer) to the speaker's channels with the gain.
    nonisolated static func render(input: UnsafePointer<AudioBufferList>,
                                   output: UnsafeMutablePointer<AudioBufferList>,
                                   state: RenderState) {
        let inputs = UnsafeMutableAudioBufferListPointer(UnsafeMutablePointer(mutating: input))
        let outputs = UnsafeMutableAudioBufferListPointer(output)
        let firstInput = min(state.skipInputBuffers, inputs.count)

        // How many captured channels and frames there are.
        var inputChannels = 0
        var inputFrames = Int.max
        for i in firstInput..<inputs.count {
            let channels = Int(inputs[i].mNumberChannels)
            guard channels > 0, inputs[i].mData != nil else { continue }
            inputChannels += channels
            inputFrames = min(inputFrames, Int(inputs[i].mDataByteSize) / (4 * channels))
        }

        let start = state.gain[1]
        let target = state.gain[0]
        var outputChannel = 0

        for o in 0..<outputs.count {
            let channels = Int(outputs[o].mNumberChannels)
            guard channels > 0, let raw = outputs[o].mData else { continue }
            let out = raw.assumingMemoryBound(to: Float.self)
            let frames = Int(outputs[o].mDataByteSize) / (4 * channels)
            out.update(repeating: 0, count: frames * channels)

            if inputChannels > 0 {
                let usable = min(frames, inputFrames)
                for c in 0..<channels {
                    // Output channel k plays captured channel k (mono or extra channels repeat the last one).
                    let wanted = min(outputChannel + c, inputChannels - 1)
                    guard let (source, stride, offset) = channelPointer(inputs, from: firstInput, channel: wanted) else { continue }
                    let step = usable > 0 ? (target - start) / Float(usable) : 0
                    var gain = start
                    for f in 0..<usable {
                        gain += step
                        out[f * channels + c] = source[f * stride + offset] * gain
                    }
                }
            }
            outputChannel += channels
        }
        state.gain[1] = target
    }

    /// Finds captured channel number `channel`: its buffer, how many channels that buffer interleaves, and its place in it.
    nonisolated private static func channelPointer(_ buffers: UnsafeMutableAudioBufferListPointer, from first: Int,
                                                   channel: Int) -> (UnsafeMutablePointer<Float>, Int, Int)? {
        var remaining = channel
        for i in first..<buffers.count {
            let channels = Int(buffers[i].mNumberChannels)
            guard channels > 0, let raw = buffers[i].mData else { continue }
            if remaining < channels { return (raw.assumingMemoryBound(to: Float.self), channels, remaining) }
            remaining -= channels
        }
        return nil
    }
}
