using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace JblVolumeControls
{
    /// <summary>Settings from %APPDATA%\JBLVolumeControls\settings.ini (simple "key = value" lines).</summary>
    sealed class Settings
    {
        public string DeviceName = "Speakers (Zgmicro AUDIO)";
        public double MinDb = -50;
        public double MaxDb = 0;

        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Id); }
        }

        public static string FilePath
        {
            get { return Path.Combine(Folder, "settings.ini"); }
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
                settings.WriteDefaultFile();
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

        void KeepInRange()
        {
            MaxDb = Math.Min(MaxDb, 0);                 // app volume can only turn sound down
            MinDb = Math.Min(MinDb, MaxDb - 1);
            MinDb = Math.Max(MinDb, -96);
        }

        void WriteDefaultFile()
        {
            Directory.CreateDirectory(Folder);
            string text =
                "# " + AppInfo.Name + " settings. Saved changes are picked up automatically.\r\n" +
                "#\r\n" +
                "# The Windows volume slider for this device is mapped evenly in decibels:\r\n" +
                "#   1% = min_db, 100% = max_db, 0% = silent.\r\n" +
                "# With -50 to 0, each 2% volume-key step is 1 dB.\r\n" +
                "# Low settings too quiet? Raise min_db (e.g. -40). Want finer steps at the bottom? Lower it (e.g. -60).\r\n" +
                "\r\n" +
                "device = " + DeviceName + "\r\n" +
                "min_db = " + MinDb.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                "max_db = " + MaxDb.ToString(CultureInfo.InvariantCulture) + "\r\n";
            File.WriteAllText(FilePath, text, new UTF8Encoding(false));
        }
    }
}
