// MainForm.OfflineReward.cs - 离线打零工金币
//
// 成员来信时把金币数写成清单，游戏内 mod 登录后入账。

using System;
using System.Drawing;
using System.IO;
using System.Text;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        /// <summary>把待入账金币写进 mods/configs/oh2_gold_grant.json。</summary>
        void WriteGoldGrant(long gold)
        {
            try
            {
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) return;
                if (gold <= 0) return;

                string dir = Path.Combine(Path.Combine(root, "mods"), "configs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "oh2_gold_grant.json");
                File.WriteAllText(path,
                    "{\"gold\":" + gold + "}",
                    new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
