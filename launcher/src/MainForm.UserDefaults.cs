// MainForm.UserDefaults.cs - 出厂 / 自定义设置
//
// 配置文件放在 exe 旁边：
//   出厂设置.ini    随包分发，永远不动
//   自定义设置.ini  点「将所有设置保存为默认设置」时生成
//
// 启动时：有自定义 ini 就读它，没有就读出厂 ini，两者都写进游戏的 config.json。
// 「清空玩家设置 改成出厂设置」= 删掉自定义 ini，再拿出厂 ini 覆盖回去。

using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {

        /// <summary>游戏里 offhangar2 的 config.json。</summary>
        string GameConfigPath
        {
            get
            {
                if (_game == null || !_game.IsUsable) return null;
                try
                {
                    return Path.Combine(Path.Combine(Path.Combine(Path.Combine(
                        _game.Root, "res_mods"), "2.3.1.2"), "scripts"),
                        Path.Combine(Path.Combine(Path.Combine("client", "gui"), "mods"),
                            Path.Combine("offhangar2", "config.json")));
                }
                catch { return null; }
            }
        }

        string AppDir
        {
            get
            {
                try
                {
                    string dir = Path.GetDirectoryName(Application.ExecutablePath);
                    if (string.IsNullOrEmpty(dir)) dir = AppDomain.CurrentDomain.BaseDirectory;
                    return dir;
                }
                catch { return null; }
            }
        }

        /// <summary>随包分发的出厂设置。</summary>
        string FactoryIniPath
        {
            get
            {
                string dir = AppDir;
                return string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "出厂设置.ini");
            }
        }

        /// <summary>玩家自己保存的默认设置。</summary>
        string CustomIniPath
        {
            get
            {
                string dir = AppDir;
                return string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "自定义设置.ini");
            }
        }

        /// <summary>旧版本留在 AppData 里的自定义设置（兼容用）。</summary>
        string LegacyDefaultsPath
        {
            get
            {
                try
                {
                    string dir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "OH2Launcher");
                    return Path.Combine(dir, "user_defaults.json");
                }
                catch { return null; }
            }
        }

        void OnSaveAsDefaults()
        {
            string src = GameConfigPath;
            string dst = CustomIniPath;
            if (string.IsNullOrEmpty(src) || !File.Exists(src))
            {
                MessageBox.Show(this, _lang.T("defaults.noConfig"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrEmpty(dst))
            {
                MessageBox.Show(this, _lang.T("defaults.noPath"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                File.Copy(src, dst, true);
                _statusLabel.Text = _lang.T("defaults.savedStatus");
                MessageBox.Show(this, _lang.T("defaults.savedMsg", dst), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OnResetToOriginals()
        {
            string custom = CustomIniPath;
            string factory = FactoryIniPath;
            string target = GameConfigPath;

            bool hasCustom = !string.IsNullOrEmpty(custom) && File.Exists(custom);
            if (!hasCustom)
            {
                MessageBox.Show(this, _lang.T("defaults.none"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this, _lang.T("defaults.confirm"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            try
            {
                File.Delete(custom);

                // 拿出厂设置覆盖回游戏
                if (!string.IsNullOrEmpty(factory) && File.Exists(factory) &&
                    !string.IsNullOrEmpty(target))
                {
                    ApplyIniToConfig(factory, target);
                }

                _statusLabel.Text = _lang.T("defaults.cleared");
                MessageBox.Show(this, _lang.T("defaults.clearedMsg"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (_game != null && _game.IsUsable) SetGame(_game.Root);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>启动时把当前生效的设置写进游戏 config.json。</summary>
        void ApplyUserDefaults()
        {
            string target = GameConfigPath;
            if (string.IsNullOrEmpty(target)) return;

            string custom = CustomIniPath;
            string factory = FactoryIniPath;

            try
            {
                if (!string.IsNullOrEmpty(custom) && File.Exists(custom))
                {
                    ApplyIniToConfig(custom, target);
                    return;
                }
                if (!string.IsNullOrEmpty(factory) && File.Exists(factory))
                {
                    ApplyIniToConfig(factory, target);
                    return;
                }
                string legacy = LegacyDefaultsPath;
                if (!string.IsNullOrEmpty(legacy) && File.Exists(legacy))
                {
                    File.Copy(legacy, target, true);
                }
            }
            catch { }
        }

        /// <summary>把 ini 内容写进 config.json。</summary>
        void ApplyIniToConfig(string iniPath, string configPath)
        {
            string iniText = File.ReadAllText(iniPath, Encoding.UTF8).Trim();

            // ini 里存的是 JSON（用 .ini 扩展名方便玩家认），整体覆盖即可
            if (iniText.StartsWith("{"))
            {
                File.Copy(iniPath, configPath, true);
                return;
            }

            // 兜底：逐行 key=value 合并
            var lines = File.ReadAllLines(iniPath, Encoding.UTF8);
            var map = new System.Collections.Generic.Dictionary<string, string>();
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            if (map.Count == 0) return;

            string json = File.ReadAllText(configPath, Encoding.UTF8);
            foreach (var kv in map)
            {
                string quoted = "\"" + kv.Key + "\"";
                int idx = json.IndexOf(quoted);
                if (idx < 0) continue;
                int colon = json.IndexOf(':', idx + quoted.Length);
                if (colon < 0) continue;
                int end = colon + 1;
                bool inString = false;
                while (end < json.Length)
                {
                    char ch = json[end];
                    if (ch == '"') inString = !inString;
                    else if (!inString && (ch == ',' || ch == '}' || ch == '\n')) break;
                    end++;
                }
                json = json.Substring(0, colon + 1) + " " + kv.Value + json.Substring(end);
            }
            File.WriteAllText(configPath, json, new UTF8Encoding(false));
        }
    }
}
