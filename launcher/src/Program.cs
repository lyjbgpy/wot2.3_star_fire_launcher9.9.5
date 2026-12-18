// Program.cs - 入口
//
// 单实例：第二次启动时不再开新窗口，而是把已经在运行的那个叫到前面。

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Oh2Launcher
{
    static class Program
    {
        const string MutexName = "Oh2Launcher_SingleInstance_7";

        static Mutex _mutex;

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        const int SW_RESTORE = 9;

        [STAThread]
        static void Main()
        {
            bool created;
            _mutex = new Mutex(true, MutexName, out created);
            if (!created)
            {
                ActivateExisting();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "启动器发生错误：\r\n" + ex.Message + "\r\n\r\n" + ex.StackTrace,
                    "OH2 Launcher",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                try { _mutex.ReleaseMutex(); } catch { }
                GC.KeepAlive(_mutex);
            }
        }

        /// <summary>已经有一个在跑：把它叫到前面，然后退出。</summary>
        static void ActivateExisting()
        {
            bool activated = false;
            try
            {
                string me = Process.GetCurrentProcess().ProcessName;
                foreach (var p in Process.GetProcessesByName(me))
                {
                    if (p.Id == Process.GetCurrentProcess().Id) continue;
                    if (p.MainWindowHandle == IntPtr.Zero) continue;
                    ShowWindow(p.MainWindowHandle, SW_RESTORE);
                    SetForegroundWindow(p.MainWindowHandle);
                    activated = true;
                    break;
                }
            }
            catch { }

            // 找到旧窗口就直接退出，不弹框；找不到才提示一句
            if (!activated)
                MessageBox.Show("启动器已经在运行了（但没找到它的窗口）。\r\n\r\n去任务管理器结束旧的再试。",
                    "OH2 Launcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
