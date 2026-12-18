// MainForm.Health.cs - 运行环境自检 + 日志诊断
//
// 把群里最常见的「进不去游戏」原因集中检查：
// 游戏目录、payload、res_mods 完整性、config、data.wgpc、mod 冲突、
// 存档目录、磁盘空间，再扫一遍 python.log 给出中文结论。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ListView _healthList;
        RichTextBox _healthLog;
        Label _healthSummary;
        Button _btnHealthRepair;

        System.Windows.Forms.Timer _healthBlink;
        bool _healthBlinkOn;
        bool _healthHasIssues;

        bool _healthGameOk, _healthResModsOk, _healthConfigOk, _healthWgpcOld, _healthPayloadOk;
        bool _healthWritable;
        int _healthMissing;
        int _healthConflicts;
        int _healthSevereLog;

        Panel BuildHealthPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.health", 0, 0, width, 620);

            _healthSummary = AddRawLabel(card, "", 16, 36, width - 500, Color.FromArgb(60, 64, 70),
                new Font(Font.FontFamily, 10f, FontStyle.Bold));
            _healthSummary.AutoSize = false;
            _healthSummary.Height = 24;
            _healthSummary.AutoEllipsis = true;

            var btnCheck = new Button();
            btnCheck.Location = new Point(width - 456, 34);
            btnCheck.Size = new Size(100, 28);
            btnCheck.Text = _lang.T("health.recheck");
            btnCheck.Click += delegate { RunHealthCheck(); };
            card.Controls.Add(btnCheck);

            _btnHealthRepair = new Button();
            _btnHealthRepair.Location = new Point(width - 348, 34);
            _btnHealthRepair.Size = new Size(100, 28);
            _btnHealthRepair.Text = _lang.T("health.repair");
            _btnHealthRepair.Click += delegate { RepairHealthIssues(); };
            card.Controls.Add(_btnHealthRepair);

            var btnLogFolder = new Button();
            btnLogFolder.Location = new Point(width - 240, 34);
            btnLogFolder.Size = new Size(108, 28);
            btnLogFolder.Text = _lang.T("health.openLog");
            btnLogFolder.Click += delegate { OpenLogFolder(); };
            card.Controls.Add(btnLogFolder);

            var btnExportDiag = new Button();
            btnExportDiag.Location = new Point(width - 124, 34);
            btnExportDiag.Size = new Size(108, 28);
            btnExportDiag.Text = _lang.T("diag.export");
            btnExportDiag.Click += delegate { ExportDiagnostics(); };
            card.Controls.Add(btnExportDiag);

            _healthList = new ListView();
            _healthList.Location = new Point(16, 72);
            _healthList.Size = new Size(width - 32, 300);
            _healthList.View = View.Details;
            _healthList.FullRowSelect = true;
            _healthList.MultiSelect = false;
            _healthList.GridLines = false;
            _healthList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _healthList.Columns.Add(_lang.T("health.colItem"), 190);
            _healthList.Columns.Add(_lang.T("health.colState"), 90);
            _healthList.Columns.Add(_lang.T("health.colNote"), 440);
            card.Controls.Add(_healthList);

            AddRawLabel(card, _lang.T("health.logTitle"), 16, 386, width - 32,
                Color.FromArgb(60, 64, 70), new Font(Font.FontFamily, 9.5f, FontStyle.Bold));

            _healthLog = new RichTextBox();
            _healthLog.Location = new Point(16, 410);
            _healthLog.Size = new Size(width - 32, 160);
            _healthLog.ReadOnly = true;
            _healthLog.BackColor = Color.FromArgb(250, 250, 252);
            _healthLog.BorderStyle = BorderStyle.FixedSingle;
            _healthLog.Font = new Font("微软雅黑", 8.75f, FontStyle.Regular);
            _healthLog.DetectUrls = false;
            card.Controls.Add(_healthLog);

            AddRawLabel(card, _lang.T("health.note"), 16, 580, width - 32, Color.Gray, null);

            RunHealthCheck();
            return page;
        }

        void RunHealthCheck()
        {
            if (_healthList == null) return;
            _healthList.BeginUpdate();
            _healthList.Items.Clear();

            string root = _game == null ? null : _game.Root;
            _healthGameOk = !string.IsNullOrEmpty(root) && Directory.Exists(root) &&
                            File.Exists(Path.Combine(root, "WorldOfTanks.exe"));
            AddHealth("游戏目录 / WorldOfTanks.exe", _healthGameOk,
                _healthGameOk ? (root ?? "") : _lang.T("health.gameMissing"));

            _healthPayloadOk = Deployer.HasPayload && Deployer.CountPayloadFiles() > 0;
            AddHealth("payload", _healthPayloadOk,
                _healthPayloadOk ? (_lang.T("health.payloadOk", Deployer.CountPayloadFiles())) : _lang.T("health.payloadBad"));

            _healthMissing = 0;
            if (_healthGameOk)
            {
                try { _healthMissing = Deployer.CountMissingCritical(root); } catch { _healthMissing = -1; }
            }
            _healthResModsOk = _healthGameOk && _healthMissing == 0;
            AddHealth(_lang.T("health.resMods"), _healthResModsOk,
                !_healthGameOk ? _lang.T("health.noGame") :
                (_healthMissing == 0 ? _lang.T("health.resModsOk") : _lang.T("health.resModsBad", _healthMissing)));

            string cfgPath = null;
            try { cfgPath = _game == null ? null : _game.ConfigJsonPath; } catch { }
            _healthConfigOk = !string.IsNullOrEmpty(cfgPath) && File.Exists(cfgPath);
            if (_healthConfigOk)
            {
                try
                {
                    var cfg = new ConfigFile(cfgPath);
                    _healthConfigOk = cfg.Load();
                }
                catch { _healthConfigOk = false; }
            }
            AddHealth("config.json", _healthConfigOk,
                _healthConfigOk ? cfgPath : _lang.T("health.configBad"));

            _healthWritable = false;
            string writeNote = _lang.T("health.noGame");
            if (_healthConfigOk)
            {
                try
                {
                    string cfgDir = Path.GetDirectoryName(cfgPath);
                    bool readOnly = (File.GetAttributes(cfgPath) & FileAttributes.ReadOnly) != 0;
                    bool dirWritable = CanWriteDir(cfgDir);
                    _healthWritable = !readOnly && dirWritable;
                    writeNote = _healthWritable
                        ? _lang.T("health.writeOk")
                        : _lang.T("health.writeBad", readOnly ? _lang.T("health.readOnly") : _lang.T("health.noPermission"));
                }
                catch (Exception ex)
                {
                    writeNote = ex.Message;
                }
            }
            AddHealth(_lang.T("health.writePerm"), _healthWritable, writeNote);

            _healthWgpcOld = false;
            if (_healthGameOk)
            {
                try
                {
                    _healthWgpcOld = File.Exists(Path.Combine(root, "data.wgpc")) ||
                                     File.Exists(Path.Combine(Path.Combine(root, "res"), "data.wgpc"));
                }
                catch { }
            }
            AddHealth("data.wgpc", !_healthWgpcOld,
                _healthWgpcOld ? _lang.T("health.wgpcOld") : _lang.T("health.wgpcOk"));

            _healthConflicts = 0;
            try { _healthConflicts = ComputeConflicts(WotmodDir).Count; } catch { }
            AddHealth(_lang.T("health.conflicts"), _healthConflicts == 0,
                _healthConflicts == 0 ? _lang.T("health.conflictsOk") : _lang.T("health.conflictsBad", _healthConflicts));

            bool saveOk = false;
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                saveOk = Directory.Exists(Path.Combine(Path.Combine(Path.Combine(Path.Combine(appData,
                    "Wargaming.net"), "WorldOfTanks"), "offhangar2")));
            }
            catch { }
            AddHealth(_lang.T("health.saveDir"), saveOk,
                saveOk ? _lang.T("health.saveOk") : _lang.T("health.saveBad"));

            bool diskOk = false;
            string diskText = _lang.T("health.noGame");
            if (_healthGameOk)
            {
                try
                {
                    var di = new DriveInfo(Path.GetPathRoot(root));
                    long free = di.AvailableFreeSpace;
                    diskOk = free > 1024L * 1024 * 1024;
                    diskText = _lang.T("health.diskFree", (free / (1024.0 * 1024 * 1024)).ToString("0.0"));
                }
                catch { }
            }
            AddHealth(_lang.T("health.disk"), diskOk, diskText);

            string diag;
            _healthSevereLog = AnalyzeLog(out diag);
            AddHealth(_lang.T("health.logCheck"), _healthSevereLog == 0,
                _healthSevereLog == 0 ? _lang.T("health.logOk") : _lang.T("health.logBad", _healthSevereLog));

            _healthList.EndUpdate();

            if (_healthLog != null)
            {
                _healthLog.Clear();
                _healthLog.Text = diag;
            }

            int bad = 0;
            if (!_healthGameOk) bad++;
            if (!_healthPayloadOk) bad++;
            if (!_healthResModsOk) bad++;
            if (!_healthConfigOk) bad++;
            if (!_healthWritable) bad++;
            if (_healthWgpcOld) bad++;
            if (_healthConflicts > 0) bad++;
            if (_healthSevereLog > 0) bad++;

            if (_healthSummary != null)
            {
                _healthSummary.Text = bad == 0
                    ? _lang.T("health.allGood")
                    : _lang.T("health.problems", bad);
                _healthSummary.ForeColor = bad == 0
                    ? Color.FromArgb(20, 130, 50)
                    : Color.FromArgb(190, 70, 30);
            }
            if (_btnHealthRepair != null)
                _btnHealthRepair.Enabled = bad > 0;

            SetHealthBlink(bad > 0);
        }


        void SetHealthBlink(bool issues)
        {
            _healthHasIssues = issues;
            if (_healthBlink == null)
            {
                _healthBlink = new System.Windows.Forms.Timer();
                _healthBlink.Interval = 500;
                _healthBlink.Tick += delegate
                {
                    _healthBlinkOn = !_healthBlinkOn;
                    ApplyHealthBlinkColor();
                };
            }

            if (issues)
            {
                if (!_healthBlink.Enabled)
                {
                    _healthBlinkOn = true;
                    _healthBlink.Start();
                }
            }
            else
            {
                _healthBlink.Stop();
                _healthBlinkOn = false;
            }
            ApplyHealthBlinkColor();
        }

        void ApplyHealthBlinkColor()
        {
            if (_navButtons == null) return;
            Button button;
            if (!_navButtons.TryGetValue("health", out button) || button == null) return;

            Color normal = _currentPage == "health"
                ? Color.FromArgb(20, 90, 180)
                : Color.FromArgb(60, 64, 70);

            if (!_healthHasIssues)
            {
                button.ForeColor = normal;
                return;
            }

            button.ForeColor = _healthBlinkOn
                ? Color.FromArgb(210, 30, 30)
                : normal;
        }

        void AddHealth(string name, bool ok, string note)
        {
            var row = new ListViewItem(name);
            row.SubItems.Add(ok ? _lang.T("health.ok") : _lang.T("health.fail"));
            row.SubItems.Add(note ?? "");
            row.ForeColor = ok ? Color.FromArgb(30, 120, 50) : Color.FromArgb(190, 60, 30);
            _healthList.Items.Add(row);
        }

        void RepairHealthIssues()
        {
            if (!_healthGameOk)
            {
                MessageBox.Show(this, _lang.T("health.gameMissing"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string root = _game.Root;
            var sb = new StringBuilder();

            if (!_healthWritable)
            {
                try
                {
                    string cfgPath = _game.ConfigJsonPath;
                    if (File.Exists(cfgPath))
                    {
                        FileAttributes attrs = File.GetAttributes(cfgPath);
                        if ((attrs & FileAttributes.ReadOnly) != 0)
                            File.SetAttributes(cfgPath, attrs & ~FileAttributes.ReadOnly);
                    }
                    string cfgDir = Path.GetDirectoryName(cfgPath);
                    if (!string.IsNullOrEmpty(cfgDir))
                    {
                        Directory.CreateDirectory(cfgDir);
                        string probe = Path.Combine(cfgDir, ".write_test_" + Guid.NewGuid().ToString("N") + ".tmp");
                        File.WriteAllText(probe, "test", Encoding.UTF8);
                        File.Delete(probe);
                    }
                    sb.AppendLine(_lang.T("health.repWrite"));
                }
                catch (Exception ex) { sb.AppendLine(ex.Message); }
            }

            if (_healthWgpcOld)
            {
                Deployer.ClearWgpc(root);
                sb.AppendLine(_lang.T("health.repWgpc"));
            }

            if (_healthMissing > 0 || !_healthPayloadOk)
            {
                try
                {
                    Cursor = Cursors.WaitCursor;
                    var r = Deployer.Deploy(root, null);
                    try { SyncChatLinesToGame(); } catch { }
                    Cursor = Cursors.Default;
                    sb.AppendLine(_lang.T("health.repDeploy", r.Copied, r.Errors.Count));
                    LogLine("自检修复：重新部署，复制 " + r.Copied + " 个文件");
                }
                catch (Exception ex)
                {
                    Cursor = Cursors.Default;
                    sb.AppendLine(ex.Message);
                }
            }

            if (_healthConflicts > 0)
                sb.AppendLine(_lang.T("health.repConflicts"));

            if (sb.Length == 0)
                sb.AppendLine(_lang.T("health.repNothing"));

            MessageBox.Show(this, sb.ToString(), _lang.T("health.repair"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);

            RunHealthCheck();
        }


        static bool CanWriteDir(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return false;
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".write_test_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "test", Encoding.UTF8);
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        void OpenLogFolder()
        {
            try
            {
                string root = _game == null ? null : _game.Root;
                string dir = (!string.IsNullOrEmpty(root) && File.Exists(Path.Combine(root, "python.log")))
                    ? root
                    : AppDomain.CurrentDomain.BaseDirectory;
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch { }
        }

        /// <summary>扫 python.log 尾部，返回严重问题数量，diagnosis 是中文诊断文本。</summary>
        int AnalyzeLog(out string diagnosis)
        {
            diagnosis = "";
            string path = null;
            try
            {
                string root = _game == null ? null : _game.Root;
                if (!string.IsNullOrEmpty(root)) path = Path.Combine(root, "python.log");
            }
            catch { }

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                diagnosis = _lang.T("health.logMissing");
                return 0;
            }

            string[] lines;
            try
            {
                var all = File.ReadAllLines(path, Encoding.UTF8);
                int start = Math.Max(0, all.Length - 800);
                lines = new string[all.Length - start];
                Array.Copy(all, start, lines, 0, lines.Length);
            }
            catch (Exception ex)
            {
                diagnosis = ex.Message;
                return 0;
            }

            int modules = 0, connection = 0, vehicleXml = 0, importErr = 0, attrErr = 0, traceback = 0;
            foreach (string line in lines)
            {
                if (line.IndexOf("No module named", StringComparison.OrdinalIgnoreCase) >= 0) modules++;
                if (line.IndexOf("_ConnectionManager", StringComparison.OrdinalIgnoreCase) >= 0) connection++;
                if (line.IndexOf("vehicles.py", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    line.IndexOf("KeyError", StringComparison.OrdinalIgnoreCase) >= 0) vehicleXml++;
                if (line.IndexOf("ImportError", StringComparison.OrdinalIgnoreCase) >= 0) importErr++;
                if (line.IndexOf("AttributeError", StringComparison.OrdinalIgnoreCase) >= 0) attrErr++;
                if (line.IndexOf("Traceback (most recent call last)", StringComparison.OrdinalIgnoreCase) >= 0) traceback++;
            }

            var sb = new StringBuilder();
            int severe = 0;

            if (modules > 0 || importErr > 0)
            {
                severe++;
                sb.AppendLine(_lang.T("health.diagModules", modules + importErr));
            }
            if (vehicleXml > 0)
            {
                sb.AppendLine(_lang.T("health.diagVehicle", vehicleXml));
            }
            if (connection > 0)
            {
                sb.AppendLine(_lang.T("health.diagConnection", connection));
            }
            if (attrErr > 0)
            {
                sb.AppendLine(_lang.T("health.diagAttr", attrErr));
            }
            if (traceback > 0)
            {
                sb.AppendLine(_lang.T("health.diagTraceback", traceback));
            }
            if (sb.Length == 0)
            {
                sb.AppendLine(_lang.T("health.logClean"));
            }

            diagnosis = sb.ToString();
            return severe;
        }
    }
}
