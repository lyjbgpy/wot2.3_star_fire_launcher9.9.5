// MainForm.Stability.cs - 进程与写盘稳定性
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        static List<Process> GameProcesses()
        {
            var list = new List<Process>();
            try
            {
                foreach (Process p in Process.GetProcessesByName("WorldOfTanks"))
                {
                    try
                    {
                        if (!p.HasExited) list.Add(p);
                    }
                    catch { }
                }
            }
            catch { }
            return list;
        }

        bool EnsureGameClosed(string action)
        {
            List<Process> list = GameProcesses();
            if (list.Count == 0) return true;

            string msg = "检测到 WorldOfTanks.exe 仍在运行。\r\n\r\n"
                + "现在要" + action + "，如果进程没有完全退出，config.json 或存档可能写入失败。\r\n\r\n"
                + "是否强制结束残留的游戏进程？";
            if (MessageBox.Show(this, msg, _lang.T("dialog.warn"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;

            foreach (Process p in list)
            {
                try
                {
                    if (!p.HasExited) p.CloseMainWindow();
                }
                catch { }
            }
            System.Threading.Thread.Sleep(1200);
            foreach (Process p in list)
            {
                try
                {
                    if (!p.HasExited) p.Kill();
                    p.WaitForExit(3000);
                }
                catch { }
            }
            System.Threading.Thread.Sleep(300);
            return GameProcesses().Count == 0;
        }

        bool FocusRunningGame()
        {
            List<Process> list = GameProcesses();
            if (list.Count == 0) return false;
            try
            {
                IntPtr h = list[0].MainWindowHandle;
                if (h != IntPtr.Zero) SetForegroundWindow(h);
            }
            catch { }
            MessageBox.Show(this, "游戏已经在运行，已尝试切回游戏窗口。", "Wot 2.3 星火启动器",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);
    }
}
