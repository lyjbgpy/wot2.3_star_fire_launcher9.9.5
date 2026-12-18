// MainForm.TeamPreset.cs - 队伍方案预设
//
// 解决：改完队伍人数 / 车型配比，打完一局又恢复默认。
//
// 做法：
//   · 方案存在 exe 旁边的 队伍方案.json（可自己编辑/备份）
//   · 「保存当前设置」= 把界面上的两队人数和配比存进这个文件，
//     同时立刻写进 config.json（永久生效，不是只管一局）
//   · 「应用所选方案」= 把方案填回界面 + 写 config.json
//   · 「删除方案」= 从文件里删掉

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
        class TeamPreset
        {
            public string Name = "";
            public int Team1;
            public int Team2;
            public string Compo1 = "";
            public string Compo2 = "";
        }

        readonly List<TeamPreset> _teamPresets = new List<TeamPreset>();
        ComboBox _cmbTeamPreset;
        bool _presetAutoApply;

        string TeamPresetPath
        {
            get
            {
                string dir = AppDir;
                return string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "队伍方案.json");
            }
        }

        void BuildTeamPresetControls(Panel card, int width)
        {
            AddLabel(card, "teamPreset.pick", 16, 46, 90);

            _cmbTeamPreset = new ComboBox();
            _cmbTeamPreset.Location = new Point(110, 43);
            _cmbTeamPreset.Size = new Size(240, 23);
            _cmbTeamPreset.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbTeamPreset.SelectedIndexChanged += delegate
            {
                // 选中方案就直接应用，不用再点「应用方案」
                if (!_presetAutoApply) return;
                if (_numTeam1 == null || _config == null || !_config.Loaded) return;
                OnTeamPresetApply();
            };
            card.Controls.Add(_cmbTeamPreset);

            var btnRename = new Button();
            btnRename.Location = new Point(594, 41);
            btnRename.Size = new Size(78, 26);
            btnRename.Text = _lang.T("teamPreset.rename");
            btnRename.Click += delegate { OnTeamPresetRename(); };
            card.Controls.Add(btnRename);

            var btnSave = new Button();
            btnSave.Location = new Point(356, 41);
            btnSave.Size = new Size(122, 26);
            btnSave.Text = _lang.T("teamPreset.save");
            btnSave.Click += delegate { OnTeamPresetSave(); };
            card.Controls.Add(btnSave);

            var btnApply = new Button();
            btnApply.Location = new Point(486, 41);
            btnApply.Size = new Size(100, 26);
            btnApply.Text = _lang.T("teamPreset.apply");
            btnApply.Click += delegate { OnTeamPresetApply(); };
            card.Controls.Add(btnApply);

            var btnDelete = new Button();
            btnDelete.Location = new Point(680, 41);
            btnDelete.Size = new Size(62, 26);
            btnDelete.Text = _lang.T("teamPreset.delete");
            btnDelete.Click += delegate { OnTeamPresetDelete(); };
            card.Controls.Add(btnDelete);

            AddRawLabel(card, _lang.T("teamPreset.note"), 16, 72, width - 32, Color.Gray, null);

            LoadTeamPresets();
            RefreshTeamPresetCombo();
            _presetAutoApply = true;   // 之后用户换方案就自动应用
        }

        // ---------------- 读写 ----------------

        void LoadTeamPresets()
        {
            _teamPresets.Clear();
            try
            {
                string path = TeamPresetPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                string raw = File.ReadAllText(path, Encoding.UTF8);
                var parsed = Json.Parse(raw) as System.Collections.IEnumerable;
                if (parsed == null) return;

                foreach (object row in parsed)
                {
                    var dict = row as IDictionary<string, object>;
                    if (dict == null) continue;
                    var p = new TeamPreset();
                    p.Name = StrOf(dict, "name");
                    p.Team1 = IntOf(dict, "team1");
                    p.Team2 = IntOf(dict, "team2");
                    p.Compo1 = StrOf(dict, "compo1");
                    p.Compo2 = StrOf(dict, "compo2");
                    if (p.Name.Length > 0) _teamPresets.Add(p);
                }
            }
            catch { }
        }

        static string StrOf(IDictionary<string, object> d, string k)
        {
            object v;
            if (!d.TryGetValue(k, out v) || v == null) return "";
            return Convert.ToString(v);
        }

        static int IntOf(IDictionary<string, object> d, string k)
        {
            object v;
            if (!d.TryGetValue(k, out v) || v == null) return 0;

            // Json 的数字是 JsonNumber 结构体，不实现 IConvertible，
            // 直接 Convert.ToInt32 会抛 InvalidCastException。
            if (v is JsonNumber) return (int)((JsonNumber)v).Value;

            int n;
            return int.TryParse(Convert.ToString(v), out n) ? n : 0;
        }

        void SaveTeamPresetsFile()
        {
            string path = TeamPresetPath;
            if (string.IsNullOrEmpty(path)) return;

            var sb = new StringBuilder();
            sb.AppendLine("[");
            for (int i = 0; i < _teamPresets.Count; i++)
            {
                var p = _teamPresets[i];
                sb.Append("  {");
                sb.Append("\"name\": \"" + Escape(p.Name) + "\", ");
                sb.Append("\"team1\": " + p.Team1 + ", ");
                sb.Append("\"team2\": " + p.Team2 + ", ");
                sb.Append("\"compo1\": \"" + Escape(p.Compo1) + "\", ");
                sb.Append("\"compo2\": \"" + Escape(p.Compo2) + "\"");
                sb.Append("}");
                sb.AppendLine(i == _teamPresets.Count - 1 ? "" : ",");
            }
            sb.AppendLine("]");

            try { File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false)); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static string Escape(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        void RefreshTeamPresetCombo()
        {
            if (_cmbTeamPreset == null) return;
            bool prev = _presetAutoApply;
            _presetAutoApply = false;
            _cmbTeamPreset.Items.Clear();
            foreach (var p in _teamPresets) _cmbTeamPreset.Items.Add(p.Name);
            if (_cmbTeamPreset.Items.Count > 0) _cmbTeamPreset.SelectedIndex = 0;
            _presetAutoApply = prev;
        }

        // ---------------- 操作 ----------------

        void OnTeamPresetSave()
        {
            string name = PromptForName(_lang.T("teamPreset.nameTitle"), _lang.T("teamPreset.namePrompt"), "");
            if (string.IsNullOrEmpty(name)) return;
            name = name.Trim();
            if (name.Length == 0) return;

            TeamPreset target = null;
            foreach (var p in _teamPresets)
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { target = p; break; }
            if (target == null)
            {
                target = new TeamPreset();
                target.Name = name;
                _teamPresets.Add(target);
            }

            target.Team1 = _numTeam1 == null ? 0 : (int)_numTeam1.Value;
            target.Team2 = _numTeam2 == null ? 0 : (int)_numTeam2.Value;
            target.Compo1 = (_compoRandom != null && _compoRandom.Length > 0 && _compoRandom[0]) ? "" : CompositionText("1");
            target.Compo2 = (_compoRandom != null && _compoRandom.Length > 1 && _compoRandom[1]) ? "" : CompositionText("2");

            SaveTeamPresetsFile();
            RefreshTeamPresetCombo();
            _cmbTeamPreset.SelectedItem = name;

            PersistTeamSettings();
            _statusLabel.Text = _lang.T("teamPreset.saved", name);
            LogLine(_lang.T("teamPreset.saved", name));
        }

        void OnTeamPresetApply()
        {
            if (_cmbTeamPreset == null || _cmbTeamPreset.SelectedIndex < 0) return;
            string name = Convert.ToString(_cmbTeamPreset.SelectedItem);

            TeamPreset target = null;
            foreach (var p in _teamPresets)
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { target = p; break; }
            if (target == null) return;

            if (_numTeam1 != null) SetNum(_numTeam1, target.Team1);
            if (_numTeam2 != null) SetNum(_numTeam2, target.Team2);

            if (_compoRandom != null && _compoRandom.Length >= 2)
            {
                _compoRandom[0] = string.IsNullOrEmpty(target.Compo1);
                _compoRandom[1] = string.IsNullOrEmpty(target.Compo2);
                if (!_compoRandom[0]) FillCompositionFromText("1", target.Compo1);
                if (!_compoRandom[1]) FillCompositionFromText("2", target.Compo2);
            }

            PersistTeamSettings();
            _statusLabel.Text = _lang.T("teamPreset.applied", name);
            LogLine(_lang.T("teamPreset.applied", name));
        }

        void OnTeamPresetRename()
        {
            if (_cmbTeamPreset == null || _cmbTeamPreset.SelectedIndex < 0) return;
            string oldName = Convert.ToString(_cmbTeamPreset.SelectedItem);

            string newName = PromptForName(_lang.T("teamPreset.renameTitle"), _lang.T("teamPreset.renamePrompt"), oldName);
            if (string.IsNullOrEmpty(newName)) return;
            newName = newName.Trim();
            if (newName.Length == 0 || string.Equals(newName, oldName, StringComparison.Ordinal)) return;

            foreach (var p in _teamPresets)
            {
                if (string.Equals(p.Name, newName, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, _lang.T("teamPreset.duplicate", newName), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            foreach (var p in _teamPresets)
            {
                if (string.Equals(p.Name, oldName, StringComparison.OrdinalIgnoreCase))
                {
                    p.Name = newName;
                    break;
                }
            }

            SaveTeamPresetsFile();
            RefreshTeamPresetCombo();
            _cmbTeamPreset.SelectedItem = newName;
            _statusLabel.Text = _lang.T("teamPreset.renamed", newName);
            LogLine(_lang.T("teamPreset.renamed", newName));
        }

        void OnTeamPresetDelete()
        {
            if (_cmbTeamPreset == null || _cmbTeamPreset.SelectedIndex < 0) return;
            string name = Convert.ToString(_cmbTeamPreset.SelectedItem);

            if (MessageBox.Show(this, _lang.T("teamPreset.deleteAsk", name), _lang.T("dialog.warn"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            for (int i = _teamPresets.Count - 1; i >= 0; i--)
                if (string.Equals(_teamPresets[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    _teamPresets.RemoveAt(i);

            SaveTeamPresetsFile();
            RefreshTeamPresetCombo();
            _statusLabel.Text = _lang.T("teamPreset.deleted", name);
        }

        /// <summary>把两队人数和配比立刻写进 config.json（永久生效，不会一局后还原）。</summary>
        void PersistTeamSettings()
        {
            if (_config == null || !_config.Loaded) return;

            if (_numTeam1 != null) SetIfNum("BOTS_TEAM1_COUNT", (double)(int)_numTeam1.Value, false);
            if (_numTeam2 != null) SetIfNum("BOTS_TEAM2_COUNT", (double)(int)_numTeam2.Value, false);

            if (_compoRandom != null && _compoRandom.Length >= 2)
            {
                SetIfStr("BOTS_TEAM1_COMPOSITION", _compoRandom[0] ? "" : CompositionText("1"));
                SetIfStr("BOTS_TEAM2_COMPOSITION", _compoRandom[1] ? "" : CompositionText("2"));
            }

            string error;
            if (_config.Save(out error))
                LogLine("已写入队伍设置：" + _config.Path);
            else
                LogLine("写入队伍设置失败：" + error);
        }
    }
}
