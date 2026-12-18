// ConfigFile.cs - config.json 的读写
//
// 设计原则：只改启动器负责的那几个键，其余内容（包括 _comment_* 说明）
// 一个字节都不动。这样即使用户手改过 config.json，启动器也不会破坏它。

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Oh2Launcher
{
    public class ConfigFile
    {
        /// <summary>完整内容，保持原有键与顺序</summary>
        public Dictionary<string, object> Data;

        public string Path;
        public bool Loaded;
        public string LastError = "";

        /// <summary>原文件是否用 "值, " 这种逗号后带空格的风格</summary>
        public bool TrailingSpaceStyle;
        /// <summary>原文件用哪种换行符</summary>
        public string Newline = "\r\n";

        // 启动器负责写的键
        public const string KEY_NICKNAME = "NICKNAME";
        public const string KEY_COUNTDOWN = "BATTLE_COUNTDOWN_SECONDS";
        public const string KEY_TEAM1 = "BOTS_TEAM1_COUNT";
        public const string KEY_TEAM2 = "BOTS_TEAM2_COUNT";
        public const string KEY_CAPTURE_RATE = "AI_FIX_CAPTURE_RATE";
        public const string KEY_RELOAD_SCALE = "AI_FIX_RELOAD_SCALE";
        public const string KEY_RELOAD_SCOPE = "AI_FIX_RELOAD_SCOPE";
        public const string KEY_AI_FIX = "AI_FIX_ENABLED";
        public const string KEY_STALL_WINDOW = "AI_FIX_WINDOW";
        public const string KEY_RELOCATE = "AI_FIX_RELOCATE";
        public const string KEY_RELOCATE_SECONDS = "AI_FIX_RELOCATE_SECONDS";

        public ConfigFile(string path)
        {
            Path = path;
        }

        public bool Load()
        {
            Loaded = false;
            LastError = "";
            try
            {
                if (!File.Exists(Path))
                {
                    LastError = "config.json 不存在";
                    return false;
                }
                // config.json 是 UTF-8（无 BOM），但用检测的方式读更稳
                string text = ReadAllTextAuto(Path);

                // 记住原文件的书写风格，写回时照着来，
                // 避免整份文件在 diff 里都显示成"已修改"：
                //   Newline            原文件用 LF 还是 CRLF
                //   TrailingSpaceStyle 成员之间是 ", " 还是 ","
                int crlf = CountOccurrences(text, "\r\n");
                int lf = CountOccurrences(text, "\n");
                Newline = (crlf * 2 >= lf) ? "\r\n" : "\n";

                int withSpace = CountOccurrences(text, ", " + Newline);
                int withoutSpace = CountOccurrences(text, "," + Newline);
                TrailingSpaceStyle = withSpace > withoutSpace;

                var parsed = Json.Parse(text) as Dictionary<string, object>;
                if (parsed == null)
                {
                    LastError = "config.json 顶层不是对象";
                    return false;
                }
                Data = parsed;
                Loaded = true;
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return false;
            }
        }

        /// <summary>保存。先备份原文件，再写新文件（先写临时文件再替换，避免写坏）</summary>
        public bool Save(out string error)
        {
            error = "";
            if (Data == null) { error = "没有可保存的内容"; return false; }
            try
            {
                string folder = System.IO.Path.GetDirectoryName(Path);
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                if (File.Exists(Path))
                {
                    string bak = Path + ".launcher_backup";
                    File.Copy(Path, bak, true);
                }

                string text = Json.Write(Data, TrailingSpaceStyle, Newline);
                // 无 BOM 的 UTF-8：Python 2 读起来最稳
                var utf8 = new UTF8Encoding(false);
                string tmp = Path + ".tmp";
                File.WriteAllText(tmp, text, utf8);
                string replaceBak = Path + ".launcher_backup";
                IOException last = null;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    try
                    {
                        if (File.Exists(Path)) File.Replace(tmp, Path, replaceBak, true);
                        else File.Move(tmp, Path);
                        last = null;
                        break;
                    }
                    catch (IOException ex)
                    {
                        last = ex;
                        System.Threading.Thread.Sleep(250);
                    }
                }
                if (last != null)
                {
                    // 某些移动盘/杀毒软件不支持 File.Replace，退回覆盖复制
                    File.Copy(tmp, Path, true);
                    try { File.Delete(tmp); } catch { }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ------------------------------------------------------------------
        // 取值：类型不对时用默认值，不让界面崩
        // ------------------------------------------------------------------
        public double GetNumber(string key, double fallback)
        {
            if (Data == null || !Data.ContainsKey(key)) return fallback;
            return ToNumber(Data[key], fallback);
        }

        public string GetString(string key, string fallback)
        {
            if (Data == null || !Data.ContainsKey(key)) return fallback;
            var v = Data[key];
            return v == null ? fallback : Convert.ToString(v);
        }

        public bool GetBool(string key, bool fallback)
        {
            if (Data == null || !Data.ContainsKey(key)) return fallback;
            var v = Data[key];
            if (v is bool) return (bool)v;
            if (v is double) return Math.Abs((double)v) > 0.0001;
            if (v is string)
            {
                string s = ((string)v).Trim().ToLowerInvariant();
                if (s == "true" || s == "1" || s == "yes") return true;
                if (s == "false" || s == "0" || s == "no") return false;
            }
            return fallback;
        }

        /// <summary>取原始值（数组、对象都原样返回）。</summary>
        public object Get(string key)
        {
            if (Data == null) return null;
            object value;
            return Data.TryGetValue(key, out value) ? value : null;
        }

        public void Set(string key, object value)
        {
            if (Data == null) return;
            Data[key] = value;
        }

        public static double ToNumber(object v, double fallback)
        {
            if (v == null) return fallback;
            if (v is JsonNumber) return ((JsonNumber)v).Value;
            if (v is double) return (double)v;
            if (v is int) return (int)v;
            if (v is long) return (long)v;
            if (v is bool) return ((bool)v) ? 1 : 0;
            if (v is string)
            {
                double d;
                if (double.TryParse((string)v, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out d)) return d;
            }
            return fallback;
        }

        static int CountOccurrences(string haystack, string needle)
        {
            int count = 0, index = 0;
            while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += needle.Length;
            }
            return count;
        }

        /// <summary>读文本：优先 UTF-8，若开头是 UTF-16 BOM 则按 UTF-16</summary>
        public static string ReadAllTextAuto(string path)
        {
            byte[] head = new byte[2];
            using (var fs = File.OpenRead(path))
            {
                int n = fs.Read(head, 0, 2);
                if (n < 2) return File.ReadAllText(path);
            }
            if (head[0] == 0xFF && head[1] == 0xFE)
                return File.ReadAllText(path, Encoding.Unicode);
            if (head[0] == 0xFE && head[1] == 0xFF)
                return File.ReadAllText(path, Encoding.BigEndianUnicode);
            return File.ReadAllText(path, new UTF8Encoding(false));
        }
    }
}

