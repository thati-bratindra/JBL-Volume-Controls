using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JblVolumeControls
{
    /// <summary>
    /// The first time the app is run from anywhere else (Downloads, Documents, a zip), it copies itself to
    /// %LOCALAPPDATA%\Programs\JBLVolumeControls and starts from there, the same place install.ps1 uses.
    /// "Start with Windows" then keeps working after the downloaded file is deleted or moved, and the app
    /// doesn't depend on OneDrive, which often syncs Documents. Run with --here to skip this.
    /// </summary>
    static class SelfInstall
    {
        public const string JustInstalledArg = "--installed";

        public static string Folder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    @"Programs\" + AppInfo.Id);
            }
        }

        static string Target { get { return Path.Combine(Folder, AppInfo.Id + ".exe"); } }

        public static bool IsInstalledCopy { get { return SamePath(Application.ExecutablePath, Target); } }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFile(string path);

        /// <summary>
        /// Installs this copy and starts the installed one. Returns true if this copy should now exit,
        /// false to keep running from here (already installed, or installing failed).
        /// </summary>
        public static bool Run()
        {
            if (IsInstalledCopy) return false;
            try
            {
                string self = Application.ExecutablePath;
                bool sameVersion = File.Exists(Target) && SameContents(self, Target);

                CloseOtherCopies(sameVersion);
                if (!sameVersion)
                {
                    Directory.CreateDirectory(Folder);
                    CopyWithRetries(self, Target);
                }
                // Windows already asked about the downloaded file; don't ask again for the copy.
                DeleteFile(Target + ":Zone.Identifier");

                Process.Start(new ProcessStartInfo(Target, sameVersion ? "" : JustInstalledArg)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Folder,
                });
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Closes copies running from other places (an older download, say) so the installed copy can take
        /// over, and the installed copy too when it's about to be replaced.
        /// </summary>
        static void CloseOtherCopies(bool keepInstalledCopy)
        {
            int me = Process.GetCurrentProcess().Id;
            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    if (process.Id == me) continue;
                    string name = process.ProcessName;
                    if (!name.StartsWith(AppInfo.Id, StringComparison.OrdinalIgnoreCase) ||
                        name.IndexOf("Probe", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (keepInstalledCopy && SamePath(process.MainModule.FileName, Target)) continue;

                    process.Kill();                 // like Exit: app volumes stay where they are
                    process.WaitForExit(3000);
                }
                catch (Exception) { }               // not ours to look at, or already gone
                finally { process.Dispose(); }
            }
        }

        static void CopyWithRetries(string from, string to)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { File.Copy(from, to, true); return; }
                catch (IOException)
                {
                    if (attempt == 15) throw;
                    Thread.Sleep(200);              // a closed copy can hold its file for a moment
                }
            }
        }

        static bool SameContents(string a, string b)
        {
            byte[] first = File.ReadAllBytes(a), second = File.ReadAllBytes(b);
            if (first.Length != second.Length) return false;
            for (int i = 0; i < first.Length; i++)
                if (first[i] != second[i]) return false;
            return true;
        }

        static bool SamePath(string a, string b)
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
    }
}
