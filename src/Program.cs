using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JblVolumeControls
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
#if PROBE
            return Probe.Run(args);
#else
            bool runHere = Array.IndexOf(args, "--here") >= 0;     // for testing a build in place
            bool justInstalled = Array.IndexOf(args, SelfInstall.JustInstalledArg) >= 0;
            if (!runHere && SelfInstall.Run()) return 0;            // the installed copy takes over

            bool firstCopy;
            using (new Mutex(true, @"Local\" + AppInfo.Id, out firstCopy))
            {
                if (!firstCopy) return 0;           // already running

                try { SetProcessDPIAware(); } catch { }   // sharp tray icon on high-DPI screens
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp(justInstalled));
            }
            return 0;
#endif
        }
    }
}
