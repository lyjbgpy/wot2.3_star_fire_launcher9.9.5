// MainForm.ModMeta.cs - mod 说明/作者/图片（外置，不写死在程序里）
//
// 说明文件：exe 旁边的 mod说明.txt（或 modrepo\mod说明.txt），UTF-8，一行一条：
//
//   文件名（或名称关键字）, 作者, 说明
//   鱼叉瞄准, 佚名, 这个mod可以改变瞄准的UI
//   修复_中国乘员语音, [YK], 补齐 2.3 中国系乘员的缺失语音
//
// 也可以只写两段：名称, 说明        （作者留空）
// # 开头的行是注释。
//
// 图片：modrepo\<同名>.png（或 .jpg），有就显示在列表左侧，没有就不显示。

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
        class ModMeta
        {
            public string Author = "";
            public string Desc = "";
        }

        static Dictionary<string, ModMeta> _modMeta;

        static string[] MetaFileCandidates()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            return new string[]
            {
                Path.Combine(baseDir, "mod说明.txt"),
                Path.Combine(Path.Combine(baseDir, "modrepo"), "mod说明.txt"),
            };
        }

        static Dictionary<string, ModMeta> LoadModMeta()
        {
            var map = new Dictionary<string, ModMeta>(StringComparer.OrdinalIgnoreCase);

            foreach (string file in MetaFileCandidates())
            {
                try
                {
                    if (!File.Exists(file)) continue;
                    foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;

                        string[] parts = line.Split(new char[] { ',', '，' }, 3);
                        if (parts.Length < 2) continue;

                        string key = parts[0].Trim();
                        string author = "";
                        string desc;
                        if (parts.Length == 3)
                        {
                            author = parts[1].Trim();
                            desc = parts[2].Trim();
                        }
                        else
                        {
                            desc = parts[1].Trim();
                        }
                        if (key.Length == 0) continue;

                        var meta = new ModMeta();
                        meta.Author = author;
                        meta.Desc = desc;
                        map[key] = meta;

                        // 带不带 .wotmod 都能匹配
                        string noExt = Path.GetFileNameWithoutExtension(key);
                        if (!string.IsNullOrEmpty(noExt) && !map.ContainsKey(noExt))
                            map[noExt] = meta;
                    }
                }
                catch { }
            }
            return map;
        }

        static ModMeta FindModMeta(string fileName)
        {
            if (_modMeta == null) _modMeta = LoadModMeta();
            if (_modMeta.Count == 0 || string.IsNullOrEmpty(fileName)) return null;

            ModMeta meta;
            if (_modMeta.TryGetValue(fileName, out meta)) return meta;

            string noExt = Path.GetFileNameWithoutExtension(fileName);
            if (_modMeta.TryGetValue(noExt, out meta)) return meta;

            // 关键字匹配：说明文件里写「鱼叉瞄准」，实际文件名是「美化_准星_鱼叉.wotmod」
            foreach (var pair in _modMeta)
            {
                if (pair.Key.Length < 2) continue;
                if (fileName.IndexOf(pair.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return pair.Value;
            }
            return null;
        }

        /// <summary>modrepo 里同名的 .png / .jpg 当作列表配图。</summary>
        static string FindModImage(string fileName)
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string dirs0 = Path.Combine(baseDir, "modrepo");
                string[] dirs = new string[] { dirs0, baseDir };
                string noExt = Path.GetFileNameWithoutExtension(fileName);

                foreach (string dir in dirs)
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (string ext in new string[] { ".png", ".jpg", ".jpeg" })
                    {
                        string candidate = Path.Combine(dir, noExt + ext);
                        if (File.Exists(candidate)) return candidate;
                    }
                }
            }
            catch { }
            return null;
        }
    }
}
