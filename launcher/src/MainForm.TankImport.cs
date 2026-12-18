// MainForm.TankImport.cs - 从游戏导出完整车型表，补进坦克图鉴
//
// 游戏里 items.vehicles.g_list 有 1300+ 车型，而 tankdb\tanks.json 只有 565 台。
// 我们的 mod（aifix_stats）支持一个请求文件：
//   写 oh2_vehicle_export.req  ->  游戏导出 oh2_vehicle_list.json
// 这里把导出的数据转换成图鉴格式，存成 tankdb\tanks_extra.json，
// EnsureTanksLoaded 会把它一起读进来。

using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        const string VehicleExportReq = "oh2_vehicle_export.req";
        const string VehicleExportOut = "oh2_vehicle_list.json";

        Button _btnTankImport;
        CheckBox _ckOnlyImported, _ckOnlyUnplayed;

        Button BuildTankImportButton(Control card, int x, int y, int width)
        {
            _btnTankImport = new Button();
            _btnTankImport.Location = new Point(x, y);
            _btnTankImport.Size = new Size(width, 24);
            _btnTankImport.Text = _lang.T("tankbook.importAll");
            _btnTankImport.Click += delegate { ImportGameVehicles(); };
            card.Controls.Add(_btnTankImport);

            _ckOnlyImported = new CheckBox();
            _ckOnlyImported.Location = new Point(x, y + 30);
            _ckOnlyImported.Size = new Size(width, 20);
            _ckOnlyImported.Text = _lang.T("tankbook.onlyImported");
            _ckOnlyImported.CheckedChanged += delegate { FillTankList(); };
            card.Controls.Add(_ckOnlyImported);

            _ckOnlyUnplayed = new CheckBox();
            _ckOnlyUnplayed.Location = new Point(x, y + 54);
            _ckOnlyUnplayed.Size = new Size(width, 20);
            _ckOnlyUnplayed.Text = _lang.T("tankbook.onlyUnplayed");
            _ckOnlyUnplayed.CheckedChanged += delegate { FillTankList(); };
            card.Controls.Add(_ckOnlyUnplayed);
            return _btnTankImport;
        }

        static string NationZh(string nation)
        {
            switch ((nation ?? "").ToLowerInvariant())
            {
                case "ussr": return "苏联";
                case "germany": return "德国";
                case "usa": return "美国";
                case "china": return "中国";
                case "france": return "法国";
                case "uk": return "英国";
                case "japan": return "日本";
                case "czech": return "捷克斯洛伐克";
                case "sweden": return "瑞典";
                case "poland": return "波兰";
                case "italy": return "意大利";
                default: return nation ?? "";
            }
        }

        static string ClassZh(string classTag, string[] tags)
        {
            string c = (classTag ?? "").ToLowerInvariant();
            if (c.Contains("light")) return "轻型坦克";
            if (c.Contains("medium")) return "中型坦克";
            if (c.Contains("heavy")) return "重型坦克";

            if (tags != null)
            {
                foreach (string t in tags)
                {
                    string s = (t ?? "").ToLowerInvariant();
                    if (s.Contains("spg")) return "自行火炮";
                    if (s.Contains("at-spg") || s.Contains("atspg")) return "自行反坦克炮";
                }
            }
            return "其他";
        }

        void ImportGameVehicles()
        {
            string root = GameDir;
            if (string.IsNullOrEmpty(root))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string req = Path.Combine(root, VehicleExportReq);
            string outp = Path.Combine(root, VehicleExportOut);

            try
            {
                try { if (File.Exists(outp)) File.Delete(outp); } catch { }
                File.WriteAllText(req, "x", new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                DateTime start = DateTime.Now;
                while (!File.Exists(outp) && (DateTime.Now - start).TotalSeconds < 25)
                    Application.DoEvents();
                System.Threading.Thread.Sleep(150);
                Application.DoEvents();

                if (!File.Exists(outp))
                {
                    MessageBox.Show(this, _lang.T("tankbook.importTimeout"), _lang.T("tankbook.importAll"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // 游戏可能还在写文件：等到能完整解析为止
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    try
                    {
                        var probe = Json.Parse(ReadAllTextShared(outp));
                        if (probe != null) break;
                    }
                    catch { }
                    System.Threading.Thread.Sleep(300);
                    Application.DoEvents();
                }

                int added = WriteTanksExtra(outp);
                _tanks = null;
                EnsureTanksLoaded();
                FillTankList();

                MessageBox.Show(this, _lang.T("tankbook.importDone", added, _tanks.Count), _lang.T("tankbook.importAll"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { Cursor = Cursors.Default; }
        }

        /// <summary>把游戏导出的车型表转成图鉴格式，覆盖 tankdb\tanks_extra.json，返回新增条数。</summary>
        int WriteTanksExtra(string exportPath)
        {
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string tankdb = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb");
            string main = Path.Combine(tankdb, "tanks.json");
            if (File.Exists(main))
            {
                var rows = Json.Parse(File.ReadAllText(main, Encoding.UTF8)) as IEnumerable;
                if (rows != null)
                    foreach (object row in rows)
                    {
                        var d = row as IDictionary<string, object>;
                        if (d == null) continue;
                        known.Add(TBStr(d, "slug"));
                    }
            }

            var parsed = Json.Parse(ReadAllTextShared(exportPath)) as IDictionary<string, object>;
            if (parsed == null) return 0;

            object listObj;
            if (!parsed.TryGetValue("vehicles", out listObj)) return 0;
            var list = listObj as IEnumerable;
            if (list == null) return 0;

            var sb = new StringBuilder();
            sb.Append("[\r\n");
            int n = 0, id = 900000;

            foreach (object row in list)
            {
                var d = row as IDictionary<string, object>;
                if (d == null) continue;

                string typeName = TBStr(d, "typeName");
                string slug = typeName;
                int colon = typeName.IndexOf(':');
                if (colon >= 0) slug = typeName.Substring(colon + 1);
                if (slug.Length == 0 || known.Contains(slug)) continue;

                string nation = NationZh(TBStr(d, "nation"));

                object tagsObj;
                var tags = new List<string>();
                if (d.TryGetValue("tags", out tagsObj))
                {
                    var arr = tagsObj as IEnumerable;
                    if (arr != null)
                        foreach (object o in arr) tags.Add(Convert.ToString(o));
                }

                string type = ClassZh(TBStr(d, "classTag"), tags.ToArray());
                if (type == "其他") continue;

                int tier = TBInt(d, "level");
                if (tier <= 0) continue;

                string name = TBStr(d, "userString");
                if (name.Length == 0) name = slug;

                bool gold = TBStr(d, "premium") == "True" || TBStr(d, "premium") == "true";

                if (n > 0) sb.Append(",\r\n");
                sb.Append("  {\r\n");
                sb.Append("    \"id\": ").Append(id + n).Append(",\r\n");
                sb.Append("    \"name\": ").Append(JsonString(name)).Append(",\r\n");
                sb.Append("    \"short\": ").Append(JsonString(slug)).Append(",\r\n");
                sb.Append("    \"nation\": ").Append(JsonString(nation)).Append(",\r\n");
                sb.Append("    \"type\": ").Append(JsonString(type)).Append(",\r\n");
                sb.Append("    \"slug\": ").Append(JsonString(slug)).Append(",\r\n");
                sb.Append("    \"descr\": ").Append(JsonString(_lang.T("tankbook.fromGame"))).Append(",\r\n");
                sb.Append("    \"tier\": ").Append(tier).Append(",\r\n");
                sb.Append("    \"hp\": ").Append((int)TBNum(d, "health")).Append(",\r\n");
                sb.Append("    \"speed\": ").Append(TBNum(d, "speedForward")).Append(",\r\n");
                sb.Append("    \"speedBack\": ").Append(TBNum(d, "speedBackward")).Append(",\r\n");
                sb.Append("    \"armorFront\": ").Append(TBNum(d, "armorFront")).Append(",\r\n");
                sb.Append("    \"armorSide\": ").Append(TBNum(d, "armorSide")).Append(",\r\n");
                sb.Append("    \"armorBack\": ").Append(TBNum(d, "armorBack")).Append(",\r\n");
                sb.Append("    \"weight\": 0,\r\n");
                sb.Append("    \"price\": ").Append(TBNum(d, "price")).Append(",\r\n");
                bool hasGoldPrice = TBNum(d, "goldPrice") > 0;
                sb.Append("    \"gold\": ").Append((gold || hasGoldPrice) ? "\"True\"" : "\"False\"").Append(",").Append("\r\n");

                object modsObj;
                var mods = new System.Text.StringBuilder();
                if (d.TryGetValue("modules", out modsObj))
                {
                    var md = modsObj as IDictionary<string, object>;
                    if (md != null)
                    {
                        bool firstMode = true;
                        foreach (var kv in md)
                        {
                            var arr = kv.Value as IEnumerable;
                            if (arr == null) continue;
                            var vals = new List<string>();
                            foreach (object o in arr)
                            {
                                string s3 = Convert.ToString(o);
                                if (!string.IsNullOrEmpty(s3)) vals.Add(s3);
                            }
                            if (vals.Count == 0) continue;

                            string key = kv.Key;
                            if (key == "gunDetail" || key == "turretDetail" || key == "chassisDetail" || key == "engineDetail" || key == "radioDetail")
                            {
                                vals.Clear();
                                foreach (object o in arr)
                                {
                                    var gd = o as IDictionary<string, object>;
                                    if (gd == null) continue;
                                    string gn = TBStr(gd, "name");
                                    if (gn.Length == 0) continue;
                                    var line = new StringBuilder(gn);

                                    if (key == "gunDetail")
                                    {
                                        double pierce = TBNum(gd, "pierce");
                                        double dmg = TBNum(gd, "damage");
                                        double reload = TBNum(gd, "reload");
                                        double aim = TBNum(gd, "aimTime");
                                        double spd = TBNum(gd, "speed");
                                        if (pierce > 0) line.Append("  穿深 ").Append(pierce.ToString("0")).Append("mm");
                                        if (dmg > 0) line.Append("  伤害 ").Append(dmg.ToString("0"));
                                        if (reload > 0) line.Append("  装填 ").Append(reload.ToString("0.0")).Append("s");
                                        if (aim > 0) line.Append("  瞄准 ").Append(aim.ToString("0.0")).Append("s");
                                        if (spd > 0) line.Append("  弹速 ").Append(spd.ToString("0")).Append("m/s");
                                    }
                                    else if (key == "turretDetail")
                                    {
                                        double a1 = TBNum(gd, "armor"), a2 = TBNum(gd, "armorSide"), a3 = TBNum(gd, "armorBack");
                                        double hp = TBNum(gd, "hp");
                                        if (a1 > 0)
                                        {
                                            line.Append("  装甲 ").Append(a1.ToString("0")).Append("/").Append(a2.ToString("0")).Append("/").Append(a3.ToString("0")).Append("mm");
                                            if (hp > 0) line.Append("  血量 ").Append(hp.ToString("0"));
                                        }
                                        else
                                        {
                                            line.Length = 0;
                                            line.Append("固定战斗室（无炮塔）");
                                            if (hp > 0) line.Append("  血量 ").Append(hp.ToString("0"));
                                        }
                                    }
                                    else if (key == "engineDetail")
                                    {
                                        double pw = TBNum(gd, "power");
                                        if (pw > 0) line.Append("  功率 ").Append(pw.ToString("0")).Append("马力");
                                    }
                                    else if (key == "radioDetail")
                                    {
                                        double dist = TBNum(gd, "distance");
                                        if (dist > 0) line.Append("  通讯距离 ").Append(dist.ToString("0")).Append("m");
                                    }
                                    else
                                    {
                                        double rot = TBNum(gd, "rotation");
                                        double r1 = TBNum(gd, "resHard"), r2 = TBNum(gd, "resMedium"), r3 = TBNum(gd, "resSoft");
                                        if (rot > 0) line.Append("  转速 ").Append(rot.ToString("0")).Append("°/s");
                                        if (r1 > 0) line.Append("  地形阻力 ").Append(r1.ToString("0.00")).Append("/").Append(r2.ToString("0.00")).Append("/").Append(r3.ToString("0.00"));
                                    }

                                    vals.Add(line.ToString());
                                }
                                if (vals.Count == 0) continue;
                                if (key == "gunDetail") key = "gunStats";
                                else if (key == "turretDetail") key = "turretStats";
                                else if (key == "engineDetail") key = "engineStats";
                                else if (key == "radioDetail") key = "radioStats";
                                else key = "chassisStats";
                            }
                            if (!firstMode) mods.Append(",");
                            firstMode = false;
                            mods.Append("\r\n      ").Append(JsonString(key)).Append(": [");
                            for (int vi = 0; vi < vals.Count; vi++)
                            {
                                if (vi > 0) mods.Append(", ");
                                mods.Append(JsonString(vals[vi]));
                            }
                            mods.Append("]");
                        }
                        if (!firstMode) mods.Append("\r\n    ");
                    }
                }
                sb.Append("    \"modules\": {").Append(mods.ToString()).Append("}").Append("\r\n");
                sb.Append("  }");
                known.Add(slug);
                n++;
            }

            sb.Append("\r\n]\r\n");

            Directory.CreateDirectory(tankdb);
            File.WriteAllText(Path.Combine(tankdb, "tanks_extra.json"), sb.ToString(), new UTF8Encoding(false));
            LogLine("图鉴补全：新增 " + n + " 台（来自游戏导出）");
            return n;
        }

        static string ReadAllTextShared(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs, Encoding.UTF8))
                return sr.ReadToEnd();
        }

        static string JsonString(string s)
        {
            if (s == null) return "\"\"";
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\r') continue;
                else if (c == '\n') sb.Append("\\n");
                else if (c < 32) sb.Append(' ');
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
