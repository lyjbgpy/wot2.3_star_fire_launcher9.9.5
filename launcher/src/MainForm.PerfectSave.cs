// MainForm.PerfectSave.cs - 一键制作全解锁完美存档
//
// 不直接改 account.dat：先备份存档，再写一份请求清单，
// 由「功能_完美存档」mod 在下次登录时把车辆/金币/研发补齐并保存。

using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        void CreatePerfectSave()
        {
            if (_config == null || !_config.Loaded || _game == null || !_game.IsUsable)
            {
                MessageBox.Show(this, _lang.T("status.modNotInstalled"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(this, _lang.T("perfect.confirm"), _lang.T("perfect.title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            string root = _game.Root;

            // 1) 先备份当前存档
            string backup = null;
            try
            {
                string saveDir = SaveRootDir;
                if (Directory.Exists(saveDir))
                {
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_完美存档前";
                    backup = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups"), stamp);
                    string target = Path.Combine(backup, "offhangar2");
                    Directory.CreateDirectory(target);
                    CopyTree(saveDir, target, 5000);
                    File.WriteAllText(Path.Combine(backup, "还原说明.txt"),
                        "制作完美存档之前的自动备份。\r\n\r\n" +
                        "要还原：把本目录 offhangar2 里的文件复制回\r\n" +
                        "%APPDATA%\\Wargaming.net\\WorldOfTanks\\offhangar2\\ 覆盖即可。\r\n",
                        new UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                if (MessageBox.Show(this, _lang.T("perfect.backupFailed", ex.Message), _lang.T("dialog.warn"),
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                    return;
            }

            // 2) 写请求清单
            try
            {
                string dir = Path.Combine(Path.Combine(root, "mods"), "configs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "oh2_perfect_save.json");
                File.WriteAllText(path,
                    "{\"vehicles\":true,\"credits\":200000000,\"gold\":100000," +
                    "\"freeXP\":1000000,\"limit\":0}",
                    new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 3) 全研发：OH2 的 ACCOUNT_UNLOCK_ALL
            try
            {
                _config.Set("ACCOUNT_UNLOCK_ALL", true);
                string err;
                _config.Save(out err);
            }
            catch { }

            ShowToast(_lang.T("perfect.title"), _lang.T("perfect.queued"), Color.FromArgb(70, 160, 90));
            LogLine("完美存档：已排队（备份" + (backup == null ? "失败" : "完成") + "）");
        }
    }
}
