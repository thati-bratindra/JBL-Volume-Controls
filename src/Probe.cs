#if PROBE
// Diagnostic console tool, built as JBLVolumeControlsProbe.exe.
//
//   JBLVolumeControlsProbe.exe            show devices, the slider, the expected volume and each app's volume
//   JBLVolumeControlsProbe.exe --set 30   first move the device's Windows slider to 30% (to test the tray app)
//
// Exit code: 0 = every app matches the curve, 1 = device not found, 2 = some apps don't match.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace JblVolumeControls
{
    static class Probe
    {
        const float MatchTolerance = 0.002f;

        public static int Run(string[] args)
        {
            Settings settings = Settings.Load(false);
            IMMDeviceEnumerator enumerator = AudioDevices.CreateEnumerator();

            Console.WriteLine("Settings: {0}", Settings.FilePath);
            Console.WriteLine("          device = \"{0}\", {1} dB to {2} dB", settings.DeviceName, settings.MinDb, settings.MaxDb);
            Console.WriteLine("Active outputs:");
            foreach (OutputDevice output in AudioDevices.ListActiveOutputs(enumerator))
            {
                Console.WriteLine("  - " + output.Name);
                AudioDevices.Release(output.Device);
            }

            OutputDevice target = AudioDevices.FindOutput(enumerator, settings.DeviceName);
            if (target == null)
            {
                Console.WriteLine("Target device not found.");
                return 1;
            }
            Console.WriteLine("Target:   " + target.Name);

            var windowsSlider = AudioDevices.Activate<IAudioEndpointVolume>(target.Device, AudioDevices.EndpointVolumeId);
            var apps = AudioDevices.Activate<IAudioSessionManager2>(target.Device, AudioDevices.SessionManagerId);

            float? newSlider = ParseSetArgument(args);
            if (newSlider.HasValue)
            {
                Guid noTag = Guid.Empty;
                windowsSlider.SetMasterVolumeLevelScalar(newSlider.Value / 100f, ref noTag);
                Console.WriteLine("Set slider to {0}%", newSlider.Value);
                Thread.Sleep(800);                  // give the tray app time to react
            }

            float slider;
            bool muted;
            windowsSlider.GetMasterVolumeLevelScalar(out slider);
            windowsSlider.GetMute(out muted);
            float expected = DecibelCurve.ToVolume(slider, muted, settings);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Slider:   {0:0.0}%  muted={1}  ->  {2:0.0} dB  =  volume {3:0.00000}",
                slider * 100, muted, DecibelCurve.ToDecibels(slider, settings), expected));

            return PrintApps(apps, expected) == 0 ? 0 : 2;
        }

        static float? ParseSetArgument(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--set") return float.Parse(args[i + 1], CultureInfo.InvariantCulture);
            }
            return null;
        }

        /// <summary>Lists each app on the device. Returns how many don't match the expected volume.</summary>
        static int PrintApps(IAudioSessionManager2 apps, float expected)
        {
            IAudioSessionEnumerator list;
            apps.GetSessionEnumerator(out list);
            int count;
            list.GetCount(out count);
            Console.WriteLine("Apps on device: " + count);

            int mismatches = 0;
            for (int i = 0; i < count; i++)
            {
                object session;
                list.GetSession(i, out session);
                var info = (IAudioSessionControl2)session;
                var appVolume = (ISimpleAudioVolume)session;

                int state;
                uint processId;
                float current;
                info.GetState(out state);
                info.GetProcessId(out processId);
                appVolume.GetMasterVolume(out current);

                bool expired = state == AudioDevices.SessionStateExpired;
                bool matches = expired || Math.Abs(current - expected) < MatchTolerance;
                if (!matches) mismatches++;

                string stateText = expired ? "expired" : (state == 1 ? "active" : "inactive");
                string verdict = expired ? "" : (matches ? "OK" : "MISMATCH");
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,-22} pid {1,-6} {2,-8} volume {3:0.00000}  {4}",
                    AppName(info, processId), processId, stateText, current, verdict));
            }

            Console.WriteLine(mismatches == 0
                ? "Result: all apps match the curve."
                : "Result: " + mismatches + " app(s) do not match.");
            return mismatches;
        }

        static string AppName(IAudioSessionControl2 info, uint processId)
        {
            if (info.IsSystemSoundsSession() == 0) return "System sounds";   // S_OK means "yes"
            try { return Process.GetProcessById((int)processId).ProcessName; }
            catch { return "?"; }
        }
    }
}
#endif
