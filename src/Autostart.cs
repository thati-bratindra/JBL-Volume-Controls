using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JblVolumeControls
{
    /// <summary>"Start with Windows", using the current user's Run key (no admin rights needed).</summary>
    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool IsOn()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string command = key == null ? null : key.GetValue(AppInfo.Id) as string;
                return command != null &&
                       command.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        public static void Set(bool on)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(AppInfo.Id, "\"" + Application.ExecutablePath + "\"");
                else key.DeleteValue(AppInfo.Id, false);
            }
        }
    }
}
