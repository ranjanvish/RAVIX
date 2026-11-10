// Windows integration and separate daemon/UI activation for RAVIX.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RAVIX
{
    public static class WindowsAppIntegrator
    {
        public const string AppName = "RAVIX";
        public const string AppVersion = "5.0.0";
        public const string AppPublisher = "RAVIX";
        public const string UninstallRegKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\RAVIX";
        public const string ShowUiEventName = @"Local\RAVIX_ShowUI_Event";
        public const string SingleGuiMutexName = @"Local\RAVIX_SingleGUI_Mutex";
        public const string DaemonMutexName = @"Local\RAVIX_Daemon_Mutex";
        private const string FocusUiEventName = @"Local\RAVIX_FocusUI_Event";

        private static Mutex _daemonMutex;
        private static Mutex _guiMutex;
        private static EventWaitHandle _showUiEvent;
        private static EventWaitHandle _focusUiEvent;
        private static Form _mainForm;

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr handle, int command);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        public static void TuneZeroLatencySockets()
        {
            ServicePointManager.Expect100Continue = false;
            ServicePointManager.UseNagleAlgorithm = false;
            ServicePointManager.DefaultConnectionLimit = 256;
        }

        public static bool IsLaunchedByAiAgentStdio(string[] args)
        {
            string name = Path.GetFileName(Application.ExecutablePath) ?? "";
            if (HasArg(args, "--mcp-host", "--host", "--mcp", "--stdio", "--headless")) return true;
            // A WinForms executable has no console input handle on normal Start Menu launches.
            // Only the Host alias or explicit MCP flags select the stdio path.
            return false;
        }

        public static bool IsBackgroundDaemonFlag(string[] args)
        {
            return HasArg(args, "--daemon", "--background", "--tray");
        }

        public static bool HasArg(string[] args, params string[] options)
        {
            if (args == null) return false;
            foreach (string arg in args)
                foreach (string option in options)
                    if (string.Equals(arg, option, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string MainExePath()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RAVIX.exe");
            return File.Exists(path) ? path : Application.ExecutablePath;
        }

        public static bool EnsurePersistentBackgroundDaemonRunning()
        {
            if (HubServer.IsBridgeOnline()) return true;
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(MainExePath(), "--daemon");
                info.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                Process.Start(info);
                for (int i = 0; i < 200; i++)
                {
                    if (HubServer.IsBridgeOnline()) return true;
                    Thread.Sleep(50);
                }
            }
            catch { }
            return HubServer.IsBridgeOnline();
        }

        public static bool TryAcquireDaemonLock()
        {
            bool created;
            _daemonMutex = new Mutex(true, DaemonMutexName, out created);
            if (created) return true;
            _daemonMutex.Dispose();
            _daemonMutex = null;
            return false;
        }

        public static bool SignalExistingInstanceToOpenUI()
        {
            try
            {
                using (EventWaitHandle signal = EventWaitHandle.OpenExisting(ShowUiEventName))
                    return signal.Set();
            }
            catch { return false; }
        }

        public static void StartDaemonWakeListener()
        {
            _showUiEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowUiEventName);
            Thread thread = new Thread(delegate()
            {
                while (true)
                {
                    try
                    {
                        _showUiEvent.WaitOne();
                        if (!SignalExistingUiToFocus())
                        {
                            ProcessStartInfo info = new ProcessStartInfo(MainExePath(), "--ui");
                            info.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                            info.UseShellExecute = true;
                            Process.Start(info);
                        }
                    }
                    catch { Thread.Sleep(200); }
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private static bool SignalExistingUiToFocus()
        {
            try
            {
                using (EventWaitHandle signal = EventWaitHandle.OpenExisting(FocusUiEventName))
                    return signal.Set();
            }
            catch { return false; }
        }

        public static bool TryAcquireSingleGuiLockAndStartWakeListener()
        {
            bool created;
            _guiMutex = new Mutex(true, SingleGuiMutexName, out created);
            if (!created)
            {
                _guiMutex.Dispose();
                _guiMutex = null;
                if (!SignalExistingUiToFocus()) SignalExistingInstanceToOpenUI();
                return false;
            }
            _focusUiEvent = new EventWaitHandle(false, EventResetMode.AutoReset, FocusUiEventName);
            Thread thread = new Thread(delegate()
            {
                while (true)
                {
                    try { _focusUiEvent.WaitOne(); ShowMainWindowInstant0ms(); }
                    catch { Thread.Sleep(200); }
                }
            });
            thread.IsBackground = true;
            thread.Start();
            return true;
        }

        public static void AttachEnterpriseWindowBehavior(Form form)
        {
            _mainForm = form;
            // Create the HWND on the UI thread before any wake event can arrive.
            IntPtr handle = form.Handle;
            try { SetCurrentProcessExplicitAppUserModelID("RAVIX.Suite"); } catch { }
            string icon = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ravix.ico");
            if (File.Exists(icon)) try { form.Icon = new Icon(icon); } catch { }
            try
            {
                typeof(Control).InvokeMember("DoubleBuffered", BindingFlags.SetProperty | BindingFlags.Instance | BindingFlags.NonPublic,
                    null, form, new object[] { true });
            }
            catch { }
            form.FormClosing += delegate(object sender, FormClosingEventArgs eventArgs)
            {
                // Hide before WebView2 tears down, then let Application.Run exit.
                // The HTTP daemon is a separate process and remains available.
                form.ShowInTaskbar = false;
                form.Hide();
            };
        }

        public static void ShowMainWindowInstant0ms()
        {
            Form form = _mainForm;
            if (form == null || form.IsDisposed || !form.IsHandleCreated) return;
            try
            {
                form.BeginInvoke((MethodInvoker)delegate
                {
                    MainForm dashboard = form as MainForm;
                    if (dashboard != null) dashboard.RestoreDashboard();
                    form.ShowInTaskbar = true;
                    if (!form.Visible) form.Show();
                    if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                    ShowWindow(form.Handle, 5);
                    SetForegroundWindow(form.Handle);
                    form.Activate();
                    form.BringToFront();
                });
            }
            catch { }
        }

        public static void RegisterAsOfficialWindowsApp()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string exe = MainExePath();
            string icon = Path.Combine(root, "ravix.ico");
            if (!File.Exists(icon)) icon = exe;
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegKeyPath))
            {
                key.SetValue("DisplayName", AppName);
                key.SetValue("DisplayVersion", VersionManager.CurrentVersion);
                key.SetValue("Publisher", AppPublisher);
                key.SetValue("DisplayIcon", icon);
                key.SetValue("InstallLocation", root);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                key.SetValue("UninstallString", "powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(root, "Uninstall-RAVIX.ps1") + "\"");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024), RegistryValueKind.DWord);
            }
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\RAVIX.exe"))
            {
                key.SetValue("", exe);
                key.SetValue("Path", root);
            }
            string start = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "RAVIX.lnk");
            string desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "RAVIX.lnk");
            CreateWindowsShortcut(start, exe, root, icon);
            CreateWindowsShortcut(desktop, exe, root, icon);
        }

        private static void CreateWindowsShortcut(string link, string exe, string root, string icon)
        {
            Type type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) throw new InvalidOperationException("Windows shortcut service unavailable");
            object shell = Activator.CreateInstance(type);
            object shortcut = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exe });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { root });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { icon + ",0" });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { AppName });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }

        public static void UnregisterWindowsApp()
        {
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKeyPath, false);
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\App Paths\RAVIX.exe", false);
            foreach (string link in new string[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "RAVIX.lnk"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "RAVIX.lnk") })
                if (File.Exists(link)) File.Delete(link);
        }
    }
}
