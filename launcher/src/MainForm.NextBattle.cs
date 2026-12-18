// MainForm.NextBattle.cs - 下一局热重载
//
// 启动器点「应用到下一局」时，把当前界面的设置写进 <游戏目录>\oh2_next_battle.json。
// 游戏内的 mod 在 battle.enter 之前读这个文件、盖到 config 上，然后删掉它。
// 所以游戏开着也能改，不用重启。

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
        /// <summary>地图下拉里的一项：显示中文名，存的是几何名。</summary>
        class MapEntry
        {
            public string Id;
            public string Name;
            public override string ToString() { return Name; }
        }

        string GameRootOrNull()
        {
            string root = null;
            if (_game != null && _game.IsUsable) root = _game.Root;
            if (string.IsNullOrEmpty(root) && _settings != null && !string.IsNullOrEmpty(_settings.GamePath))
                root = _settings.GamePath;
            return string.IsNullOrEmpty(root) ? null : root;
        }

        string MapsFilePath
        {
            get
            {
                string root = GameRootOrNull();
                return root == null ? null : Path.Combine(root, "oh2_maps.json");
            }
        }

        string NextBattlePath
        {
            get
            {
                string root = GameRootOrNull();
                return root == null ? null : Path.Combine(root, "oh2_next_battle.json");
            }
        }

        /// <summary>读 oh2_maps.json 填地图下拉框。支持新旧两种格式。</summary>
        void RefreshMapList()
        {
            if (_cmbMap == null) return;

            string keep = SelectedMapId();
            _cmbMap.Items.Clear();

            string path = MapsFilePath;
            var entries = new List<MapEntry>();
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string text = File.ReadAllText(path);
                    var parsed = Json.Parse(text) as System.Collections.IEnumerable;
                    if (parsed != null)
                    {
                        foreach (var row in parsed)
                        {
                            var dict = row as Dictionary<string, object>;
                            if (dict != null)
                            {
                                // 新格式：{"id": "...", "name": "中文名"}
                                string id = Str(dict, "id");
                                string name = Str(dict, "name");
                                if (string.IsNullOrEmpty(id)) continue;
                                if (string.IsNullOrEmpty(name)) name = id;
                                else name = RepairMojibake(name);
                                entries.Add(new MapEntry { Id = id, Name = name });
                            }
                            else
                            {
                                // 旧格式：纯字符串数组
                                string id = Convert.ToString(row);
                                if (!string.IsNullOrEmpty(id))
                                    entries.Add(new MapEntry { Id = id, Name = id });
                            }
                        }
                    }
                }
            }
            catch { }

            if (entries.Count == 0)
            {
                var placeholder = new MapEntry { Id = "", Name = _lang.T("nextBattle.noMaps") };
                _cmbMap.Items.Add(placeholder);
                _cmbMap.SelectedIndex = 0;
                _cmbMap.Enabled = false;
                return;
            }

            _cmbMap.Enabled = !(_chkRandomMap != null && _chkRandomMap.Checked);
            int pick = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                _cmbMap.Items.Add(entries[i]);
                if (!string.IsNullOrEmpty(keep) && entries[i].Id == keep) pick = i;
            }
            _cmbMap.SelectedIndex = pick;
        }

        /// <summary>当前选中的几何名。</summary>
        string SelectedMapId()
        {
            if (_cmbMap == null) return null;
            var entry = _cmbMap.SelectedItem as MapEntry;
            return entry == null ? null : entry.Id;
        }

        /// <summary>把当前界面的设置写进 oh2_next_battle.json。</summary>
        void OnApplyNextBattle()
        {
            string path = NextBattlePath;
            if (string.IsNullOrEmpty(path))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var lines = new List<string>();

            // 地图：随机时不写这一项，游戏就按自己的规则挑
            bool randomMap = _chkRandomMap != null && _chkRandomMap.Checked;
            string mapId = SelectedMapId();
            if (!randomMap && !string.IsNullOrEmpty(mapId))
                lines.Add("  \"BATTLE_MAP\": \"" + mapId.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");

            // 难度
            int diff = 1;
            if (_radDifficulty != null)
                for (int i = 0; i < _radDifficulty.Length; i++)
                    if (_radDifficulty[i] != null && _radDifficulty[i].Checked) diff = i;
            lines.Add("  \"AI_FIX_BOT_DIFFICULTY\": " + diff);

            // 队伍人数
            if (_numTeam1 != null) lines.Add("  \"BOTS_TEAM1_COUNT\": " + (int)_numTeam1.Value);
            if (_numTeam2 != null) lines.Add("  \"BOTS_TEAM2_COUNT\": " + (int)_numTeam2.Value);

            // 类别（随机时写空字符串）
            if (_compoRandom != null && _compoRandom.Length >= 2)
            {
                lines.Add("  \"BOTS_TEAM1_COMPOSITION\": \"" + (_compoRandom[0] ? "" : CompositionText("1")) + "\"");
                lines.Add("  \"BOTS_TEAM2_COMPOSITION\": \"" + (_compoRandom[1] ? "" : CompositionText("2")) + "\"");
            }

            // 等级组合
            var pairs = new List<string>();
            if (_chkTierPairs != null && _chkTierRandom != null && !_chkTierRandom.Checked)
            {
                for (int i = 0; i < _chkTierPairs.Length; i++)
                    if (_chkTierPairs[i] != null && _chkTierPairs[i].Checked)
                        pairs.Add((string)_chkTierPairs[i].Tag);
            }
            lines.Add("  \"AI_FIX_TIER_PAIRS\": \"" + string.Join(",", pairs.ToArray()) + "\"");

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine(string.Join(",\r\n", lines.ToArray()));
            sb.AppendLine("}");

            try
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));

                // 同时把队伍人数/配比写进 config.json：
                // 以前只写下一局文件，打完一局就还原成默认，玩家以为设置被重置了。
                PersistTeamSettings();
                _statusLabel.Text = _lang.T("nextBattle.staged");
                MessageBox.Show(this, _lang.T("nextBattle.done", lines.Count), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
