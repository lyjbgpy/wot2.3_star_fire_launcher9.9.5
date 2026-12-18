// MainForm.VehicleRules.cs - 具体车型编辑器
//
// 给某一辆车单独设倍率，覆盖全局值。支持 9 项：
//     伤害 装甲 装填 视野 隐蔽 血量 弹药 速度 功率
//
// 存在 config 的一个字符串里：
//     AI_FIX_VEHICLE_RULES = "Ch05_T34_2|3|2|0.5|||||||;;T-34-2|1.5||||||||"
// 每条 10 段，用 | 分隔：车辆名 + 9 个倍率。
// 空字段 = 这一项不覆盖（沿用全局倍率）。规则之间用 ;; 分隔。
// 老格式只有 5 个倍率，缺的按"不覆盖"处理，能直接兼容。
//
// 车辆名同时匹配内部名（Ch05_T34_2）和显示名（T-34-2），不分大小写，
// 先找完全相等，再找包含。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ListView _lstVehicleRules;

        const string VehicleRulesKey = "AI_FIX_VEHICLE_RULES";

        /// <summary>规则里的 9 项，顺序必须和 mod 的 _STAT_COLUMN 一致。</summary>
        static readonly string[] VehicleRuleKeys = new string[]
        {
            "vr.colDamage", "vr.colArmor", "vr.colReload", "vr.colVision", "vr.colCamo",
            "vr.colHp", "vr.colAmmo", "vr.colSpeed", "vr.colPower"
        };

        /// <summary>规则里每一项的简短标签，用来在列表里拼摘要。</summary>
        static readonly string[] VehicleRuleShortKeys = new string[]
        {
            "vr.shortDamage", "vr.shortArmor", "vr.shortReload", "vr.shortVision", "vr.shortCamo",
            "vr.shortHp", "vr.shortAmmo", "vr.shortSpeed", "vr.shortPower"
        };

        class VehicleRule
        {
            public string Name = "";
            public double[] Values = new double[9];
        }

        // ---------------- 解析 / 序列化 ----------------

        List<VehicleRule> ParseVehicleRules(string raw)
        {
            var list = new List<VehicleRule>();
            if (string.IsNullOrEmpty(raw)) return list;

            foreach (string chunk in raw.Split(new string[] { ";;" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string part = chunk.Trim();
                if (part.Length == 0) continue;
                string[] fields = part.Split('|');
                if (fields.Length < 2) continue;

                var rule = new VehicleRule();
                rule.Name = fields[0].Trim();
                if (rule.Name.Length == 0) continue;

                for (int i = 0; i < rule.Values.Length; i++)
                {
                    int pos = i + 1;
                    if (pos >= fields.Length) break;      // 老格式只有 5 项，后面的留 0
                    double v;
                    if (double.TryParse(fields[pos].Trim(), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out v) && v > 0)
                        rule.Values[i] = v;
                }
                list.Add(rule);
            }
            return list;
        }

        string SerializeVehicleRules(List<VehicleRule> rules)
        {
            var sb = new StringBuilder();
            foreach (var r in rules)
            {
                if (r == null || string.IsNullOrEmpty(r.Name)) continue;
                if (sb.Length > 0) sb.Append(";;");
                sb.Append(r.Name.Replace("|", "_").Replace(";", "_"));
                for (int i = 0; i < 9; i++)
                {
                    sb.Append('|');
                    if (r.Values[i] > 0) sb.Append(r.Values[i].ToString(CultureInfo.InvariantCulture));
                }
            }
            return sb.ToString();
        }

        /// <summary>把一条规则拼成「伤害×3 装甲×2 装填×0.5」这样的摘要。</summary>
        string VehicleRuleSummary(VehicleRule rule)
        {
            var parts = new List<string>();
            for (int i = 0; i < 9; i++)
            {
                if (rule.Values[i] > 0)
                    parts.Add(_lang.T(VehicleRuleShortKeys[i]) + "×" + rule.Values[i].ToString("0.##"));
            }
            return parts.Count == 0 ? "-" : string.Join(" ", parts.ToArray());
        }

        // ---------------- 界面 ----------------

        void BuildVehicleRuleCard(Panel page, int width)
        {
            var card = AddCard(page, "group.vehicleRules", 0, 580, width, 250);
            AddResetButton(card, width, ResetVehicleRules);

            AddRawLabel(card, _lang.T("vr.note"), 16, 32, width - 32, Color.Gray, null);

            _lstVehicleRules = new ListView();
            _lstVehicleRules.Location = new Point(16, 62);
            _lstVehicleRules.Size = new Size(width - 32, 136);
            _lstVehicleRules.View = View.Details;
            _lstVehicleRules.FullRowSelect = true;
            _lstVehicleRules.GridLines = false;
            _lstVehicleRules.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _lstVehicleRules.MultiSelect = false;
            _lstVehicleRules.Columns.Add(_lang.T("vr.colVehicle"), 220);
            _lstVehicleRules.Columns.Add(_lang.T("vr.colOverrides"), 520);
            _lstVehicleRules.DoubleClick += delegate { EditVehicleRule(); };
            card.Controls.Add(_lstVehicleRules);

            var btnAdd = new Button();
            btnAdd.Location = new Point(16, 208);
            btnAdd.Size = new Size(96, 28);
            btnAdd.Text = _lang.T("vr.add");
            btnAdd.Click += delegate { AddVehicleRule(); };
            card.Controls.Add(btnAdd);

            var btnEdit = new Button();
            btnEdit.Location = new Point(120, 208);
            btnEdit.Size = new Size(96, 28);
            btnEdit.Text = _lang.T("vr.edit");
            btnEdit.Click += delegate { EditVehicleRule(); };
            card.Controls.Add(btnEdit);

            var btnDel = new Button();
            btnDel.Location = new Point(224, 208);
            btnDel.Size = new Size(96, 28);
            btnDel.Text = _lang.T("vr.delete");
            btnDel.Click += delegate { DeleteVehicleRule(); };
            card.Controls.Add(btnDel);

            LoadVehicleRules();
        }

        void LoadVehicleRules()
        {
            if (_lstVehicleRules == null || _config == null) return;
            string raw = _config.GetString(VehicleRulesKey, "");
            FillVehicleRules(ParseVehicleRules(raw));
        }

        void FillVehicleRules(List<VehicleRule> rules)
        {
            if (_lstVehicleRules == null) return;
            _lstVehicleRules.Items.Clear();
            foreach (var r in rules)
            {
                var item = new ListViewItem(r.Name);
                item.SubItems.Add(VehicleRuleSummary(r));
                item.Tag = r;
                _lstVehicleRules.Items.Add(item);
            }
        }

        void RefreshVehicleRuleRow(ListViewItem item, VehicleRule rule)
        {
            item.Text = rule.Name;
            if (item.SubItems.Count > 1) item.SubItems[1].Text = VehicleRuleSummary(rule);
        }

        List<VehicleRule> CollectVehicleRules()
        {
            var list = new List<VehicleRule>();
            if (_lstVehicleRules == null) return list;
            foreach (ListViewItem item in _lstVehicleRules.Items)
            {
                var r = item.Tag as VehicleRule;
                if (r != null) list.Add(r);
            }
            return list;
        }

        void SaveVehicleRulesToConfig()
        {
            if (_config == null) return;
            _config.Set(VehicleRulesKey, SerializeVehicleRules(CollectVehicleRules()));
        }

        void ResetVehicleRules()
        {
            if (_lstVehicleRules != null) _lstVehicleRules.Items.Clear();
        }

        void AddVehicleRule()
        {
            if (_lstVehicleRules == null) return;
            var rule = new VehicleRule();
            if (!EditVehicleRuleDialog(rule, true)) return;

            var item = new ListViewItem(rule.Name);
            item.SubItems.Add(VehicleRuleSummary(rule));
            item.Tag = rule;
            _lstVehicleRules.Items.Add(item);
        }

        void EditVehicleRule()
        {
            if (_lstVehicleRules == null || _lstVehicleRules.SelectedItems.Count == 0) return;
            var item = _lstVehicleRules.SelectedItems[0];
            var rule = item.Tag as VehicleRule;
            if (rule == null) return;
            if (!EditVehicleRuleDialog(rule, false)) return;
            RefreshVehicleRuleRow(item, rule);
        }

        void DeleteVehicleRule()
        {
            if (_lstVehicleRules == null || _lstVehicleRules.SelectedItems.Count == 0) return;
            _lstVehicleRules.Items.Remove(_lstVehicleRules.SelectedItems[0]);
        }

        /// <summary>从战斗记录里收集出现过的车名，给下拉框做候选。</summary>
        List<string> KnownVehicleNames()
        {
            var names = new List<string>();
            var seen = new Dictionary<string, bool>();
            try
            {
                string path = BattleLogPath;
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return names;
                string text = System.IO.File.ReadAllText(path);
                var parsed = Json.Parse(text) as System.Collections.IEnumerable;
                if (parsed == null) return names;
                foreach (var row in parsed)
                {
                    var dict = row as System.Collections.Generic.IDictionary<string, object>;
                    if (dict == null) continue;
                    string v = Str(dict, "vehicle");
                    if (string.IsNullOrEmpty(v) || v == "-") continue;
                    if (seen.ContainsKey(v)) continue;
                    seen[v] = true;
                    names.Add(v);
                }
            }
            catch { }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        /// <summary>编辑一条规则。返回 true 表示用户点了确定且内容有效。</summary>
        bool EditVehicleRuleDialog(VehicleRule rule, bool isNew)
        {
            using (var dlg = new Form())
            {
                dlg.Text = isNew ? _lang.T("vr.addTitle") : _lang.T("vr.editTitle");
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(560, 400);

                var lblName = new Label();
                lblName.Text = _lang.T("vr.name");
                lblName.Location = new Point(16, 18);
                lblName.Size = new Size(80, 20);
                dlg.Controls.Add(lblName);

                // 可编辑下拉：候选来自战斗记录，也可以自己敲
                var cmbName = new ComboBox();
                cmbName.Location = new Point(104, 16);
                cmbName.Size = new Size(300, 23);
                cmbName.DropDownStyle = ComboBoxStyle.DropDown;
                foreach (string n in KnownVehicleNames()) cmbName.Items.Add(n);
                cmbName.Text = rule.Name;
                dlg.Controls.Add(cmbName);

                var hintNames = new Label();
                hintNames.Text = _lang.T("vr.nameHint");
                hintNames.Location = new Point(104, 44);
                hintNames.Size = new Size(320, 18);
                hintNames.AutoSize = false;
                hintNames.ForeColor = Color.Gray;
                dlg.Controls.Add(hintNames);

                // 9 个倍率，两列排
                var labels = new string[9];
                for (int i = 0; i < 9; i++) labels[i] = _lang.T(VehicleRuleKeys[i]);

                var boxes = new NumericUpDown[9];
                for (int i = 0; i < 9; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    int x = 16 + col * 276;
                    int y = 66 + row * 34;

                    var lbl = new Label();
                    lbl.Text = labels[i];
                    lbl.Location = new Point(x, y + 3);
                    lbl.Size = new Size(96, 20);
                    dlg.Controls.Add(lbl);

                    var box = new NumericUpDown();
                    box.DecimalPlaces = 1;
                    box.Increment = 0.1m;
                    box.Minimum = 0m;
                    box.Maximum = 100m;
                    box.TextAlign = HorizontalAlignment.Left;
                    decimal seed = (decimal)rule.Values[i];
                    if (seed < 0m) seed = 0m;
                    if (seed > 100m) seed = 100m;
                    box.Value = seed;
                    box.Location = new Point(x + 100, y);
                    box.Size = new Size(120, 23);
                    dlg.Controls.Add(box);
                    boxes[i] = box;
                }

                var hint = new Label();
                hint.Text = _lang.T("vr.hint");
                hint.Location = new Point(16, 238);
                hint.Size = new Size(536, 96);
                hint.ForeColor = Color.Gray;
                dlg.Controls.Add(hint);

                var ok = new Button();
                ok.Text = _lang.T("dialog.ok");
                ok.DialogResult = DialogResult.OK;
                ok.Location = new Point(354, 356);
                ok.Size = new Size(84, 28);
                dlg.Controls.Add(ok);

                var cancel = new Button();
                cancel.Text = _lang.T("dialog.cancel");
                cancel.DialogResult = DialogResult.Cancel;
                cancel.Location = new Point(446, 356);
                cancel.Size = new Size(84, 28);
                dlg.Controls.Add(cancel);

                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;

                while (true)
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return false;

                    string name = cmbName.Text.Trim();
                    if (name.Length == 0)
                    {
                        MessageBox.Show(this, _lang.T("vr.needName"), _lang.T("dialog.warn"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        continue;
                    }

                    var values = new double[9];
                    for (int i = 0; i < 9; i++)
                    {
                        double v = (double)boxes[i].Value;
                        values[i] = v > 0.0 ? v : 0.0;
                    }

                    rule.Name = name;
                    rule.Values = values;
                    return true;
                }
            }
        }
    }
}
