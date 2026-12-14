using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace JblVolumeControls
{
    /// <summary>
    /// The Settings window: which speaker to control, how quiet 1% and how loud 100% are (typed in dB,
    /// with a note on what 10 dB up or down would do), and the general options. Every change is heard
    /// right away and saved to settings.ini, so there is no Save button.
    /// </summary>
    sealed class SettingsWindow : Form
    {
        const int TypingPauseMilliseconds = 700;
        const double TryStep = 10;              // the "what would 10 dB up or down do" notes

        static readonly Color HelpColor = SystemColors.GrayText;
        static readonly Color GoodColor = Color.FromArgb(16, 124, 16);
        static readonly Color WarningColor = Color.FromArgb(157, 93, 0);

        readonly VolumeController volume;
        readonly Settings working;
        readonly float scale;
        readonly int textWidth;
        readonly Timer typingTimer = new Timer();
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000 };

        ComboBox deviceBox;
        Label deviceStatus, quietestWord, loudestWord, quietestEffect, loudestEffect, stepSummary, liveLevel, saveStatus;
        NumericUpDown quietestBox, loudestBox;
        CurveView curve;
        CheckBox autostartBox, pauseBox;
        bool loading;

        public SettingsWindow(VolumeController volume, Icon icon)
        {
            this.volume = volume;
            working = volume.Settings.Clone();

            Text = AppInfo.Name + " Settings";
            Icon = icon;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.None;     // fonts already follow the screen's DPI; sizes below use Scaled()
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = SystemColors.Window;

            using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
            textWidth = Scaled(420);

            typingTimer.Interval = TypingPauseMilliseconds;
            typingTimer.Tick += delegate { UseTypedDevice(); };

            BuildLayout();
            ShowValues();

            volume.StateChanged += OnVolumeStateChanged;
            Activated += delegate { RefreshDeviceList(); ShowLiveState(); };
            FormClosed += delegate
            {
                volume.StateChanged -= OnVolumeStateChanged;
                UseTypedDevice();                   // keep a name that was still being typed
                typingTimer.Dispose();
            };
        }

        int Scaled(int pixels) { return (int)Math.Round(pixels * scale); }

        /// <summary>On a small screen the window scrolls instead of running off the bottom.</summary>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (Height > area.Height)
            {
                int width = Width + SystemInformation.VerticalScrollBarWidth;
                AutoSize = false;
                AutoScroll = true;
                Size = new Size(width, area.Height);
                Location = new Point(Math.Max(area.Left, Left), area.Top);
            }
        }

        // ----- Layout -----

        void BuildLayout()
        {
            // Two columns under a full-width title: speaker and general options on the left,
            // the volume range and its chart on the right.
            var page = new TableLayoutPanel { AutoSize = true, ColumnCount = 2,
                                              Padding = new Padding(Scaled(20), Scaled(16), Scaled(20), Scaled(16)) };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var intro = Column();
            intro.Controls.Add(Title(AppInfo.Name));
            Label about = Help(
                "In cable mode your speaker ignores the Windows volume. This app reads the Windows volume slider " +
                "and sets every app's volume to match, so the volume keys work again. " +
                "Changes are heard and saved right away; there is no Save button.");
            about.MaximumSize = new Size(textWidth * 2 + Scaled(40), 0);
            intro.Controls.Add(about);
            page.Controls.Add(intro, 0, 0);
            page.SetColumnSpan(intro, 2);

            var left = Column();
            left.Margin = new Padding(0, 0, Scaled(28), 0);
            left.Controls.Add(SectionHeading("1.  Your speaker"));
            left.Controls.Add(BuildSpeakerSection());
            left.Controls.Add(SectionHeading("2.  General"));
            left.Controls.Add(BuildGeneralSection());
            page.Controls.Add(left, 0, 1);

            var right = Column();
            right.Controls.Add(SectionHeading("3.  Volume range"));
            right.Controls.Add(BuildLevelSection());
            page.Controls.Add(right, 1, 1);

            Control buttons = BuildButtons();
            page.Controls.Add(buttons, 0, 2);
            page.SetColumnSpan(buttons, 2);
            Controls.Add(page);
        }

        Control BuildSpeakerSection()
        {
            var section = Column();
            section.Controls.Add(Help(
                "Pick the speaker whose volume doesn't work by itself. For a JBL Charge 5 on a USB-C cable " +
                "that is \"" + Settings.DefaultDeviceName + "\". Only this speaker is changed; " +
                "your other speakers and headphones are left alone."));

            deviceBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = Scaled(330) };
            deviceBox.SelectionChangeCommitted += delegate { BeginInvoke(new MethodInvoker(UseTypedDevice)); };
            deviceBox.TextChanged += delegate
            {
                if (loading) return;
                typingTimer.Stop();
                typingTimer.Start();
            };
            deviceBox.Leave += delegate { UseTypedDevice(); };

            var refresh = new Button { Text = "Refresh list", AutoSize = true };
            refresh.Click += delegate { RefreshDeviceList(); ShowLiveState(); };

            var row = Row();
            row.Controls.Add(deviceBox);
            row.Controls.Add(refresh);
            section.Controls.Add(row);

            deviceStatus = new Label { AutoSize = true, MaximumSize = new Size(textWidth, 0), Margin = new Padding(3, 2, 3, 2) };
            section.Controls.Add(deviceStatus);

            section.Controls.Add(Help("Not in the list? Plug the speaker in, turn on cable mode, then click Refresh list. " +
                                      "You can also type part of the name."));
            section.Controls.Add(Link("Open Windows sound settings", OpenSoundSettings));
            return section;
        }

        Control BuildLevelSection()
        {
            var section = Column();
            section.Controls.Add(Help(
                "Set how quiet the lowest volume is and how loud the highest volume is. The numbers are in " +
                "decibels (dB): 0 is the speaker's full volume, and the more negative the number, the quieter " +
                "(so \u221260 is quieter than \u221250). Type a number and press Enter. Every 1% of volume " +
                "changes the sound by the same amount, so turning it up and down always feels even."));

            var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Margin = new Padding(0, Scaled(6), 0, 0) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            quietestBox = DecibelBox(Settings.LowestDb, -1);
            quietestBox.ValueChanged += delegate { if (!loading) { working.MinDb = (double)quietestBox.Value; Apply(); } };
            quietestWord = WordLabel();
            quietestEffect = Help("");
            AddValueRow(grid, 0, "Minimum volume", quietestBox, quietestWord, quietestEffect);

            loudestBox = DecibelBox(Settings.LowestDb + 1, 0);
            loudestBox.ValueChanged += delegate { if (!loading) { working.MaxDb = (double)loudestBox.Value; Apply(); } };
            loudestWord = WordLabel();
            loudestEffect = Help("");
            AddValueRow(grid, 2, "Maximum volume", loudestBox, loudestWord, loudestEffect);
            section.Controls.Add(grid);

            var presets = Row();
            presets.Controls.Add(new Label { Text = "Quick picks:", AutoSize = true, Margin = new Padding(3, Scaled(7), 3, 3) });
            presets.Controls.Add(PresetButton("Quieter minimum", -60, "Minimum volume −60: the lowest volume is very quiet. Good for listening quietly."));
            presets.Controls.Add(PresetButton("Normal (default)", -50, "Minimum volume −50, maximum volume 0. Good for most people."));
            presets.Controls.Add(PresetButton("Louder minimum", -40, "Minimum volume −40: use this if low volume is too quiet to hear."));
            section.Controls.Add(presets);

            curve = new CurveView(scale) { Size = new Size(textWidth, Scaled(170)), Margin = new Padding(3, Scaled(8), 3, Scaled(4)) };
            section.Controls.Add(curve);

            stepSummary = new Label { AutoSize = true, MaximumSize = new Size(textWidth, 0) };
            section.Controls.Add(stepSummary);

            liveLevel = new Label { AutoSize = true, MaximumSize = new Size(textWidth, 0), Margin = new Padding(3, Scaled(4), 3, 3),
                                    Font = new Font(Font, FontStyle.Bold) };
            section.Controls.Add(liveLevel);
            return section;
        }

        Control BuildGeneralSection()
        {
            var section = Column();

            autostartBox = new CheckBox { Text = "Start with Windows", AutoSize = true };
            autostartBox.CheckedChanged += delegate
            {
                if (loading) return;
                try { Autostart.Set(autostartBox.Checked); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, AppInfo.Name); }
            };
            section.Controls.Add(autostartBox);
            section.Controls.Add(Help("Turns the app on by itself when you sign in, so the volume keys always work.", Scaled(20)));

            pauseBox = new CheckBox { Text = "Pause", AutoSize = true, Margin = new Padding(3, Scaled(6), 3, 0) };
            pauseBox.CheckedChanged += delegate
            {
                if (loading) return;
                volume.SetPaused(pauseBox.Checked);
                ShowLiveState();
            };
            section.Controls.Add(pauseBox);
            section.Controls.Add(Help("Stops changing app volumes until you untick it. Apps stay at their current volume.", Scaled(20)));
            return section;
        }

        Control BuildButtons()
        {
            var bar = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill,
                                             Margin = new Padding(0, Scaled(16), 0, 0) };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var left = Row();
            var restore = new Button { Text = "Restore defaults", AutoSize = true };
            restore.Click += delegate { RestoreDefaults(); };
            left.Controls.Add(restore);
            var advanced = Link("Open settings file", OpenSettingsFile);
            advanced.Margin = new Padding(Scaled(8), Scaled(8), 3, 3);
            left.Controls.Add(advanced);
            bar.Controls.Add(left, 0, 0);

            var close = new Button { Text = "Close", AutoSize = true, MinimumSize = new Size(Scaled(80), 0),
                                     Anchor = AnchorStyles.Right };
            close.Click += delegate { Close(); };
            bar.Controls.Add(close, 1, 0);
            CancelButton = close;

            saveStatus = new Label { AutoSize = true, ForeColor = WarningColor, MaximumSize = new Size(textWidth, 0) };
            bar.Controls.Add(saveStatus, 0, 1);
            bar.SetColumnSpan(saveStatus, 2);
            return bar;
        }

        /// <summary>Name  [ -50 ] dB  1% is very quiet, then a note on what 10 dB up or down would do.</summary>
        void AddValueRow(TableLayoutPanel grid, int row, string name, NumericUpDown box, Label word, Label effect)
        {
            grid.Controls.Add(new Label { Text = name, AutoSize = true, MinimumSize = new Size(Scaled(120), 0),
                                          Margin = new Padding(3, Scaled(6), Scaled(6), 0) }, 0, row);
            var value = Row();
            value.Margin = new Padding(0, Scaled(3), 0, 0);
            value.Controls.Add(box);
            value.Controls.Add(new Label { Text = "dB", AutoSize = true, Margin = new Padding(Scaled(3), Scaled(3), 0, 0) });
            grid.Controls.Add(value, 1, row);
            grid.Controls.Add(word, 2, row);

            effect.Margin = new Padding(3, Scaled(2), 3, Scaled(10));
            grid.Controls.Add(effect, 0, row + 1);
            grid.SetColumnSpan(effect, 3);
        }

        NumericUpDown DecibelBox(double lowest, double highest)
        {
            var box = new NumericUpDown
            {
                Minimum = (decimal)lowest, Maximum = (decimal)highest, DecimalPlaces = 0, Increment = 1,
                Width = Scaled(64), TextAlign = HorizontalAlignment.Right,
            };
            tips.SetToolTip(box, "Type a level in dB and press Enter, or use the arrows.\n" +
                                 "0 dB is the speaker's full volume; each 10 dB lower sounds about half as loud.");
            return box;
        }

        Label WordLabel()
        {
            return new Label { AutoSize = true, Margin = new Padding(Scaled(10), Scaled(6), 3, 0), Font = new Font(Font, FontStyle.Bold) };
        }

        Button PresetButton(string text, int quietest, string tip)
        {
            var button = new Button { Text = text, AutoSize = true };
            tips.SetToolTip(button, tip);
            button.Click += delegate
            {
                working.MinDb = quietest;
                working.MaxDb = 0;
                Apply();
            };
            return button;
        }

        static FlowLayoutPanel Column()
        {
            return new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
        }

        static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0) };
        }

        Label Title(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = new Font(Font.FontFamily, Font.Size * 1.6f, FontStyle.Bold),
                               Margin = new Padding(0, 0, 0, Scaled(4)) };
        }

        Label SectionHeading(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = new Font(Font.FontFamily, Font.Size * 1.2f, FontStyle.Bold),
                               Margin = new Padding(0, Scaled(18), 0, Scaled(4)) };
        }

        Label Help(string text, int indent = 3)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = HelpColor, MaximumSize = new Size(textWidth, 0),
                               Margin = new Padding(indent, 2, 3, 2) };
        }

        static LinkLabel Link(string text, Action onClick)
        {
            var link = new LinkLabel { Text = text, AutoSize = true };
            link.LinkClicked += delegate { onClick(); };
            return link;
        }

        // ----- Showing values -----

        /// <summary>Puts the working settings into the controls without treating that as a change.</summary>
        void ShowValues()
        {
            loading = true;
            try
            {
                RefreshDeviceList();
                deviceBox.Text = working.DeviceName;
                try { autostartBox.Checked = Autostart.IsOn(); } catch { }
                pauseBox.Checked = volume.Paused;
            }
            finally { loading = false; }
            ShowLevels();
            ShowLiveState();
        }

        void RefreshDeviceList()
        {
            bool wasLoading = loading;
            loading = true;
            try
            {
                string typed = deviceBox.Text;
                deviceBox.BeginUpdate();
                deviceBox.Items.Clear();
                try
                {
                    IMMDeviceEnumerator enumerator = AudioDevices.CreateEnumerator();
                    foreach (OutputDevice output in AudioDevices.ListActiveOutputs(enumerator))
                    {
                        deviceBox.Items.Add(output.Name);
                        AudioDevices.Release(output.Device);
                    }
                    AudioDevices.Release(enumerator);
                }
                catch (Exception) { }               // no audio service: leave the list empty
                deviceBox.EndUpdate();
                deviceBox.Text = typed;
            }
            finally { loading = wasLoading; }
        }

        /// <summary>Puts the levels in the boxes and updates the words, the 10 dB notes and the chart.</summary>
        void ShowLevels()
        {
            bool wasLoading = loading;
            loading = true;
            try
            {
                quietestBox.Value = Clamp(working.MinDb, quietestBox);
                loudestBox.Value = Clamp(working.MaxDb, loudestBox);
            }
            finally { loading = wasLoading; }

            double min = working.MinDb, max = working.MaxDb;
            quietestWord.Text = DescribeQuietest(min);
            loudestWord.Text = DescribeLoudest(max);
            quietestEffect.Text = QuietestEffect(min, max);
            loudestEffect.Text = LoudestEffect(min, max);

            stepSummary.Text = string.Format(CultureInfo.InvariantCulture,
                "Each 1% of volume changes the sound by {0:0.0#} dB. " +
                "(10 dB quieter sounds about half as loud.)", StepPerPercent(min, max));

            curve.MinDb = min;
            curve.MaxDb = max;
            curve.Invalidate();
        }

        /// <summary>In plain words: what a higher or lower minimum (10 dB either way) would do.</summary>
        static string QuietestEffect(double min, double max)
        {
            double up = Math.Min(min + TryStep, max - 1);
            double down = Math.Max(min - TryStep, Settings.LowestDb);
            double now = StepPerPercent(min, max);
            string text = "";
            if (up > min)
                text += string.Format(CultureInfo.InvariantCulture,
                    "Higher number, like {0}: the lowest volume gets {1}, and each 1% of volume " +
                    "changes the sound a little less ({2:0.0#} dB instead of {3:0.0#} dB).",
                    Number(up), Loudness(up - min), StepPerPercent(up, max), now);
            if (down < min)
                text += (text.Length > 0 ? "\n" : "") + string.Format(CultureInfo.InvariantCulture,
                    "Lower number, like {0}: the lowest volume gets {1}, and each 1% " +
                    "changes the sound a little more ({2:0.0#} dB instead of {3:0.0#} dB).",
                    Number(down), Loudness(down - min), StepPerPercent(down, max), now);
            return text;
        }

        /// <summary>In plain words: what a higher or lower maximum (10 dB either way) would do.</summary>
        static string LoudestEffect(double min, double max)
        {
            double up = Math.Min(max + TryStep, 0);
            double down = Math.Max(max - TryStep, min + 1);
            string text = up > max
                ? string.Format(CultureInfo.InvariantCulture,
                    "Higher number, like {0}: the highest volume gets {1}. 0 is the speaker's full volume.",
                    Number(up), Loudness(up - max))
                : "0 is the highest it can go: the speaker's full volume. This app can't make it any louder than that.";
            if (down < max)
                text += "\n" + string.Format(CultureInfo.InvariantCulture,
                    "Lower number, like {0}: the highest volume gets {1}, so it can never get too loud.",
                    Number(down), Loudness(down - max));
            return text;
        }

        static double StepPerPercent(double min, double max) { return (max - min) / 100; }

        /// <summary>A dB value as people would type it, with a real minus sign, e.g. "−50".</summary>
        static string Number(double db) { return db.ToString("0.#", CultureInfo.InvariantCulture).Replace('-', '\u2212'); }

        /// <summary>How a change of this many dB sounds: +10 dB is about twice as loud, −10 dB about half.</summary>
        static string Loudness(double change)
        {
            if (Math.Abs(change - 10) < 0.05) return "about twice as loud";
            if (Math.Abs(change + 10) < 0.05) return "about half as loud";
            return "about " + Math.Round(100 * Math.Pow(2, change / 10)) + "% as loud";
        }

        static decimal Clamp(double value, NumericUpDown box)
        {
            return Math.Max(box.Minimum, Math.Min(box.Maximum, (decimal)value));
        }

        void OnVolumeStateChanged(object sender, EventArgs e)
        {
            if (!IsDisposed) ShowLiveState();
        }

        /// <summary>The speaker's connection and current level, shown under the speaker list and the chart.</summary>
        void ShowLiveState()
        {
            bool connectedToThis = volume.IsConnected &&
                string.Equals(volume.Settings.DeviceName, working.DeviceName, StringComparison.OrdinalIgnoreCase);

            if (connectedToThis)
            {
                deviceStatus.Text = "✓  Connected to " + volume.DeviceName;
                deviceStatus.ForeColor = GoodColor;
            }
            else
            {
                deviceStatus.Text = "⚠  No plugged-in speaker matches this name right now. " +
                                    "The app keeps looking and connects as soon as it appears.";
                deviceStatus.ForeColor = WarningColor;
            }

            if (!connectedToThis) liveLevel.Text = "Right now: speaker not connected.";
            else if (volume.Muted) liveLevel.Text = "Right now: muted (silent).";
            else if (volume.Slider < 0.001f) liveLevel.Text = "Right now: Windows volume at 0% (silent).";
            else liveLevel.Text = string.Format(CultureInfo.InvariantCulture, "Right now: Windows volume at {0:0}%  →  {1}",
                                                volume.Slider * 100, Decibels(DecibelCurve.ToDecibels(volume.Slider, working)));
            if (connectedToThis && volume.Paused) liveLevel.Text += "  (paused, so nothing is changed)";

            curve.Slider = connectedToThis ? (float?)volume.Slider : null;
            curve.Muted = volume.Muted;
            curve.Invalidate();

            if (pauseBox.Checked != volume.Paused)
            {
                loading = true;
                pauseBox.Checked = volume.Paused;
                loading = false;
            }
        }

        static string DescribeQuietest(double db)
        {
            if (db >= -30) return "fairly loud";
            if (db >= -45) return "quiet";
            if (db >= -60) return "very quiet";
            return "barely audible";
        }

        static string DescribeLoudest(double db)
        {
            if (db >= -0.05) return "full volume";
            return "about " + Math.Round(100 * Math.Pow(2, db / 10)) + "% of full volume";
        }

        /// <summary>For example "−50 dB", with a real minus sign.</summary>
        public static string Decibels(double db)
        {
            return db.ToString("0.#", CultureInfo.InvariantCulture).Replace('-', '−') + " dB";
        }

        // ----- Changes -----

        void UseTypedDevice()
        {
            typingTimer.Stop();
            if (IsDisposed) return;
            string name = deviceBox.Text.Trim();
            if (name.Length == 0 || name == working.DeviceName) return;
            working.DeviceName = name;
            Apply();
        }

        void RestoreDefaults()
        {
            working.DeviceName = Settings.DefaultDeviceName;
            working.MinDb = Settings.DefaultMinDb;
            working.MaxDb = Settings.DefaultMaxDb;
            ShowValues();
            Apply();
        }

        /// <summary>Uses the working settings now (so the change can be heard) and saves them.</summary>
        void Apply()
        {
            working.KeepInRange();
            Settings copy = working.Clone();
            volume.UseSettings(copy);
            try
            {
                copy.Save();
                saveStatus.Text = "";
            }
            catch (Exception ex)
            {
                saveStatus.Text = "Couldn't save the settings file: " + ex.Message;
            }
            ShowLevels();
            ShowLiveState();
        }

        static void OpenSoundSettings()
        {
            try { Process.Start("ms-settings:sound"); }                  // Windows 10 (1703 and later) and 11
            catch
            {
                try { Process.Start("control.exe", "mmsys.cpl"); }       // the classic Sound window
                catch { }
            }
        }

        static void OpenSettingsFile()
        {
            try { Process.Start("notepad.exe", "\"" + Settings.FilePath + "\""); } catch { }
        }
    }

    /// <summary>Chart of the volume slider (across, in %) against the level in dB (up), with the current position.</summary>
    sealed class CurveView : Control
    {
        static readonly Color LineColor = Color.FromArgb(0, 120, 170);
        static readonly Color NowColor = Color.FromArgb(230, 120, 0);

        readonly float scale;
        public double MinDb = Settings.DefaultMinDb;
        public double MaxDb = Settings.DefaultMaxDb;
        public float? Slider;
        public bool Muted;

        public CurveView(float scale)
        {
            this.scale = scale;
            BackColor = Color.White;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            Font font = Font;
            float lineHeight = font.Height;
            float left = g.MeasureString("−88 dB", font).Width + 6 * scale;
            float right = Width - g.MeasureString("100%", font).Width / 2 - 2 * scale;
            float top = lineHeight / 2 + 2 * scale;
            float silentRow = Height - lineHeight * 2 - 6 * scale;      // the "silent" row, below the line
            float bottom = silentRow - lineHeight - 2 * scale;          // where 1% (the quietest level) sits
            double range = Math.Max(1, MaxDb - MinDb);

            Func<double, float> x = slider => left + (float)slider * (right - left);
            Func<double, float> y = db => top + (float)((MaxDb - db) / range) * (bottom - top);

            using (var grid = new Pen(Color.FromArgb(228, 228, 228), 1))
            using (var text = new SolidBrush(Color.FromArgb(110, 110, 110)))
            using (var alignRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            using (var alignCentre = new StringFormat { Alignment = StringAlignment.Center })
            {
                // Level lines every 10 dB (5 dB when the range is small), plus the quietest level itself.
                double step = range > 30 ? 10 : 5;
                for (double db = Math.Ceiling(MinDb / step) * step; db <= MaxDb + 0.01; db += step)
                {
                    g.DrawLine(grid, left, y(db), right, y(db));
                    if (y(MinDb) - y(db) >= lineHeight * 0.9)
                        g.DrawString(SettingsWindow.Decibels(db), font, text, left - 4 * scale, y(db), alignRight);
                }
                g.DrawString(SettingsWindow.Decibels(MinDb), font, text, left - 4 * scale, y(MinDb), alignRight);
                g.DrawString("silent", font, text, left - 4 * scale, silentRow, alignRight);

                for (int percent = 0; percent <= 100; percent += 25)
                {
                    g.DrawLine(grid, x(percent / 100.0), top, x(percent / 100.0), silentRow);
                    g.DrawString(percent + "%", font, text, x(percent / 100.0), silentRow + 3 * scale, alignCentre);
                }
                g.DrawString("Windows volume slider", font, text, (left + right) / 2, silentRow + lineHeight + 3 * scale, alignCentre);
            }

            using (var line = new Pen(LineColor, 2.5f * scale))
            using (var jump = new Pen(LineColor, 1.5f * scale) { DashStyle = DashStyle.Dash })
            using (var dot = new SolidBrush(LineColor))
            {
                g.DrawLine(jump, x(0), silentRow, x(0.01), y(MinDb));
                g.DrawLine(line, x(0.01), y(MinDb), x(1), y(MaxDb));

                // Evenly spaced marks every 10% show that each step is the same size.
                float r = 2.2f * scale;
                for (int percent = 10; percent <= 100; percent += 10)
                {
                    double db = MinDb + (MaxDb - MinDb) * percent / 100.0;
                    g.FillEllipse(dot, x(percent / 100.0) - r, y(db) - r, 2 * r, 2 * r);
                }
            }

            if (Slider.HasValue) DrawNow(g, x, y, silentRow);
        }

        void DrawNow(Graphics g, Func<double, float> x, Func<double, float> y, float silentRow)
        {
            float slider = Math.Min(Slider.Value, 1f);
            bool silent = Muted || slider < 0.001f;
            float px = x(silent ? 0 : slider);
            float py = silent ? silentRow : y(MinDb + (MaxDb - MinDb) * slider);
            float r = 5.5f * scale;

            using (var fill = new SolidBrush(NowColor))
            using (var ring = new Pen(Color.White, 2 * scale))
            {
                g.FillEllipse(fill, px - r, py - r, 2 * r, 2 * r);
                g.DrawEllipse(ring, px - r, py - r, 2 * r, 2 * r);
            }
            using (var brush = new SolidBrush(Color.FromArgb(180, 90, 0)))
            {
                // Below and to the right of the dot, where the rising line never is.
                SizeF size = g.MeasureString("now", Font);
                float lx = Math.Min(px + r + 2 * scale, Width - size.Width - 2);
                float ly = Math.Min(py + 1, Height - size.Height - 2);
                g.DrawString("now", Font, brush, lx, ly);
            }
        }
    }
}
