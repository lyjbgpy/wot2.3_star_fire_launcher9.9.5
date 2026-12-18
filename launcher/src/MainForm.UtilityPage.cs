// MainForm.UtilityPage.cs - 作弊功能里的击杀掉宝 / 修理急救卡片
//
// 这两个 mod 已内置到 payload，部署时自动安装。
// 这里的设置写入 游戏目录\mods\configs\mod_manager.json，
// 对应 mod 的 killdrop / repairheal 段落。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        CheckBox _chkRepairheal, _chkKitRepair, _chkKitMedkit, _chkCrewXp;
        NumericUpDown _numKillVehicle, _numKillResource, _numRepairPct, _numCrewXp;
        Label _lblUtilityInfo;

        string UtilityConfigPath
        {
            get
            {
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) return null;
                return Path.Combine(Path.Combine(Path.Combine(root, "mods"), "configs"), "mod_manager.json");
            }
        }

        int BuildCheatUtilityCards(Panel page, int top)
        {
            int width = 780;

            // 修理急救
            var card2 = AddCard(page, "group.repairheal", 0, top, width, 260);
            AddResetButton(card2, width, ResetRepairheal);
            _chkRepairheal = new CheckBox();
            _chkRepairheal.Location = new Point(16, 40);
            _chkRepairheal.Size = new Size(220, 24);
            _chkRepairheal.Text = "启用修理急救加血";
            _chkRepairheal.Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
            card2.Controls.Add(_chkRepairheal);

            AddRawLabel(card2, "使用修理包/急救包时，按最大生命值百分比立即回血。", 16, 70, width - 32, Color.Gray, null);

            AddLabel(card2, "回血比例", 16, 104, 90);
            _numRepairPct = AddNum(card2, 110, 102, 1, 100, 25, 1, 0, 60);
            AddRawLabel(card2, "%", 176, 104, 20, Color.Gray, null);

            _chkKitRepair = new CheckBox();
            _chkKitRepair.Location = new Point(240, 102);
            _chkKitRepair.Size = new Size(110, 24);
            _chkKitRepair.Text = "修理包生效";
            card2.Controls.Add(_chkKitRepair);

            _chkKitMedkit = new CheckBox();
            _chkKitMedkit.Location = new Point(360, 102);
            _chkKitMedkit.Size = new Size(110, 24);
            _chkKitMedkit.Text = "急救包生效";
            card2.Controls.Add(_chkKitMedkit);

            AddRawLabel(card2, "乘员经验", 16, 146, 90, Color.FromArgb(60, 64, 70), null);
            _chkCrewXp = new CheckBox();
            _chkCrewXp.Location = new Point(16, 168);
            _chkCrewXp.Size = new Size(150, 24);
            _chkCrewXp.Text = "战斗结束给乘员加经验";
            card2.Controls.Add(_chkCrewXp);

            AddLabel(card2, "经验倍率", 240, 170, 90);
            _numCrewXp = AddNum(card2, 334, 168, 0, 10, 2, 0.5m, 1, 60);
            AddRawLabel(card2, "倍（0 表示不加）", 400, 170, 140, Color.Gray, null);

            AddRawLabel(card2, "经验来源为战斗总经验，倍率 0～10，步进 0.5。", 16, 208, width - 32, Color.Gray, null);

            _lblUtilityInfo = AddRawLabel(card2, "", 16, 240, width - 32, Color.Gray, null);

            LoadUtilityConfig();
            return top + 280;
        }

        void BindUtilityAutoSave()
        {
            EventHandler save = delegate { if (!_loadingValues) SaveUtilityConfig(); };
            if (_chkRepairheal != null) _chkRepairheal.CheckedChanged += save;
            if (_chkKitRepair != null) _chkKitRepair.CheckedChanged += save;
            if (_chkKitMedkit != null) _chkKitMedkit.CheckedChanged += save;
            if (_chkCrewXp != null) _chkCrewXp.CheckedChanged += save;
            if (_numRepairPct != null) _numRepairPct.ValueChanged += save;
            if (_numCrewXp != null) _numCrewXp.ValueChanged += save;
        }

        void EnsureUtilityDefaults()
        {
            try
            {
                string path = UtilityConfigPath;
                if (string.IsNullOrEmpty(path)) return;
                var root = new Dictionary<string, object>();
                if (File.Exists(path))
                {
                    var parsed = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                    if (parsed != null) root = new Dictionary<string, object>(parsed);
                }
                bool changed = false;
                if (!root.ContainsKey("repairheal"))
                {
                    var rh = new Dictionary<string, object>();
                    rh["enabled"] = false;
                    rh["pct"] = 25.0;
                    rh["kits"] = new List<object>();
                    rh["crewxp"] = new Dictionary<string, object> {
                        { "enabled", false }, { "source", "total" }, { "multiplier", 2.0 }
                    };
                    root["repairheal"] = rh;
                    changed = true;
                }
                if (root.ContainsKey("battle_supply"))
                {
                    root.Remove("battle_supply");
                    changed = true;
                }
                if (changed)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, Json.Write(root), new UTF8Encoding(false));
                }
            }
            catch { }
        }

        void ResetRepairheal()
        {
            _loadingValues = true;
            try
            {
                if (_chkRepairheal != null) _chkRepairheal.Checked = false;
                SetNum(_numRepairPct, 25);
                if (_chkKitRepair != null) _chkKitRepair.Checked = false;
                if (_chkKitMedkit != null) _chkKitMedkit.Checked = false;
                if (_chkCrewXp != null) _chkCrewXp.Checked = false;
                SetNum(_numCrewXp, 2.0);
            }
            finally { _loadingValues = false; }
        }

        void LoadUtilityConfig()
        {
            bool repairEnabled = false;
            decimal pct = 25, crew = 2;
            bool kitRepair = false, kitMedkit = false, crewEnabled = false;

            try
            {
                string path = UtilityConfigPath;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                    if (root != null)
                    {
                        var rh = root.ContainsKey("repairheal") ? root["repairheal"] as IDictionary<string, object> : null;
                        if (rh != null)
                        {
                            repairEnabled = GetBool(rh, "enabled", false);
                            pct = GetDec(rh, "pct", 25);
                            var kits = rh.ContainsKey("kits") ? rh["kits"] as IEnumerable<object> : null;
                            if (kits != null)
                            {
                                kitRepair = false; kitMedkit = false;
                                foreach (var k in kits)
                                {
                                    string s = Convert.ToString(k);
                                    if (s == "repair") kitRepair = true;
                                    if (s == "medkit") kitMedkit = true;
                                }
                            }
                            var crewObj = rh.ContainsKey("crewxp") ? rh["crewxp"] as IDictionary<string, object> : null;
                            if (crewObj != null)
                            {
                                crewEnabled = GetBool(crewObj, "enabled", false);
                                crew = GetDec(crewObj, "multiplier", 2);
                            }
                        }
                    }
                }
            }
            catch { }

            _chkRepairheal.Checked = repairEnabled;
            _numRepairPct.Value = UtilityClamp(pct, 1, 100);
            _chkKitRepair.Checked = kitRepair;
            _chkKitMedkit.Checked = kitMedkit;
            _chkCrewXp.Checked = crewEnabled;
            _numCrewXp.Value = UtilityClamp(crew, 0, 10);
            if (_lblUtilityInfo != null)
                _lblUtilityInfo.Text = "配置文件：" + (UtilityConfigPath ?? "（未设置游戏目录）");
        }

        void SaveUtilityConfig()
        {
            try
            {
                string path = UtilityConfigPath;
                if (string.IsNullOrEmpty(path))
                {
                    MessageBox.Show(this, "还没设置游戏目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                IDictionary<string, object> root = null;
                if (File.Exists(path))
                    root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                if (root == null) root = new Dictionary<string, object>();

                var kits = new List<object>();
                if (_chkKitRepair.Checked) kits.Add("repair");
                if (_chkKitMedkit.Checked) kits.Add("medkit");
                var crew = new Dictionary<string, object>();
                crew["enabled"] = _chkCrewXp.Checked;
                crew["source"] = "total";
                crew["multiplier"] = (double)_numCrewXp.Value;

                var rh = new Dictionary<string, object>();
                rh["enabled"] = _chkRepairheal.Checked;
                rh["pct"] = (double)_numRepairPct.Value;
                rh["kits"] = kits;
                rh["crewxp"] = crew;
                root["repairheal"] = rh;

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, Json.Write(root), new UTF8Encoding(false));
                ToastSaved("作弊功能");
                if (_lblUtilityInfo != null)
                    _lblUtilityInfo.Text = "已写入：" + path;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        static bool GetBool(IDictionary<string, object> d, string key, bool def)
        {
            try
            {
                if (!d.ContainsKey(key)) return def;
                object v = d[key];
                if (v is bool) return (bool)v;
                return Convert.ToBoolean(v);
            }
            catch { return def; }
        }

        static decimal GetDec(IDictionary<string, object> d, string key, decimal def)
        {
            try
            {
                if (!d.ContainsKey(key)) return def;
                return Convert.ToDecimal(d[key]);
            }
            catch { return def; }
        }

        static decimal UtilityClamp(decimal v, decimal min, decimal max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
