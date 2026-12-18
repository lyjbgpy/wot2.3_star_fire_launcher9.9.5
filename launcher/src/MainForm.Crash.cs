// MainForm.Crash.cs - 崩溃记录 / 一键汇报错误
//
// 两件事：
//   1. 自动：启动游戏前记下日志长度和时间；游戏退出后如果日志里多出了
//      Traceback / EXCEPTION，就认为这一局崩过，自动打一个报告包。
//   2. 手动：「一键汇报错误」按钮随时打包当前日志，不管崩没崩。
//
// 报告包是个 zip，放在 exe 旁边的 崩溃报告\ 目录里，里面放：
//     报告.txt          —— 时间、游戏目录、判定原因、启动器版本
//     offhangar2.log    —— OH2 和各个 mod 的日志（崩在哪一行都在这）
//     python.log        —— 客户端 python 报错
//     config.json       —— 当时的配置
//     preferences.xml   —— 游戏画面设置
//     启动器日志.txt      —— 启动器运行日志区的内容
//
// 不联网、不上传，就是个本地压缩包，发给别人排查用。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        Button _btnReport;

        const int LogTailBytes = 512 * 1024;          // 日志只取尾部 512 KB

        // 启动游戏时记下的基线，用来判断这一局有没有崩
        long _logBaseOffset = -1;
        DateTime _logBaseTime = DateTime.MinValue;
        bool _watchingCrash;

        static string ReportsRoot
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "崩溃报告"); }
        }


        string Oh2LogPath
        {
            get
            {
                string root = GameRootOrNull();
                return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "offhangar2.log");
            }
        }

        // ---------------- 启动前打基线 ----------------

        void MarkLogBaseline()
        {
            try
            {
                string log = Oh2LogPath;
                if (!string.IsNullOrEmpty(log) && File.Exists(log))
                {
                    var fi = new FileInfo(log);
                    _logBaseOffset = fi.Length;
                    _logBaseTime = fi.LastWriteTime;
                }
                else
                {
                    _logBaseOffset = 0;
                    _logBaseTime = DateTime.MinValue;
                }
            }
            catch
            {
                _logBaseOffset = -1;
            }
            _watchingCrash = true;
        }

        // ---------------- 游戏退出后的自动判定 ----------------

        /// <summary>游戏退出时调一次：看日志里有没有新冒出来的异常。</summary>
        void CheckCrashAfterExit()
        {
            if (!_watchingCrash) return;
            _watchingCrash = false;

            string log = Oh2LogPath;
            if (string.IsNullOrEmpty(log) || !File.Exists(log)) return;

            string reason = null;
            try
            {
                long size = new FileInfo(log).Length;
                // 日志被轮转/清空过，从 0 读
                if (_logBaseOffset < 0 || size < _logBaseOffset) _logBaseOffset = 0;
                if (size == _logBaseOffset) return;        // 这一局日志没长，正常

                string fresh = ReadTail(log, (int)Math.Min(size - _logBaseOffset, LogTailBytes));

                reason = DetectCrashReason(fresh);
            }
            catch { }

            if (reason == null) return;

            LogLine("! 检测到游戏异常：" + reason);
            string path = MakeReport(reason, true);
            if (path == null) return;

            if (path == null) return;

            LogLine("检测到游戏退出时日志有异常：" + reason);
            LogLine("报告已生成：" + path + "（要查看就点「显示日志」或在文件管理器里打开）");
        }

        // ---------------- 打包 ----------------

        /// <summary>生成一个报告 zip。auto=true 表示崩溃自动触发。</summary>
        string MakeReport(string reason, bool auto)
        {
            string root = GameRootOrNull();
            if (string.IsNullOrEmpty(root))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string dir = Path.Combine(ReportsRoot, stamp);
                Directory.CreateDirectory(dir);
                string zipPath = Path.Combine(dir, "崩溃报告_" + stamp + ".zip");

                var added = new List<string>();

                using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                {
                    AddFileIfExists(zip, Path.Combine(root, "offhangar2.log"), "offhangar2.log", added);
                    AddFileIfExists(zip, Path.Combine(root, "python.log"), "python.log", added);

                    string cfg = Path.Combine(root,
                        @"res_mods\2.3.1.2\scripts\client\gui\mods\offhangar2\config.json");
                    AddFileIfExists(zip, cfg, "config.json", added);

                    string prefs = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        @"Wargaming.net\WorldOfTanks\preferences.xml");
                    AddFileIfExists(zip, prefs, "preferences.xml", added);

                    // 启动器日志区的内容
                    string launcherLog = _logBox == null ? "" : _logBox.Text;
                    var entry = zip.CreateEntry("启动器日志.txt", CompressionLevel.Optimal);
                    using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                        w.Write(launcherLog ?? "");
                    added.Add("启动器日志.txt");

                    // 报告说明
                    var sb = new StringBuilder();
                    sb.AppendLine("2.3 星火启动器 —— 崩溃报告");
                    sb.AppendLine("生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    sb.AppendLine("触发方式：" + (auto ? "自动（游戏退出时检测到异常）" : "手动"));
                    sb.AppendLine("判定原因：" + (reason ?? "手动上报"));
                    sb.AppendLine("启动器版本：" + _lang.T("about.version"));
                    sb.AppendLine("游戏目录：" + root);
                    sb.AppendLine("系统：" + Environment.OSVersion.VersionString
                                  + "　64 位进程：" + Environment.Is64BitProcess);
                    sb.AppendLine("报告内容：" + (added.Count > 0 ? string.Join("、", added.ToArray()) : "无"));
                    sb.AppendLine();
                    sb.AppendLine("排查顺序建议：");
                    sb.AppendLine("1. 先翻 offhangar2.log，搜 Traceback 或 EXCEPTION；");
                    sb.AppendLine("2. 看报错前最后几条 [OH2] 日志，能知道是哪个 mod/hook 出的问题；");
                    sb.AppendLine("3. config.json 用来核对当时的设置。");

                    var reportEntry = zip.CreateEntry("报告.txt", CompressionLevel.Optimal);
                    using (var w = new StreamWriter(reportEntry.Open(), new UTF8Encoding(false)))
                        w.Write(sb.ToString());
                }

                return zipPath;
            }
            catch (Exception ex)
            {
                LogError("生成崩溃报告", ex);
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
        }

        /// <summary>日志只留尾巴，几十 MB 的日志不至于把包撑爆。</summary>
        static void AddFileIfExists(ZipArchive zip, string path, string entryName, List<string> added)
        {
            try
            {
                if (!File.Exists(path)) return;

                var fi = new FileInfo(path);
                if (fi.Length <= LogTailBytes)
                {
                    zip.CreateEntryFromFile(path, entryName, CompressionLevel.Optimal);
                    added.Add(entryName);
                    return;
                }

                string tail = ReadTail(path, LogTailBytes);
                var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                    w.Write(tail);
                added.Add(entryName + "（尾部 " + (LogTailBytes / 1024) + " KB）");
            }
            catch { }
        }

        /// <summary>从文件末尾读最多 maxBytes 字节，按 UTF-8 解。</summary>
        static string ReadTail(string path, int maxBytes)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long length = fs.Length;
                long start = Math.Max(0, length - maxBytes);
                fs.Seek(start, SeekOrigin.Begin);
                var buffer = new byte[length - start];
                int read = fs.Read(buffer, 0, buffer.Length);
                return Encoding.UTF8.GetString(buffer, 0, read);
            }
        }

        // ---------------- 手动按钮 ----------------

        void OnReportError()
        {
            string path = MakeReport(null, false);
            if (path == null) return;

            ShowLog(true);
            LogLine("已生成报告：" + path);

            var result = MessageBox.Show(this,
                _lang.T("crash.manualDone") + "\r\n\r\n" + path,
                _lang.T("crash.title"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);

            if (result == DialogResult.Yes)
            {
                try { Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(path) + "\""); }
                catch { }
            }
            else if (result == DialogResult.No)
            {
                try { Clipboard.SetText(path); } catch { }
            }
        }

        /// <summary>去掉退出阶段的已知噪音行（interpreter shutdown / SocketServer 收尾）。</summary>
        /// <summary>从新日志片段判断是否真崩：正常退出的收尾异常不算。</summary>
        static string DetectCrashReason(string fresh)
        {
            if (string.IsNullOrEmpty(fresh)) return "游戏没有正常退出";

            bool normalExit = fresh.IndexOf("offline shutdown starting", StringComparison.Ordinal) >= 0;

            if (!normalExit)
            {
                // 没走到关闭流程：大概率是真的崩了 / 被强杀
                if (fresh.IndexOf("Traceback (most recent call last)", StringComparison.Ordinal) >= 0)
                    return "游戏异常退出，日志里出现 Python Traceback";
                return "游戏异常退出（没有正常关闭日志）";
            }

            // 正常退出时，OH2 的 hook 异常、onBecomeNonPlayer 的 Traceback
            // 都是无害噪音，只有真正的致命错误才算崩溃。
            string[] fatal =
            {
                "Fatal Error",
                "FATAL ERROR",
                "Unhandled exception",
                "Assertion failed",
                "CRITICAL:",
            };

            foreach (string mark in fatal)
                if (fresh.IndexOf(mark, StringComparison.Ordinal) >= 0)
                    return "日志里出现致命错误：" + mark;

            return null;
        }
        /// <summary>OH2 的 hook 异常（"EXCEPTION in ... hook"）后面会跟一段 Traceback，</summary>
        /// <summary>但那是无害的：每次都打，不能当崩溃。把这类 Traceback 整段丢掉。</summary>
        static string StripBenignHookTracebacks(string text)
        {
            if (string.IsNullOrEmpty(text) ||
                text.IndexOf("Traceback (most recent call last)", StringComparison.Ordinal) < 0)
                return text;

            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            var sb = new StringBuilder(text.Length);
            bool dropping = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];

                // 时间戳开头的行是新的日志条目；正在丢 Traceback 时遇到它就收手
                bool newEntry = line.Length > 19 && line[4] == '-' && line[7] == '-';

                if (dropping)
                {
                    if (newEntry && line.IndexOf("Traceback", StringComparison.Ordinal) < 0 &&
                        line.IndexOf("    ", StringComparison.Ordinal) != 0)
                    {
                        dropping = false;
                    }
                    else
                    {
                        continue;
                    }
                }

                // "EXCEPTION in xxx hook" 之后的 Traceback 一律当噪音
                if (line.IndexOf("EXCEPTION in ", StringComparison.Ordinal) >= 0 &&
                    line.IndexOf("hook", StringComparison.Ordinal) >= 0)
                {
                    sb.AppendLine(line);
                    dropping = true;
                    continue;
                }

                sb.AppendLine(line);
            }
            return sb.ToString();
        }


        static string StripShutdownNoise(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            string[] noise =
            {
                "interpreter shutdown",
                "__bootstrap_inner",
                "SocketServer.py",
                "AttributeError: 'NoneType' object has no attribute 'select'",
                "most likely raised during interpreter shutdown",
                "Exception in thread Thread-",
                "offline space and account references released",
                "offline shutdown done",
            };

            var sb = new StringBuilder(text.Length);
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            foreach (string line in lines)
            {
                bool skip = false;
                foreach (string n in noise)
                    if (line.IndexOf(n, StringComparison.Ordinal) >= 0) { skip = true; break; }
                if (!skip) sb.AppendLine(line);
            }
            return sb.ToString();
        }
    }
}
