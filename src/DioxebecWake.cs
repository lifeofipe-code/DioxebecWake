using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Dioxebec Wake")]
[assembly: AssemblyProduct("Dioxebec Wake")]
[assembly: AssemblyCompany("dioXebec")]
[assembly: AssemblyCopyright("dioXebec")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace Dioxebec.Wake
{
    static class Program
    {
        public const string ShowEventName = "Local\\DioxebecWake.Show";

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length > 0 && string.Equals(args[0], "/uninstall", StringComparison.OrdinalIgnoreCase))
            {
                bool quiet = false;
                foreach (string a in args)
                {
                    string x = a.TrimStart('/', '-').ToLowerInvariant();
                    if (x == "s" || x == "q" || x == "quiet" || x == "silent") quiet = true;
                }
                Uninstaller.Run(quiet);
                return;
            }

            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\DioxebecWake.Instance", out created))
            {
                if (!created)
                {
                    // Already running: ask that instance to show its widget.
                    try { using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName)) ev.Set(); }
                    catch { }
                    return;
                }
                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    WidgetForm form = new WidgetForm();
                    ThreadPool.RegisterWaitForSingleObject(showEvent, delegate
                    {
                        try { form.BeginInvoke(new MethodInvoker(form.ShowWidget)); } catch { }
                    }, null, -1, false);
                    Application.Run(form);
                }
            }
        }
    }

    static class Native
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetCurrentPackageFullName(ref int length, System.Text.StringBuilder name);

        // True when running as the Microsoft Store (MSIX) version.
        public static bool IsPackaged
        {
            get
            {
                try
                {
                    int len = 0;
                    return GetCurrentPackageFullName(ref len, null) != 15700; // APPMODEL_ERROR_NO_PACKAGE
                }
                catch { return false; } // API missing on very old Windows
            }
        }

        [DllImport("kernel32.dll")]
        public static extern uint SetThreadExecutionState(uint flags);
        public const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10;

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);
    }

    // Built-in (laptop) screen brightness via WMI. Black screen turns it to the minimum so the
    // backlight doesn't glow through the black, and restores it on wake. The level before
    // dimming is saved in settings so a crash or forced exit still gets it restored next start.
    // External monitors don't support this and are simply left alone.
    static class Brightness
    {
        static readonly object sync = new object();
        static volatile bool wantDim;
        static int saved = -1;

        public static void Dim() { wantDim = true; ThreadPool.QueueUserWorkItem(delegate { Apply(); }); }
        public static void Restore() { wantDim = false; ThreadPool.QueueUserWorkItem(delegate { Apply(); }); }
        public static void RestoreNow() { wantDim = false; Apply(); }

        // Reads the latest wanted state under the lock, so quick on/off clicks end up correct.
        static void Apply()
        {
            lock (sync)
            {
                if (wantDim)
                {
                    if (saved >= 0) return;
                    int cur = Get();
                    if (cur <= 0) return;
                    saved = cur;
                    Settings.SetInt("DimmedFrom", cur);
                    Set(0);
                }
                else
                {
                    int v = saved >= 0 ? saved : Settings.GetInt("DimmedFrom", -1);
                    if (v < 0) return;
                    Set(v);
                    saved = -1;
                    Settings.SetInt("DimmedFrom", -1);
                }
            }
        }

        static int Get()
        {
            try
            {
                using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"root\WMI",
                           "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
                using (ManagementObjectCollection items = q.Get())
                    foreach (ManagementObject o in items)
                        using (o) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }

        static void Set(int level)
        {
            try
            {
                using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"root\WMI",
                           "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
                using (ManagementObjectCollection items = q.Get())
                    foreach (ManagementObject o in items)
                        using (o) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)level });
            }
            catch { }
        }
    }

    static class Settings
    {
        const string KeyPath = @"Software\Dioxebec\Wake";
        const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RunName = "Dioxebec Wake";

        public static int GetInt(string name, int def)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    if (k == null) return def;
                    object v = k.GetValue(name);
                    return v is int ? (int)v : def;
                }
            }
            catch { return def; }
        }

        public static void SetInt(string name, int value)
        {
            try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath)) k.SetValue(name, value, RegistryValueKind.DWord); }
            catch { }
        }

        public static bool StartWithWindows
        {
            get
            {
                try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunPath)) return k != null && k.GetValue(RunName) != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunPath))
                    {
                        if (value) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                        else k.DeleteValue(RunName, false);
                    }
                }
                catch { }
            }
        }

        public static void DeleteAll()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(KeyPath, false);
                bool empty;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Dioxebec"))
                    empty = k != null && k.SubKeyCount == 0 && k.ValueCount == 0;
                if (empty) Registry.CurrentUser.DeleteSubKey(@"Software\Dioxebec", false);
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ uninstall

    static class Uninstaller
    {
        const string AppName = "Dioxebec Wake";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DioxebecWake";

        // quiet = no prompts (DioxebecWake.exe /uninstall /S)
        public static void Run(bool quiet)
        {
            if (!quiet && MessageBox.Show("Remove Dioxebec Wake from this PC?", AppName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("DioxebecWake"))
            {
                try { if (p.Id != me) { p.Kill(); p.WaitForExit(5000); } }
                catch { }
                finally { p.Dispose(); }
            }

            Settings.StartWithWindows = false;
            Settings.DeleteAll();
            try { File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk")); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }

            if (!quiet) MessageBox.Show("Dioxebec Wake was removed.", AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);

            // Delete the install folder once this process has exited — but only if we
            // are running from the folder the installer created.
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
            if (string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), Path.GetFullPath(expected).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + dir + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                try { Process.Start(psi); } catch { }
            }
        }
    }
}
