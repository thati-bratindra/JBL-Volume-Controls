using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JblVolumeControls
{
    /// <summary>
    /// "Start with Windows", using a Task Scheduler task that runs when the current user signs in
    /// (no admin rights needed). Windows starts such tasks right away, while apps in the Run key
    /// wait in line behind every other startup app, often for minutes.
    /// </summary>
    static class Autostart
    {
        const string TaskName = AppInfo.Id;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";   // used by 1.1.0 and earlier

        const int TaskCreateOrUpdate = 6;
        const int TaskLogonInteractiveToken = 3;
        const int FileNotFound = unchecked((int)0x80070002);

        public static bool IsOn()
        {
            return TaskIsOn() || RunKeyIsOn();
        }

        public static void Set(bool on)
        {
            if (on) CreateTask();
            else DeleteTask();
            RemoveRunKey();
        }

        /// <summary>
        /// Moves a Run key entry left by an older version over to the faster task. With
        /// <paramref name="takeOverOtherCopies"/> (the installed copy), a task or Run key entry that starts
        /// a copy somewhere else, such as the download it was installed from, now starts this copy.
        /// </summary>
        public static void UpgradeOldEntry(bool takeOverOtherCopies)
        {
            string taskExe = TaskExe();
            bool taskIsMine = taskExe != null && SamePath(taskExe, Application.ExecutablePath);
            bool runKeyIsMine = RunKeyIsOn();

            bool wanted = takeOverOtherCopies ? taskExe != null || RunKeyCommand() != null : runKeyIsMine;
            if (!wanted || (taskIsMine && RunKeyCommand() == null)) return;
            CreateTask();
            RemoveRunKey();
        }

        static bool TaskIsOn()
        {
            string exe = TaskExe();
            return exe != null && SamePath(exe, Application.ExecutablePath);
        }

        /// <summary>The program the task starts, or null if there's no task or it's turned off.</summary>
        static string TaskExe()
        {
            try
            {
                dynamic task = TaskFolder().GetTask(TaskName);
                if (!task.Enabled) return null;
                foreach (dynamic action in task.Definition.Actions)
                {
                    string path = action.Path as string;
                    if (!string.IsNullOrEmpty(path)) return path;
                }
                return null;
            }
            catch (Exception ex)
            {
                if (IsNotFound(ex)) return null;
                throw;
            }
        }

        static void CreateTask()
        {
            TaskFolder().RegisterTask(TaskName, TaskXml(), TaskCreateOrUpdate,
                                      null, null, TaskLogonInteractiveToken, null);
        }

        static void DeleteTask()
        {
            try { TaskFolder().DeleteTask(TaskName, 0); }
            catch (Exception ex) { if (!IsNotFound(ex)) throw; }
        }

        /// <summary>No such task. Through "dynamic" this comes as FileNotFoundException, not COMException.</summary>
        static bool IsNotFound(Exception ex)
        {
            return ex is FileNotFoundException ||
                   (ex is COMException && ((COMException)ex).ErrorCode == FileNotFound);
        }

        static dynamic TaskFolder()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            return service.GetFolder(@"\");
        }

        /// <summary>
        /// Runs at sign-in for this user only, at normal priority (tasks default to below normal),
        /// on battery too, with no time limit (tasks default to being stopped after 3 days).
        /// </summary>
        static string TaskXml()
        {
            string user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
            string exe = SecurityElement.Escape(Application.ExecutablePath);
            return
@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Description>Starts " + AppInfo.Name + @" when you sign in. Turn it off from the app's tray menu.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>" + user + @"</UserId>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>" + user + @"</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>4</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>""" + exe + @"""</Command>
    </Exec>
  </Actions>
</Task>";
        }

        static bool RunKeyIsOn()
        {
            string command = RunKeyCommand();
            return command != null &&
                   command.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string RunKeyCommand()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                return key == null ? null : key.GetValue(AppInfo.Id) as string;
            }
        }

        static void RemoveRunKey()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key != null) key.DeleteValue(AppInfo.Id, false);
            }
        }

        static bool SamePath(string command, string exe)
        {
            return string.Equals(command.Trim().Trim('"'), exe, StringComparison.OrdinalIgnoreCase);
        }
    }
}
