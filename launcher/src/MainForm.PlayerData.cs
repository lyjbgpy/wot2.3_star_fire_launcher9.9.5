// MainForm.PlayerData.cs - 玩家数据管理页
//
// 钱包数据由游戏侧导出到 <游戏目录>\oh2_player_data.json（account.dat 是
// pickle，引用了游戏模块，外部解不开）。启动器只负责读这个 JSON 并显示。
// 游戏没跑过、或还没导出时显示 "—"。

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        Label _lblWalletUpdated, _lblSumVehicles, _lblSumGold, _lblSumCredits, _lblSumFreeXp;
        NumericUpDown _numBondsPerBattle, _numGoldPerBattle;
        NumericUpDown _numCredMult, _numXpMult;

        /// <summary>游戏导出的钱包 JSON 的位置。</summary>
        string PlayerDataPath
        {
            get
            {
                string root = null;
                if (_game != null && _game.IsUsable) root = _game.Root;
                if (string.IsNullOrEmpty(root) && !string.IsNullOrEmpty(_settings.GamePath))
                    root = _settings.GamePath;
                if (string.IsNullOrEmpty(root)) return null;
                return Path.Combine(root, "oh2_player_data.json");
            }
        }

        /// <summary>读 JSON 里的一个整数字段（不做完整 JSON 解析，够用就行）。</summary>
        static long ReadJsonNumber(string text, string key, long fallback)
        {
            try
            {
                string marker = "\"" + key + "\"";
                int at = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (at < 0) return fallback;
                int colon = text.IndexOf(':', at + marker.Length);
                if (colon < 0) return fallback;
                int i = colon + 1;
                while (i < text.Length && (text[i] == ' ' || text[i] == '\t')) i++;
                int start = i;
                while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '-' || text[i] == '.')) i++;
                if (i <= start) return fallback;
                double value;
                if (!double.TryParse(text.Substring(start, i - start),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out value))
                    return fallback;
                return (long)Math.Round(value);
            }
            catch { return fallback; }
        }

        /// <summary>读 JSON 里的一个小数字段（概率）。</summary>
        static double ReadJsonDouble(string text, string key, double fallback)
        {
            try
            {
                string marker = "\"" + key + "\"";
                int at = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (at < 0) return fallback;
                int colon = text.IndexOf(':', at + marker.Length);
                if (colon < 0) return fallback;
                int i = colon + 1;
                while (i < text.Length && (text[i] == ' ' || text[i] == '\t')) i++;
                int start = i;
                while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '-' || text[i] == '.' || text[i] == 'e' || text[i] == 'E')) i++;
                if (i <= start) return fallback;
                double value;
                if (!double.TryParse(text.Substring(start, i - start),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out value))
                    return fallback;
                return value;
            }
            catch { return fallback; }
        }

        static string Thousands(long value)
        {
            return value.ToString("N0");
        }

        /// <summary>刷新钱包显示。</summary>

        /// <summary>存档页顶部概要：车辆数、金币、银币、自由经验。</summary>
        void RefreshSaveSummary()
        {
            if (_lblSumVehicles == null) return;

            long gold = 0, credits = 0, freeXp = 0, vehicles = 0;
            try
            {
                string p = PlayerDataPath;
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    string text = File.ReadAllText(p, Encoding.UTF8);
                    gold = ReadJsonNumber(text, "gold", 0);
                    credits = ReadJsonNumber(text, "credits", 0);
                    freeXp = ReadJsonNumber(text, "freeXP", 0);
                }
            }
            catch { }

            try
            {
                string root = GameDir;
                if (!string.IsNullOrEmpty(root))
                {
                    string vp = Path.Combine(root, "oh2_vehicles.json");
                    if (File.Exists(vp))
                    {
                        string text = File.ReadAllText(vp, Encoding.UTF8);
                        var rootObj = Json.Parse(text) as IDictionary<string, object>;
                        if (rootObj != null && rootObj.ContainsKey("owned"))
                        {
                            var arr = rootObj["owned"] as IList;
                            if (arr != null) vehicles = arr.Count;
                        }
                    }
                }
            }
            catch { }

            _lblSumVehicles.Text = _lang.T("saves.sumVehicles", vehicles);
            _lblSumGold.Text = _lang.T("saves.sumGold", gold.ToString("N0"));
            _lblSumCredits.Text = _lang.T("saves.sumCredits", credits.ToString("N0"));
            _lblSumFreeXp.Text = _lang.T("saves.sumFreeXp", freeXp.ToString("N0"));
        }

        void RefreshPlayerData()
        {
            if (_txtCredits == null) return;

            string path = PlayerDataPath;
            string text = null;
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    text = File.ReadAllText(path);
            }
            catch { }

            if (text == null)
            {
                string dash = _lang.T("wallet.unknown");
                if (_txtCredits != null) _txtCredits.Text = dash;
                if (_txtGold != null) _txtGold.Text = dash;
                if (_txtBonds != null) _txtBonds.Text = dash;
                if (_txtFreeXP != null) _txtFreeXP.Text = dash;
                if (_lblWalletUpdated != null)
                    _lblWalletUpdated.Text = _lang.T("wallet.noData");
                return;
            }

            // 填进可编辑输入框；用千分位显示，保存时会被剥掉
            if (_txtCredits != null) _txtCredits.Text = Thousands(ReadJsonNumber(text, "credits", 0));
            if (_txtGold != null) _txtGold.Text = Thousands(ReadJsonNumber(text, "gold", 0));
            if (_txtBonds != null) _txtBonds.Text = Thousands(ReadJsonNumber(text, "bonds", 0));
            if (_txtFreeXP != null) _txtFreeXP.Text = Thousands(ReadJsonNumber(text, "freeXP", 0));

            if (_lblWalletUpdated != null)
            {
                try
                {
                    _lblWalletUpdated.Text = _lang.T("wallet.updated",
                        File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm"));
                }
                catch { }
            }
        }
    }
}
