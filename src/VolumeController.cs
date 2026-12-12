using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JblVolumeControls
{
    /// <summary>
    /// Keeps the volume of every app playing on the chosen device in line with that device's
    /// Windows volume slider, using the decibel curve.
    ///
    /// Windows tells us when the slider moves and when a new app starts playing. Those calls arrive
    /// on background threads, so they only queue work for the UI thread, where everything else runs.
    /// </summary>
    sealed class VolumeController : IAudioEndpointVolumeCallback, IAudioSessionNotification
    {
        /// <summary>
        /// Some apps set their own volume right after they start. After a new app appears, the curve
        /// is applied again on this many of the following timer checks.
        /// </summary>
        const int RecheckCountAfterNewApp = 2;

        /// <summary>App volumes closer than this to the target are left alone.</summary>
        const float Tolerance = 0.00005f;

        /// <summary>Tags the volume changes this app makes.</summary>
        static Guid changeTag = new Guid("3D7C1E52-9A4B-4F0E-8C61-5B2A9E7D4F10");

        readonly Control uiThread;
        readonly IMMDeviceEnumerator enumerator = AudioDevices.CreateEnumerator();

        // Set while connected to the device.
        IMMDevice device;
        IAudioEndpointVolume windowsSlider;
        IAudioSessionManager2 apps;

        int updateQueued;                   // 1 while an update is waiting to run on the UI thread
        volatile int rechecksLeft;
        float lastSlider = -1f;
        bool lastMuted;

        public VolumeController(Control uiThread, Settings settings)
        {
            this.uiThread = uiThread;
            Settings = settings;
        }

        public Settings Settings { get; private set; }
        public bool Paused { get; private set; }
        public bool IsConnected { get { return windowsSlider != null; } }
        public string DeviceName { get; private set; }
        public float Slider { get; private set; }
        public bool Muted { get; private set; }

        /// <summary>Raised on the UI thread whenever something shown in the tray may have changed.</summary>
        public event EventHandler StateChanged;

        public void UseSettings(Settings settings)
        {
            bool otherDevice = !string.Equals(settings.DeviceName, Settings.DeviceName, StringComparison.OrdinalIgnoreCase);
            Settings = settings;
            if (otherDevice) Disconnect();
            Check(true);
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Check(true);
        }

        /// <summary>
        /// Called by a timer every few seconds: connects when the device appears, disconnects when it
        /// goes away, and catches any slider change Windows didn't report.
        /// </summary>
        /// <param name="always">Apply the curve even if the slider hasn't moved.</param>
        public void Check(bool always)
        {
            try
            {
                if (device == null)
                {
                    Connect();
                    return;
                }

                uint state;
                device.GetState(out state);
                if (state != AudioDevices.StateActive)
                {
                    Disconnect();
                    return;
                }

                if (rechecksLeft > 0)
                {
                    rechecksLeft--;
                    always = true;
                }

                float slider;
                bool muted;
                ReadWindowsSlider(out slider, out muted);
                if (always || slider != lastSlider || muted != lastMuted) Update();
            }
            catch (Exception)
            {
                Disconnect();                       // usually the device was unplugged
            }
        }

        public void Stop()
        {
            Disconnect();
        }

        void Connect()
        {
            OutputDevice found = AudioDevices.FindOutput(enumerator, Settings.DeviceName);
            if (found == null) return;

            device = found.Device;
            DeviceName = found.Name;
            try
            {
                windowsSlider = AudioDevices.Activate<IAudioEndpointVolume>(device, AudioDevices.EndpointVolumeId);
                apps = AudioDevices.Activate<IAudioSessionManager2>(device, AudioDevices.SessionManagerId);

                // Windows only reports new apps after the app list has been read once.
                IAudioSessionEnumerator list;
                apps.GetSessionEnumerator(out list);
                AudioDevices.Release(list);

                apps.RegisterSessionNotification(this);
                windowsSlider.RegisterControlChangeNotify(this);

                rechecksLeft = RecheckCountAfterNewApp;
                Update();
            }
            catch (Exception)
            {
                Disconnect();
            }
        }

        void Disconnect()
        {
            if (windowsSlider != null)
            {
                try { windowsSlider.UnregisterControlChangeNotify(this); } catch { }
                AudioDevices.Release(windowsSlider);
                windowsSlider = null;
            }
            if (apps != null)
            {
                try { apps.UnregisterSessionNotification(this); } catch { }
                AudioDevices.Release(apps);
                apps = null;
            }
            AudioDevices.Release(device);
            device = null;
            lastSlider = -1f;
            OnStateChanged();
        }

        /// <summary>Reads the slider and sets every app on the device to the matching volume.</summary>
        void Update()
        {
            if (windowsSlider == null) return;

            float slider;
            bool muted;
            ReadWindowsSlider(out slider, out muted);
            lastSlider = Slider = slider;
            lastMuted = Muted = muted;

            if (!Paused) SetEveryAppVolume(DecibelCurve.ToVolume(slider, muted, Settings));
            OnStateChanged();
        }

        void ReadWindowsSlider(out float slider, out bool muted)
        {
            windowsSlider.GetMasterVolumeLevelScalar(out slider);
            windowsSlider.GetMute(out muted);
        }

        void SetEveryAppVolume(float volume)
        {
            IAudioSessionEnumerator list;
            apps.GetSessionEnumerator(out list);
            try
            {
                int count;
                list.GetCount(out count);
                for (int i = 0; i < count; i++)
                {
                    object session = null;
                    try
                    {
                        list.GetSession(i, out session);
                        SetAppVolume(session, volume);
                    }
                    catch (COMException) { }        // the app closed while we were looping
                    catch (InvalidCastException) { }
                    finally { AudioDevices.Release(session); }
                }
            }
            finally { AudioDevices.Release(list); }
        }

        static void SetAppVolume(object session, float volume)
        {
            int state;
            ((IAudioSessionControl2)session).GetState(out state);
            if (state == AudioDevices.SessionStateExpired) return;

            var app = (ISimpleAudioVolume)session;
            float current;
            app.GetMasterVolume(out current);
            if (Math.Abs(current - volume) > Tolerance) app.SetMasterVolume(volume, ref changeTag);
        }

        void OnStateChanged()
        {
            EventHandler handler = StateChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        // ----- Calls from Windows (background threads): queue an Update on the UI thread -----

        int IAudioEndpointVolumeCallback.OnNotify(IntPtr notificationData)
        {
            QueueUpdate();
            return 0;
        }

        int IAudioSessionNotification.OnSessionCreated(IntPtr newSession)
        {
            rechecksLeft = RecheckCountAfterNewApp;
            QueueUpdate();
            return 0;
        }

        void QueueUpdate()
        {
            bool alreadyQueued = Interlocked.Exchange(ref updateQueued, 1) == 1;
            if (alreadyQueued) return;
            try { uiThread.BeginInvoke(new MethodInvoker(RunQueuedUpdate)); }
            catch { Interlocked.Exchange(ref updateQueued, 0); }
        }

        void RunQueuedUpdate()
        {
            Interlocked.Exchange(ref updateQueued, 0);
            try { Update(); }
            catch (Exception) { Disconnect(); }
        }
    }
}
