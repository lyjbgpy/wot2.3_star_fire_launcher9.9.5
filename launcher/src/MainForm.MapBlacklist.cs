// MainForm.MapBlacklist.cs - 地图黑名单
//
// 对应 OH2 的 BATTLE_MAP_BLACKLIST（逗号分隔的几何名）。
// battle.py 随机挑图时会把名单里的地图跳过，所以不用装 mod。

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
        void ShowMapBlacklist()
        {
            if (_config == null || !_config.Loaded)
            {
                MessageBox.Show(this, _lang.T("status.modNotInstalled"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var maps = LoadMapEntries();
            if (maps.Count == 0)
            {
                MessageBox.Show(this, _lang.T("map.empty"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string current = _config.GetString("BATTLE_MAP_BLACKLIST", "");
            var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in current.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                blocked.Add(part.Trim());

            var dlg = new Form();
            dlg.Text = _lang.T("map.blacklistTitle");
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.MinimizeBox = false;
            dlg.MaximizeBox = false;
            dlg.ClientSize = new Size(430, 560);
            dlg.BackColor = Color.White;

            var hint = new Label();
            hint.Text = _lang.T("map.blacklistHint");
            hint.Location = new Point(14, 10);
            hint.Size = new Size(402, 40);
            hint.ForeColor = Color.Gray;
            dlg.Controls.Add(hint);

            var list = new CheckedListBox();
            list.Location = new Point(14, 54);
            list.Size = new Size(402, 430);
            list.CheckOnClick = true;
            list.Font = new Font("微软雅黑", 9.5f);
            foreach (var m in maps)
            {
                string label = m.Name;
                if (!string.IsNullOrEmpty(m.Id) && !string.Equals(m.Name, m.Id, StringComparison.Ordinal))
                    label += "    · " + m.Id;
                int idx = list.Items.Add(label);
                if (blocked.Contains(m.Id ?? "")) list.SetItemChecked(idx, true);
            }
            dlg.Controls.Add(list);

            var btnAll = new Button();
            btnAll.Text = _lang.T("map.selectAll");
            btnAll.Location = new Point(14, 496);
            btnAll.Size = new Size(90, 30);
            btnAll.Click += delegate
            {
                for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, true);
            };
            dlg.Controls.Add(btnAll);

            var btnNone = new Button();
            btnNone.Text = _lang.T("map.selectNone");
            btnNone.Location = new Point(110, 496);
            btnNone.Size = new Size(90, 30);
            btnNone.Click += delegate
            {
                for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, false);
            };
            dlg.Controls.Add(btnNone);

            var btnSave = new Button();
            btnSave.Text = _lang.T("map.save");
            btnSave.Location = new Point(228, 496);
            btnSave.Size = new Size(90, 30);
            btnSave.DialogResult = DialogResult.OK;
            dlg.Controls.Add(btnSave);

            var btnCancel = new Button();
            btnCancel.Text = _lang.T("map.cancel");
            btnCancel.Location = new Point(324, 496);
            btnCancel.Size = new Size(90, 30);
            btnCancel.DialogResult = DialogResult.Cancel;
            dlg.Controls.Add(btnCancel);

            dlg.AcceptButton = btnSave;
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var selected = new List<string>();
            for (int i = 0; i < list.Items.Count && i < maps.Count; i++)
                if (list.GetItemChecked(i) && !string.IsNullOrEmpty(maps[i].Id))
                    selected.Add(maps[i].Id);

            _config.Set("BATTLE_MAP_BLACKLIST", string.Join(",", selected.ToArray()));
            string err;
            if (_config.Save(out err))
            {
                ShowStatus(_lang.T("map.saved", selected.Count), false);
                LogLine("地图黑名单：" + selected.Count + " 张");
                MarkDirty();
            }
            else
            {
                MessageBox.Show(this, err, _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        List<MapEntry> LoadMapEntries()
        {
            var entries = new List<MapEntry>();
            string path = MapsFilePath;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return entries;
                var parsed = Json.Parse(File.ReadAllText(path)) as System.Collections.IEnumerable;
                if (parsed == null) return entries;
                foreach (var row in parsed)
                {
                    var dict = row as Dictionary<string, object>;
                    if (dict != null)
                    {
                        string id = Str(dict, "id");
                        string name = Str(dict, "name");
                        if (string.IsNullOrEmpty(id)) continue;
                        entries.Add(new MapEntry { Id = id, Name = string.IsNullOrEmpty(name) ? id : RepairMojibake(name) });
                    }
                    else
                    {
                        string id = Convert.ToString(row);
                        if (!string.IsNullOrEmpty(id))
                            entries.Add(new MapEntry { Id = id, Name = id });
                    }
                }
            }
            catch { }
            return entries;
        }
    }
}
