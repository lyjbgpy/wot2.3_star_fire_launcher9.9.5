// MainForm.Diagnostics.cs - 诊断包导出
//
// 把排查「进不去游戏」需要的东西打成一个 zip：
// 系统信息、运行环境自检结果、config.json、python.log 尾部、mod 清单、启动器设置。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        void ExportDiagnostics()
        {
            string root = _game == null ? null : _game.Root;
            if (string.IsNullOrEmpty(root))
            {
                MessageBox.Show(this, _lang.T("health.gameMissing"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmm");
            var dlg = new SaveFileDialog();
            dlg.Title = _lang.T("diag.export");
            dlg.Filter = "ZIP|*.zip";
            dlg.FileName = "星火诊断包_" + stamp + ".zip";
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (Directory.Exists(desktop)) dlg.InitialDirectory = desktop;
            }
            catch { }
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                using (var zip = ZipFile.Open(dlg.FileName, ZipArchiveMode.Create))
                {
                    AddText(zip, "系统信息.txt", BuildSystemInfo(root));
                    AddText(zip, "运行环境自检.txt", BuildHealthReport());
                    AddText(zip, "启动器设置.ini", ReadTextSafe(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launcher.ini")));
                    AddText(zip, "mods清单.txt", BuildModsReport(root));

                    string cfg = null;
                    try { cfg = _game.ConfigJsonPath; } catch { }
                    if (!string.IsNullOrEmpty(cfg) && File.Exists(cfg))
                        AddFile(zip, "config.json", cfg);

                    string log = Path.Combine(root, "python.log");
                    if (File.Exists(log))
                    {
                        string[] lines = File.ReadAllLines(log, Encoding.UTF8);
                        int start = Math.Max(0, lines.Length - 500);
                        AddText(zip, "python.log(最后500行).txt",
                            string.Join("\r\n", lines, start, lines.Length - start));
                    }

                    AddText(zip, "说明.txt",
                        "星火启动器诊断包\r\n" +
                        "生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n\r\n" +
                        "包含：系统信息、运行环境自检结果、config.json、python.log 最后 500 行、mod 清单、启动器设置。\r\n" +
                        "没有包含存档内容和账号文件。\r\n");
                }

                MessageBox.Show(this, _lang.T("diag.done", dlg.FileName),
                    _lang.T("diag.export"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                LogLine("诊断包：" + dlg.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        string BuildSystemInfo(string root)
        {
            var sb = new StringBuilder();
            sb.AppendLine("星火启动器诊断包");
            sb.AppendLine("时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("系统：" + Environment.OSVersion);
            sb.AppendLine("64 位系统：" + Environment.Is64BitOperatingSystem);
            sb.AppendLine(".NET：" + Environment.Version);
            sb.AppendLine("启动器目录：" + AppDomain.CurrentDomain.BaseDirectory);
            sb.AppendLine("游戏目录：" + root);
            try
            {
                var di = new DriveInfo(Path.GetPathRoot(root));
                sb.AppendLine("磁盘剩余：" + (di.AvailableFreeSpace / (1024.0 * 1024 * 1024)).ToString("0.0") + " GB");
            }
            catch { }
            sb.AppendLine("屏幕：" + Screen.PrimaryScreen.Bounds.Width + "x" + Screen.PrimaryScreen.Bounds.Height);
            sb.AppendLine("DPI 缩放：" + (CreateGraphics().DpiX / 96.0).ToString("0.00"));
            return sb.ToString();
        }

        string BuildHealthReport()
        {
            var sb = new StringBuilder();
            if (_healthList != null)
            {
                foreach (ListViewItem row in _healthList.Items)
                {
                    string state = row.SubItems.Count > 1 ? row.SubItems[1].Text : "";
                    string note = row.SubItems.Count > 2 ? row.SubItems[2].Text : "";
                    sb.AppendLine("[" + state + "] " + row.Text + " — " + note);
                }
            }
            if (_healthLog != null && _healthLog.TextLength > 0)
            {
                sb.AppendLine();
                sb.AppendLine("=== 日志诊断 ===");
                sb.AppendLine(_healthLog.Text);
            }
            return sb.ToString();
        }

        string BuildModsReport(string root)
        {
            var sb = new StringBuilder();
            string dir = Path.Combine(Path.Combine(root, "mods"), "2.3.1.2");
            sb.AppendLine("目录：" + dir);
            try
            {
                if (!Directory.Exists(dir)) { sb.AppendLine("（不存在）"); return sb.ToString(); }
                foreach (string f in Directory.GetFiles(dir, "*.wotmod"))
                {
                    var fi = new FileInfo(f);
                    sb.AppendLine(string.Format("{0}\t{1} KB\t{2}",
                        fi.Name, (fi.Length / 1024), fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm")));
                }
            }
            catch (Exception ex) { sb.AppendLine(ex.Message); }
            return sb.ToString();
        }

        static string ReadTextSafe(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : ""; }
            catch { return ""; }
        }

        static void AddText(ZipArchive zip, string name, string text)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var s = e.Open())
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(text ?? "");
                s.Write(bytes, 0, bytes.Length);
            }
        }

        static void AddFile(ZipArchive zip, string name, string path)
        {
            try
            {
                var e = zip.CreateEntry(name, CompressionLevel.Optimal);
                using (var s = e.Open())
                using (var fs = File.OpenRead(path))
                    fs.CopyTo(s);
            }
            catch { }
        }
    }
}
