// MainForm.History.cs - 战斗记录页
//
// 数据由游戏侧的 mod 写到 <游戏目录>\oh2_battle_log.json，
// 每局一条，最多 100 条（新的在前）。启动器只负责读和显示。

using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ListView _lstBattles;
        Timer _battleTimer;
        DateTime _battleLogStamp;
        DateTime _mapsStamp;
        Label _lblBattleSummary, _lblSumWins, _lblSumLosses, _lblSumDraws, _lblSumRate;
        Panel _historyCard;
        TabControl _historyTabs;
        Button _btnHistoryRefresh;
        Label _lblHistoryNote;

        /// <summary>战斗记录文件的位置。</summary>
        string BattleLogPath
        {
            get
            {
                string root = null;
                if (_game != null && _game.IsUsable) root = _game.Root;
                if (string.IsNullOrEmpty(root) && !string.IsNullOrEmpty(_settings.GamePath))
                    root = _settings.GamePath;
                if (string.IsNullOrEmpty(root)) return null;
                return Path.Combine(root, "oh2_battle_log.json");
            }
        }

        static string Str(IDictionary<string, object> dict, string key)
        {
            if (dict == null) return null;
            object value;
            if (!dict.TryGetValue(key, out value) || value == null) return null;
            // JsonNumber 是值类型，直接 ToString 会得到类型名
            if (value is JsonNumber) return ((JsonNumber)value).Value.ToString("0.####");
            if (value is bool) return ((bool)value) ? "true" : "false";
            return Convert.ToString(value);
        }

        /// <summary>把结束原因代码翻成界面文字。</summary>
        string reasonTextFor(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            switch (code)
            {
                case "destroy_win": return _lang.T("history.destroyWin");
                case "capture_win": return _lang.T("history.captureWin");
                case "timeout_win": return _lang.T("history.timeoutWin");
                case "destroy_loss": return _lang.T("history.destroyLoss");
                case "capture_loss": return _lang.T("history.captureLoss");
                case "timeout_loss": return _lang.T("history.timeoutLoss");
                case "timeout_draw": return _lang.T("history.timeoutDraw");
                default: return null;
            }
        }
        /// <summary>每 3 秒看一眼记录文件有没有变，变了就刷新。</summary>
        void StartBattleLogWatch()
        {
            if (_battleTimer != null) return;
            _battleTimer = new Timer();
            _battleTimer.Interval = 3000;
            _battleTimer.Tick += delegate
            {
                if (_currentPage != "history") return;
                try
                {
                    // 窗口正在关闭或者控件已释放就别碰了
                    if (IsDisposed || Disposing || !IsHandleCreated) return;

                    string path = BattleLogPath;
                    if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                    DateTime stamp = File.GetLastWriteTime(path);
                    if (stamp != _battleLogStamp)
                    {
                        _battleLogStamp = stamp;
                        RefreshBattleLog();
                    }

                    // 地图列表也是游戏生成的，出现或更新就重读
                    string maps = MapsFilePath;
                    if (!string.IsNullOrEmpty(maps) && File.Exists(maps))
                    {
                        DateTime ms = File.GetLastWriteTime(maps);
                        if (ms != _mapsStamp)
                        {
                            _mapsStamp = ms;
                            // 用户正拉开下拉框时重建列表会出问题，跳过这次
                            if (_cmbMap != null && !_cmbMap.DroppedDown) RefreshMapList();
                        }
                    }
                }
                catch { }
            };
            LoadJokes();
            _battleTimer.Start();
        }

        /// <summary>刷新战斗记录列表。</summary>
        void RefreshBattleLog()
        {
            if (_lstBattles == null) return;

            _lstBattles.Items.Clear();
            string path = BattleLogPath;

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                if (_lblBattleSummary != null)
                    _lblBattleSummary.Text = _lang.T("history.noData");
                return;
            }

            string text;
            try { text = File.ReadAllText(path); }
            catch
            {
                if (_lblBattleSummary != null)
                    _lblBattleSummary.Text = _lang.T("history.noData");
                return;
            }

            var entries = new List<IDictionary<string, object>>();
            try
            {
                var parsed = Json.Parse(text) as IEnumerable;
                if (parsed != null)
                {
                    foreach (var row in parsed)
                    {
                        var dict = row as IDictionary<string, object>;
                        if (dict != null) entries.Add(dict);
                    }
                }
            }
            catch { }

            if (entries.Count == 0)
            {
                if (_lblBattleSummary != null)
                    _lblBattleSummary.Text = _lang.T("history.noData");
                return;
            }

            int wins = 0, losses = 0, draws = 0;
            int rowIndex = 0;
            var seenKeys = new System.Collections.Generic.HashSet<string>();
            _battleEntries = new List<IDictionary<string, object>>();
            foreach (var dict in entries)
            {
                string when = Str(dict, "time");
                string vehicle = Str(dict, "vehicle");
                string damage = Str(dict, "damage");
                string destroyed = Str(dict, "destroyed");
                string result = Str(dict, "result");
                if (string.IsNullOrEmpty(when)) when = "-";

                string resultText;
                if (result == "win") resultText = _lang.T("history.win");
                else if (result == "loss") resultText = _lang.T("history.loss");
                else resultText = _lang.T("history.draw");

                // 有 reason 就用更具体的原因，没有就退回胜/负/平
                string reason = Str(dict, "reason");
                string reasonText = reasonTextFor(reason);
                if (!string.IsNullOrEmpty(reasonText)) resultText = reasonText;

                string kills = Str(dict, "kills");
                string blocked = Str(dict, "blocked");
                string assisted = Str(dict, "assisted");

                bool isDestroyed = destroyed == "true" || destroyed == "True";
                // 同一条战报被 mod 重复写入时只显示一次
                string dedupKey = when + "|" + vehicle + "|" + damage + "|" + result;
                if (!seenKeys.Add(dedupKey))
                    continue;
                if (result == "win") wins++;
                else if (result == "loss") losses++;
                else draws++;
                rowIndex++;
                var item = new ListViewItem("");
                item.SubItems.Add(when);
                item.SubItems.Add(string.IsNullOrEmpty(vehicle) ? "-" : vehicle);
                item.SubItems.Add(string.IsNullOrEmpty(kills) ? "0" : kills);
                item.SubItems.Add(string.IsNullOrEmpty(damage) ? "0" : damage);
                item.SubItems.Add(string.IsNullOrEmpty(blocked) ? "0" : blocked);
                item.SubItems.Add(string.IsNullOrEmpty(assisted) ? "0" : assisted);
                item.SubItems.Add(isDestroyed ? _lang.T("history.destroyed") : _lang.T("history.survived"));
                item.SubItems.Add(resultText);

                if (result == "win") item.ForeColor = Color.FromArgb(20, 120, 40);
                else if (result == "loss") item.ForeColor = Color.FromArgb(180, 50, 50);

                item.Tag = dict;
                _lstBattles.Items.Add(item);
                _battleEntries.Add(dict);
            }

            // 序号倒序：最老的一条是 1 号
            for (int i = 0; i < _lstBattles.Items.Count; i++)
                _lstBattles.Items[i].Text = (_lstBattles.Items.Count - i).ToString();

            if (_lblBattleSummary != null)
            {
                int total = wins + losses + draws;
                int decided = wins + losses;
                string rate = decided > 0
                    ? ((wins * 100.0 / decided).ToString("0.0") + "%")
                    : "-";
                _lblBattleSummary.Text = _lang.T("history.summaryTotal", total);
                if (_lblSumWins != null) _lblSumWins.Text = _lang.T("history.summaryWins", wins);
                if (_lblSumLosses != null) _lblSumLosses.Text = _lang.T("history.summaryLosses", losses);
                if (_lblSumDraws != null) _lblSumDraws.Text = _lang.T("history.summaryDraws", draws);
                if (_lblSumRate != null) _lblSumRate.Text = _lang.T("history.summaryRate", rate);
            }

            UpdateEloJoke(wins, losses);

            // 趋势图和车辆统计跟着一起刷新
            if (_trendPanel != null) _trendPanel.Invalidate();
            RefreshVehicleStats();
            RelayoutHistoryLists();
            if (false)
            {
                // 占位，保持原有的括号配对
            }
        }

        /// <summary>列表固定高度，内部滚动；整页不出现滚动条。</summary>
        void RelayoutHistoryLists()
        {
            if (_lstBattles != null) _lstBattles.Height = 356;
            if (_lstVehicleStats != null) _lstVehicleStats.Height = 420;
            if (_btnHistoryRefresh != null) _btnHistoryRefresh.Top = 428;
            if (_lblHistoryNote != null) _lblHistoryNote.Top = 433;
            if (_historyTabs != null) _historyTabs.Height = 506;
            if (_historyCard != null) _historyCard.Height = 560;
        }

        static int MeasureListHeight(ListView lv)
        {
            if (lv == null) return 0;
            if (lv.Items.Count == 0) return 120;
            try
            {
                var last = lv.GetItemRect(lv.Items.Count - 1);
                int h = last.Bottom + 8;
                if (h < 120) h = 120;
                return h;
            }
            catch { return 0; }
        }
    }
}
