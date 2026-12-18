// MainForm.PlayerData.Edit.cs - 钱包改值
//
// 启动器不直接改 account.dat。那是 Python pickle，里面有对游戏模块的引用，
// 从外部重写它极容易把存档写坏（参考 Wot Save Editor 是自带 pickle 实现的
// 独立程序，我们没那个条件）。
//
// 做法：把新数值写进 oh2_player_data_override.json，游戏启动时由 mod 读它、
// 应用到 account、调 account.save()，然后删掉 override。存档始终由游戏自己写。

using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {

        /// <summary>等待游戏套用的数值文件。</summary>
        string OverridePath
        {
            get
            {
                string root = null;
                if (_game != null && _game.IsUsable) root = _game.Root;
                if (string.IsNullOrEmpty(root) && !string.IsNullOrEmpty(_settings.GamePath))
                    root = _settings.GamePath;
                if (string.IsNullOrEmpty(root)) return null;
                return Path.Combine(root, "oh2_player_data_override.json");
            }
        }

        TextBox _txtCredits, _txtGold, _txtBonds, _txtFreeXP;

        TextBox AddWalletBox(Control parent, int x, int y, int width)
        {
            var box = new TextBox();
            box.Location = new Point(x, y);
            box.Size = new Size(width, 23);
            box.TextAlign = HorizontalAlignment.Right;
            box.Text = _lang.T("wallet.unknown");
            box.ForeColor = Color.FromArgb(30, 36, 46);
            parent.Controls.Add(box);
            return box;
        }

        static bool TryParseAmount(string text, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            text = text.Replace(",", "").Replace(" ", "").Trim();
            if (text.Length == 0) return false;
            return long.TryParse(text, out value);
        }

        /// <summary>把界面上的数值写进 override 文件。</summary>
        void OnSaveWallet()
        {
            string path = OverridePath;
            if (string.IsNullOrEmpty(path))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string[] names = new string[]
            {
                _lang.T("wallet.credits"), _lang.T("wallet.gold"),
                _lang.T("wallet.bonds"), _lang.T("wallet.freexp")
            };
            TextBox[] boxes = new TextBox[] { _txtCredits, _txtGold, _txtBonds, _txtFreeXP };
            string[] keys = new string[] { "credits", "gold", "bonds", "freeXP" };

            long[] values = new long[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
            {
                if (boxes[i] == null) return;
                if (!TryParseAmount(boxes[i].Text, out values[i]))
                {
                    MessageBox.Show(this, _lang.T("wallet.badNumber", names[i]),
                        _lang.T("dialog.warn"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    boxes[i].Focus();
                    boxes[i].SelectAll();
                    return;
                }
                if (values[i] < 0)
                {
                    MessageBox.Show(this, _lang.T("wallet.badNumber", names[i]),
                        _lang.T("dialog.warn"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("{");
                for (int i = 0; i < keys.Length; i++)
                {
                    sb.Append("  \"").Append(keys[i]).Append("\": ").Append(values[i]);
                    sb.AppendLine(i == keys.Length - 1 ? "" : ",");
                }

                sb.AppendLine("}");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                _statusLabel.Text = _lang.T("wallet.staged");
                MessageBox.Show(this, _lang.T("wallet.saved", path), _lang.T("dialog.info"),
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
