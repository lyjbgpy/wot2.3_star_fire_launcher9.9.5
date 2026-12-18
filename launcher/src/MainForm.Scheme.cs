// MainForm.Scheme.cs - 设置方案（预设 / 玩家自定义）
//
// 方案就是一份 config.json 的快照，存在 exe 旁边的「设置方案」目录里：
//   出厂设置.ini        只读，不可改
//   预设_全火炮.ini 等   只读，内置的几种玩法
//   我的方案.ini        玩家另存的，可改可删可改名
//
// 切换方案 = 把选中的 ini 覆盖到游戏的 config.json，再重载界面。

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
        ComboBox _cmbScheme;
        Button _btnSchemeApply, _btnSchemeNew, _btnSchemeSaveAs, _btnSchemeRename, _btnSchemeDelete;
        Label _lblSchemeHint;

        /// <summary>方案目录：exe\设置方案</summary>
        string SchemeDir
        {
            get
            {
                string dir = AppDir;
                if (string.IsNullOrEmpty(dir)) return null;
                string p = Path.Combine(dir, "设置方案");
                try { if (!Directory.Exists(p)) Directory.CreateDirectory(p); }
                catch { return null; }
                return p;
            }
        }

        /// <summary>内置方案（不可改、不可删）。</summary>
        static bool IsBuiltinScheme(string name)
        {
            return name == "出厂设置" || name.StartsWith("预设_");
        }

        /// <summary>列出所有方案名（按：出厂 → 预设 → 玩家）。</summary>
        List<string> ListSchemes()
        {
            var result = new List<string>();
            string dir = SchemeDir;
            if (string.IsNullOrEmpty(dir)) return result;

            var builtin = new List<string>();
            var custom = new List<string>();
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.ini"))
                {
                    string n = Path.GetFileNameWithoutExtension(f);
                    if (IsBuiltinScheme(n)) builtin.Add(n);
                    else custom.Add(n);
                }
            }
            catch { }

            builtin.Sort(delegate(string a, string b)
            {
                if (a == "出厂设置") return -1;
                if (b == "出厂设置") return 1;
                return string.Compare(a, b, StringComparison.Ordinal);
            });
            custom.Sort(StringComparer.Ordinal);

            result.AddRange(builtin);
            result.AddRange(custom);
            return result;
        }

        void RefreshSchemeList()
        {
            if (_cmbScheme == null) return;
            string keep = Convert.ToString(_cmbScheme.SelectedItem);

            var names = ListSchemes();
            _cmbScheme.BeginUpdate();
            try
            {
                _cmbScheme.Items.Clear();
                foreach (string n in names) _cmbScheme.Items.Add(n);
            }
            finally { _cmbScheme.EndUpdate(); }

            if (!string.IsNullOrEmpty(keep) && _cmbScheme.Items.Contains(keep))
                _cmbScheme.SelectedItem = keep;
            else if (_cmbScheme.Items.Count > 0)
                _cmbScheme.SelectedIndex = 0;

            UpdateSchemeButtons();
        }

        void UpdateSchemeButtons()
        {
            string sel = _cmbScheme == null ? null : Convert.ToString(_cmbScheme.SelectedItem);
            bool builtin = string.IsNullOrEmpty(sel) || IsBuiltinScheme(sel);

            if (_btnSchemeRename != null) _btnSchemeRename.Enabled = !builtin;
            if (_btnSchemeDelete != null) _btnSchemeDelete.Enabled = !builtin;

            if (_lblSchemeHint != null)
            {
                if (string.IsNullOrEmpty(sel)) _lblSchemeHint.Text = "";
                else if (sel == "出厂设置") _lblSchemeHint.Text = _lang.T("scheme.builtinFactory");
                else if (IsBuiltinScheme(sel)) _lblSchemeHint.Text = _lang.T("scheme.builtinPreset");
                else _lblSchemeHint.Text = _lang.T("scheme.custom");
            }
        }

        /// <summary>以出厂设置为起点新建一个方案（不是复制当前设置，那是"另存为"）。</summary>
        void CreateScheme()
        {
            string dir = SchemeDir;
            if (string.IsNullOrEmpty(dir)) return;

            string factory = Path.Combine(dir, "出厂设置.ini");
            if (!File.Exists(factory))
            {
                MessageBox.Show(this, _lang.T("scheme.missing", factory), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string name = PromptForName(_lang.T("scheme.createTitle"), _lang.T("scheme.createPrompt"), "");
            if (string.IsNullOrEmpty(name)) return;
            name = SanitizeSchemeName(name);
            if (name.Length == 0) return;
            if (IsBuiltinScheme(name))
            {
                MessageBox.Show(this, _lang.T("scheme.reserved"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string dst = Path.Combine(dir, name + ".ini");
            if (File.Exists(dst))
            {
                if (MessageBox.Show(this, _lang.T("scheme.overwrite", name), _lang.T("dialog.warn"),
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            }

            try
            {
                File.Copy(factory, dst, true);
                RefreshSchemeList();
                _cmbScheme.SelectedItem = name;
                LogLine("新增方案：" + name + "（内容取自出厂设置）");
                _statusLabel.Text = _lang.T("scheme.created", name);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>应用选中方案到游戏 config.json。</summary>


        void ApplySelectedScheme()
        {
            string sel = _cmbScheme == null ? null : Convert.ToString(_cmbScheme.SelectedItem);
            if (string.IsNullOrEmpty(sel)) return;

            string dir = SchemeDir;
            string target = GameConfigPath;
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(target))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string src = Path.Combine(dir, sel + ".ini");
            if (!File.Exists(src))
            {
                MessageBox.Show(this, _lang.T("scheme.missing", src), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                File.Copy(src, target, true);
                _statusLabel.Text = _lang.T("scheme.applied", sel);
                LogLine("应用方案：" + sel);
                if (_game != null && _game.IsUsable) SetGame(_game.Root);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>把当前 config 另存为新方案。</summary>
        void SaveSchemeAs()
        {
            string dir = SchemeDir;
            string src = GameConfigPath;
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(src) || !File.Exists(src))
            {
                MessageBox.Show(this, _lang.T("defaults.noConfig"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string name = PromptForName(_lang.T("scheme.newTitle"), _lang.T("scheme.newPrompt"), "");
            if (string.IsNullOrEmpty(name)) return;
            name = SanitizeSchemeName(name);
            if (name.Length == 0) return;
            if (IsBuiltinScheme(name) || name == "出厂设置")
            {
                MessageBox.Show(this, _lang.T("scheme.reserved"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string dst = Path.Combine(dir, name + ".ini");
            if (File.Exists(dst))
            {
                if (MessageBox.Show(this, _lang.T("scheme.overwrite", name), _lang.T("dialog.warn"),
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            }

            try
            {
                File.Copy(src, dst, true);
                RefreshSchemeList();
                _cmbScheme.SelectedItem = name;
                _statusLabel.Text = _lang.T("scheme.savedAs", name);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>保存到当前选中的玩家方案（内置方案不允许）。</summary>
        void SaveSchemeCurrent()
        {
            string sel = _cmbScheme == null ? null : Convert.ToString(_cmbScheme.SelectedItem);
            if (string.IsNullOrEmpty(sel) || IsBuiltinScheme(sel))
            {
                SaveSchemeAs();
                return;
            }

            string dir = SchemeDir;
            string src = GameConfigPath;
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(src) || !File.Exists(src)) return;

            try
            {
                File.Copy(src, Path.Combine(dir, sel + ".ini"), true);
                _statusLabel.Text = _lang.T("scheme.savedTo", sel);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void RenameScheme()
        {
            string sel = _cmbScheme == null ? null : Convert.ToString(_cmbScheme.SelectedItem);
            if (string.IsNullOrEmpty(sel) || IsBuiltinScheme(sel)) return;

            string name = PromptForName(_lang.T("scheme.renameTitle"), _lang.T("scheme.renamePrompt"), sel);
            if (string.IsNullOrEmpty(name)) return;
            name = SanitizeSchemeName(name);
            if (name.Length == 0 || name == sel) return;
            if (IsBuiltinScheme(name) || name == "出厂设置")
            {
                MessageBox.Show(this, _lang.T("scheme.reserved"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string dir = SchemeDir;
            try
            {
                string src = Path.Combine(dir, sel + ".ini");
                string dst = Path.Combine(dir, name + ".ini");
                if (File.Exists(dst))
                {
                    MessageBox.Show(this, _lang.T("scheme.exists", name), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                File.Move(src, dst);
                RefreshSchemeList();
                _cmbScheme.SelectedItem = name;
                _statusLabel.Text = _lang.T("scheme.renamed", sel, name);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void DeleteScheme()
        {
            string sel = _cmbScheme == null ? null : Convert.ToString(_cmbScheme.SelectedItem);
            if (string.IsNullOrEmpty(sel) || IsBuiltinScheme(sel)) return;

            if (MessageBox.Show(this, _lang.T("scheme.deleteConfirm", sel), _lang.T("dialog.warn"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            string dir = SchemeDir;
            try
            {
                File.Delete(Path.Combine(dir, sel + ".ini"));
                RefreshSchemeList();
                _statusLabel.Text = _lang.T("scheme.deleted", sel);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static string SanitizeSchemeName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var bad = new char[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
            string s = raw.Trim();
            foreach (char c in bad) s = s.Replace(c, '_');
            if (s.Length > 60) s = s.Substring(0, 60);
            return s;
        }

        /// <summary>简易输入框（WinForms 没有内置的 InputBox）。</summary>
        string PromptForName(string title, string prompt, string initial)
        {
            using (var dlg = new Form())
            {
                dlg.Text = title;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(400, 132);

                var lbl = new Label();
                lbl.Text = prompt;
                lbl.Location = new Point(14, 14);
                lbl.Size = new Size(372, 20);
                dlg.Controls.Add(lbl);

                var txt = new TextBox();
                txt.Text = initial ?? "";
                txt.Location = new Point(14, 40);
                txt.Size = new Size(372, 23);
                dlg.Controls.Add(txt);

                var ok = new Button();
                ok.Text = _lang.T("dialog.ok");
                ok.DialogResult = DialogResult.OK;
                ok.Location = new Point(210, 78);
                ok.Size = new Size(84, 28);
                dlg.Controls.Add(ok);

                var cancel = new Button();
                cancel.Text = _lang.T("dialog.cancel");
                cancel.DialogResult = DialogResult.Cancel;
                cancel.Location = new Point(302, 78);
                cancel.Size = new Size(84, 28);
                dlg.Controls.Add(cancel);

                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;

                return dlg.ShowDialog(this) == DialogResult.OK ? txt.Text.Trim() : null;
            }
        }
    }
}
