using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace JblVolumeControls
{
    /// <summary>The tray icon and its menu. Runs everything on the UI thread.</summary>
    sealed class TrayApp : ApplicationContext
    {
        const int CheckEveryMilliseconds = 2000;
        const int TooltipMaxLength = 63;            // Windows limit for tray tooltips

        readonly Control uiThread = new Control();
        readonly VolumeController volume;
        readonly NotifyIcon trayIcon = new NotifyIcon();
        readonly Icon workingIcon = TrayIcons.Working();
        readonly Icon idleIcon = TrayIcons.Idle();
        readonly System.Windows.Forms.Timer checkTimer = new System.Windows.Forms.Timer();
        readonly FileSystemWatcher settingsWatcher;

        ToolStripMenuItem statusItem, pauseItem, autostartItem;
        SettingsWindow settingsWindow;
        volatile bool settingsChanged;

        public TrayApp(bool justInstalled)
        {
            uiThread.CreateControl();
            IntPtr handle = uiThread.Handle;        // creating the handle lets other threads post work to us

            volume = new VolumeController(uiThread, Settings.Load(true));
            volume.StateChanged += delegate { ShowStatus(); };

            trayIcon.ContextMenuStrip = BuildMenu();
            trayIcon.Icon = idleIcon;
            trayIcon.Text = AppInfo.Name;
            trayIcon.DoubleClick += delegate { OpenSettings(); };
            trayIcon.Visible = true;

            settingsWatcher = WatchSettingsFile();

            checkTimer.Interval = CheckEveryMilliseconds;
            checkTimer.Tick += delegate { OnTimer(); };
            checkTimer.Start();

            volume.Check(true);
            ShowStatus();

            // Keeps working the old way if this fails.
            try { Autostart.UpgradeOldEntry(SelfInstall.IsInstalledCopy); } catch { }

            if (justInstalled)
                trayIcon.ShowBalloonTip(10000, AppInfo.Name + " is ready",
                    "It's installed on this PC now, so you can delete the file you downloaded. " +
                    "Right-click this icon for Settings and Start with Windows.", ToolTipIcon.Info);
        }

        ContextMenuStrip BuildMenu()
        {
            statusItem = new ToolStripMenuItem("Starting...") { Enabled = false };
            pauseItem = new ToolStripMenuItem("Pause", null, delegate { TogglePause(); });
            autostartItem = new ToolStripMenuItem("Start with Windows", null, delegate { ToggleAutostart(); });

            var settingsItem = new ToolStripMenuItem("Settings...", null, delegate { OpenSettings(); });
            settingsItem.Font = new Font(settingsItem.Font, FontStyle.Bold);   // also what double-clicking the icon does

            var menu = new ContextMenuStrip();
            menu.Items.Add(statusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(settingsItem);
            menu.Items.Add(pauseItem);
            menu.Items.Add(autostartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { Exit(); }));

            menu.Opening += delegate
            {
                try { autostartItem.Checked = Autostart.IsOn(); } catch { }
                ShowStatus();
            };
            return menu;
        }

        /// <summary>Reloads the settings soon after the file is saved.</summary>
        FileSystemWatcher WatchSettingsFile()
        {
            var watcher = new FileSystemWatcher(Settings.Folder, Path.GetFileName(Settings.FilePath));
            watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size;
            FileSystemEventHandler onChange = delegate
            {
                settingsChanged = true;
                try { uiThread.BeginInvoke(new MethodInvoker(ReloadSettings)); } catch { }
            };
            watcher.Changed += onChange;
            watcher.Created += onChange;
            watcher.Renamed += delegate { onChange(null, null); };
            watcher.EnableRaisingEvents = true;
            return watcher;
        }

        void OnTimer()
        {
            if (settingsChanged) ReloadSettings();  // retry if the file was busy last time
            volume.Check(false);
        }

        void ReloadSettings()
        {
            if (!settingsChanged) return;
            try
            {
                Thread.Sleep(100);                  // let the editor finish writing
                Settings settings = Settings.Load(false);
                settingsChanged = false;
                if (!settings.SameAs(volume.Settings)) volume.UseSettings(settings);   // the Settings window already applied its own saves
            }
            catch (IOException) { }                 // file still busy: OnTimer tries again
        }

        void TogglePause()
        {
            volume.SetPaused(!volume.Paused);
            pauseItem.Checked = volume.Paused;
        }

        void ToggleAutostart()
        {
            try { Autostart.Set(!Autostart.IsOn()); }
            catch (Exception ex) { MessageBox.Show(ex.Message, AppInfo.Name); }
        }

        void OpenSettings()
        {
            if (settingsWindow == null || settingsWindow.IsDisposed)
            {
                settingsWindow = new SettingsWindow(volume, workingIcon);
                settingsWindow.Show();
            }
            if (settingsWindow.WindowState == FormWindowState.Minimized) settingsWindow.WindowState = FormWindowState.Normal;
            settingsWindow.Activate();
        }

        void ShowStatus()
        {
            string level = DescribeLevel();
            statusItem.Text = volume.IsConnected
                ? volume.DeviceName + ": " + level
                : "Waiting for " + volume.Settings.DeviceName;

            string tooltip = AppInfo.Name + ": " + (volume.IsConnected ? level : "speaker not connected");
            trayIcon.Text = tooltip.Length > TooltipMaxLength ? tooltip.Substring(0, TooltipMaxLength) : tooltip;
            trayIcon.Icon = volume.IsConnected && !volume.Paused ? workingIcon : idleIcon;
            pauseItem.Checked = volume.Paused;      // Pause can also be changed in the Settings window
        }

        /// <summary>For example "42% = -29.0 dB", "muted" or "0% (silent)".</summary>
        string DescribeLevel()
        {
            string level;
            if (volume.Muted) level = "muted";
            else if (volume.Slider < 0.001f) level = "0% (silent)";
            else level = string.Format(CultureInfo.InvariantCulture, "{0:0}% = {1:0.0} dB",
                volume.Slider * 100, DecibelCurve.ToDecibels(volume.Slider, volume.Settings));
            return volume.Paused ? level + " (paused)" : level;
        }

        /// <summary>Stops and leaves app volumes where they are, so nothing suddenly gets loud.</summary>
        void Exit()
        {
            checkTimer.Stop();
            if (settingsWindow != null && !settingsWindow.IsDisposed) settingsWindow.Close();
            settingsWatcher.EnableRaisingEvents = false;
            volume.Stop();
            trayIcon.Visible = false;
            trayIcon.Dispose();
            ExitThread();
        }
    }
}
