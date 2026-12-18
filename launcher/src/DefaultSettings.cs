using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        /// <summary>
        /// 固定默认值层：每次启动都用 默认设置.ini 覆盖这些键。
        /// 玩家本次启动内可以改、可以保存；关掉启动器后下次打开会恢复这里的默认值。
        /// </summary>
        void ApplyDefaultsIni()
        {
            if (_config == null || _config.Data == null) return;
            string path = Path.Combine(Application.StartupPath, "默认设置.ini");
            if (!File.Exists(path)) return;
            int applied = 0;
            try
            {
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = (raw ?? "").Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    if (line.StartsWith("[")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (key.Length == 0) continue;

                    bool b;
                    int i;
                    double d;
                    object parsed;
                    if (bool.TryParse(value, out b)) parsed = b;
                    else if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out i))
                        parsed = i;
                    else if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                        parsed = new JsonNumber(d, value.IndexOf('.') >= 0);
                    else if (value.StartsWith("[") || value.StartsWith("{"))
                    {
                        try { parsed = Json.Parse(value); }
                        catch { parsed = value; }
                    }
                    else parsed = value;

                    object old;
                    bool same = false;
                    if (_config.Data.TryGetValue(key, out old) && old != null)
                    {
                        if (old is IList<object> || parsed is IList<object>)
                            same = false;
                        else if (old is JsonNumber && parsed is JsonNumber)
                            same = Math.Abs(((JsonNumber)old).Value - ((JsonNumber)parsed).Value) < 1e-9;
                        else if (old is bool && parsed is bool)
                            same = (bool)old == (bool)parsed;
                        else
                            same = old.ToString() == parsed.ToString();
                    }
                    if (same) continue;
                    _config.Set(key, parsed);
                    applied++;
                }
                if (applied > 0)
                {
                    string err;
                    _config.Save(out err);
                }
            }
            catch { }
        }
    }
}
