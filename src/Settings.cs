using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace JblVolumeControls
{
    /// <summary>Settings from %APPDATA%\JBLVolumeControls\settings.ini (simple "key = value" lines).</summary>
    sealed class Settings
    {
        public const string DefaultDeviceName = "Speakers (Zgmicro AUDIO)";
        public const double DefaultMinDb = -50;
        public const double DefaultMaxDb = 0;

        /// <summary>Quietest allowed value for min_db.</summary>
        public const double LowestDb = -96;

        public string DeviceName = DefaultDeviceName;
        public double MinDb = DefaultMinDb;
        public double MaxDb = DefaultMaxDb;

        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Id); }
        }

        public static string FilePath
        {
            get { return Path.Combine(Folder, "settings.ini"); }
        }

        public Settings Clone()
        {
            return new Settings { DeviceName = DeviceName, MinDb = MinDb, MaxDb = MaxDb };
        }

        public bool SameAs(Settings other)
        {
            return other != null && DeviceName == other.DeviceName && MinDb == other.MinDb && MaxDb == other.MaxDb;
        }

        /// <summary>Reads the settings file. Missing values keep their defaults.</summary>
        /// <param name="createIfMissing">Write a commented default file when there is none yet.</param>
        public static Settings Load(bool createIfMissing)
        {
            var settings = new Settings();
            if (File.Exists(FilePath))
            {
                foreach (string line in File.ReadAllLines(FilePath)) settings.ReadLine(line);
                settings.KeepInRange();
            }
            else if (createIfMissing)
            {
                settings.Save();
            }
            return settings;
        }

        void ReadLine(string line)
        {
            line = line.Trim();
            bool isComment = line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("[");
            int equals = line.IndexOf('=');
            if (line.Length == 0 || isComment || equals < 0) return;

            string key = line.Substring(0, equals).Trim().ToLowerInvariant();
            string value = line.Substring(equals + 1).Trim().Trim('"');
            double number;
            bool isNumber = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

            if (key == "device" && value.Length > 0) DeviceName = value;
            else if (key == "min_db" && isNumber) MinDb = number;
            else if (key == "max_db" && isNumber) MaxDb = number;
        }

        /// <summary>Fixes values that can't work, such as a quietest level above the loudest.</summary>
        public void KeepInRange()
        {
            MaxDb = Math.Min(MaxDb, 0);                 // app volume can only turn sound down
            MinDb = Math.Min(MinDb, MaxDb - 1);
            MinDb = Math.Max(MinDb, LowestDb);
        }

        /// <summary>Writes these settings to the file, with comments that explain each one.</summary>
        public void Save()
        {
            Directory.CreateDirectory(Folder);
            string text =
                "# " + AppInfo.Name + " settings.\r\n" +
                "# Easiest way to change them: right-click the speaker icon by the clock and click Settings.\r\n" +
                "# Changes saved in this file are also picked up automatically.\r\n" +
                "#\r\n" +
                "# device: the speaker's name as shown in Windows sound settings (part of the name works too).\r\n" +
                "# min_db: how loud 1% is. max_db: how loud 100% is (0 = the speaker's full volume).\r\n" +
                "# The Windows volume slider is spread evenly in decibels between them; 0% is silent.\r\n" +
                "# With -50 to 0, each 1% of volume changes the sound by 0.5 dB.\r\n" +
                "# Low settings too quiet? Raise min_db (e.g. -40). Want finer steps at the bottom? Lower it (e.g. -60).\r\n" +
                "\r\n" +
                "device = " + DeviceName + "\r\n" +
                "min_db = " + MinDb.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                "max_db = " + MaxDb.ToString(CultureInfo.InvariantCulture) + "\r\n";
            // Write a new file and swap it in, so the app never reads a half-written one.
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, text, new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
            else File.Move(temporary, FilePath);
        }
    }
}
