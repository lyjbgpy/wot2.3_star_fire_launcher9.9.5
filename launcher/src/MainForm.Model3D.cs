// MainForm.Model3D.cs - 3D 预览（读取游戏 res\packages 里的 .primitives_processed）
//
// 格式参考 wg-toolkit 的 primitive.rs：
//   文件头 42 A1 4E 65 魔数；文件末尾 4 字节是"段表长度"
//   段表：每段 [u32 长度][16 字节保留][u32 名字长度][名字，4 字节对齐]
//   段数据从偏移 4 开始依次排列，每段 4 字节对齐
//   vertices 段：[64 字节类型名][u32 顶点数][顶点...]
//   indices  段：[64 字节类型名 list/list32][u32 索引数/3][u32 组数][三角形...][组...]

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        // ============================ 解析 ============================

        class Mesh3D
        {
            public List<float> Pos = new List<float>();     // xyz * n
            public List<float> Nrm = new List<float>();     // xyz * n
            public List<int> Indices = new List<int>();     // 三角形顶点索引
            public List<float> Uv = new List<float>();      // uv * n
            public List<string> PartOfTriangle = new List<string>();  // 每个三角形属于哪个部件
            public int VertexCount { get { return Pos.Count / 3; } }
        }

        static uint RU32(byte[] b, int o) { return BitConverter.ToUInt32(b, o); }
        static int RI32(byte[] b, int o) { return BitConverter.ToInt32(b, o); }
        static float RF32(byte[] b, int o) { return BitConverter.ToSingle(b, o); }
        static ushort RU16(byte[] b, int o) { return BitConverter.ToUInt16(b, o); }

        static string CString(byte[] b, int o, int n)
        {
            int end = o;
            while (end < o + n && b[end] != 0) end++;
            return System.Text.Encoding.ASCII.GetString(b, o, end - o);
        }

        /// <summary>解析一个 .primitives_processed 文件，返回网格（可能为 null）。</summary>
        static Mesh3D ParsePrimitives(byte[] b, string partName)
        {
            if (b == null || b.Length < 64) return null;
            if (b[0] != 0x65 || b[1] != 0x4E || b[2] != 0xA1 || b[3] != 0x42) return null;

            int tableLen = (int)RU32(b, b.Length - 4);
            int pos = b.Length - 4 - tableLen;

            var sections = new List<string[]>();
            int secOff = 4;
            int remain = tableLen;
            while (remain > 0 && pos + 24 <= b.Length)
            {
                int slen = (int)RU32(b, pos);
                int nameLen = (int)RU32(b, pos + 20);
                string name = System.Text.Encoding.ASCII.GetString(b, pos + 24, nameLen);
                sections.Add(new string[] { name, secOff.ToString(), slen.ToString() });
                secOff += slen;
                if (slen % 4 != 0) secOff += 4 - slen % 4;
                int consumed = 24 + nameLen;
                if (nameLen % 4 != 0) consumed += 4 - nameLen % 4;
                pos += consumed;
                remain -= consumed;
            }

            var mesh = new Mesh3D();

            foreach (var s in sections)
            {
                if (s[0] == "vertices") ParseVertexSection(b, int.Parse(s[1]), mesh);
                else if (s[0] == "indices") ParseIndexSection(b, int.Parse(s[1]), mesh, partName);
            }
            if (mesh.VertexCount == 0 || mesh.Indices.Count < 3) return null;
            return mesh;
        }

        static void ParseVertexSection(byte[] b, int off, Mesh3D mesh)
        {
            string ty = CString(b, off, 64);
            int count = (int)RU32(b, off + 64);
            int p = off + 68;

            if (ty.StartsWith("BPVT"))
            {
                ty = CString(b, p, 64);
                count = (int)RU32(b, p + 64);
                p += 68;
            }

            bool tyNew = ty.StartsWith("set3/");
            bool skinned = ty.Contains("iiiww");
            bool tb = ty.EndsWith("tb") || ty.Contains("tbpc");

            for (int i = 0; i < count; i++)
            {
                float x = RF32(b, p), y = RF32(b, p + 4), z = RF32(b, p + 8);
                p += 12;
                if (skinned) y = -y;

                uint packed = RU32(b, p); p += 4;
                float nx = 0, ny = 0, nz = 0;
                if (tyNew)
                {
                    nx = P2FNew((int)((packed & 0xFF) ^ 0xFF));
                    ny = P2FNew((int)(((packed >> 8) & 0xFF) ^ 0xFF));
                    nz = P2FNew((int)(((packed >> 16) & 0xFF) ^ 0xFF));
                }

                float u = RF32(b, p), v = RF32(b, p + 4);
                p += 8;                 // uv
                if (skinned)
                {
                    p += 6;             // indices (3 x u16)
                    if (tyNew) p += 6;  // index2
                    p += 2;             // weights
                }
                if (tb) p += 8;         // tangent + binormal

                mesh.Uv.Add(u); mesh.Uv.Add(1f - v);
                mesh.Pos.Add(x); mesh.Pos.Add(y); mesh.Pos.Add(z);
                mesh.Nrm.Add(nx); mesh.Nrm.Add(ny); mesh.Nrm.Add(nz);
            }
        }

        static float P2FNew(int n)
        {
            if (n > 0x7F) return -((n & 0x7F) / 127f);
            return (n ^ 0x7F) / 127f;
        }

        static void ParseIndexSection(byte[] b, int off, Mesh3D mesh, string part)
        {
            string ty = CString(b, off, 64);
            bool longIdx = (ty == "list32");
            int triCount = (int)(RU32(b, off + 64) / 3);
            int p = off + 72;

            for (int i = 0; i < triCount; i++)
            {
                if (longIdx)
                {
                    mesh.Indices.Add((int)RU32(b, p));
                    mesh.Indices.Add((int)RU32(b, p + 4));
                    mesh.Indices.Add((int)RU32(b, p + 8));
                    mesh.PartOfTriangle.Add(part);
                    p += 12;
                }
                else
                {
                    mesh.Indices.Add(RU16(b, p));
                    mesh.Indices.Add(RU16(b, p + 2));
                    mesh.Indices.Add(RU16(b, p + 4));
                    mesh.PartOfTriangle.Add(part);
                    p += 6;
                }
            }
        }

        // ============================ 找模型 ============================

        static string NationFolder(string nation)
        {
            switch (nation)
            {
                case "中国": return "chinese";
                case "苏联": return "russian";
                case "德国": return "german";
                case "美国": return "american";
                case "法国": return "french";
                case "英国": return "british";
                case "日本": return "japanese";
                case "捷克斯洛伐克": return "czech";
                case "瑞典": return "swedish";
                case "波兰": return "polish";
                case "意大利": return "italian";
                default: return null;
            }
        }

        /// <summary>从 vehicles_level_*.pkg 里读一个条目（找不到返回 null）。</summary>
        static readonly Dictionary<string, string> _pkgIndex = new Dictionary<string, string>();
        static readonly Dictionary<string, ZipArchive> _pkgArchives = new Dictionary<string, ZipArchive>();
        static string _pkgIndexRoot;

        static void BuildPkgIndex(string gameRoot)
        {
            if (_pkgIndexRoot == gameRoot && _pkgIndex.Count > 0) return;
            _pkgIndex.Clear();
            _pkgIndexRoot = gameRoot;
            try
            {
                string dir = Path.Combine(Path.Combine(gameRoot, "res"), "packages");
                if (!Directory.Exists(dir)) return;
                foreach (string pkg in Directory.GetFiles(dir, "vehicles_level_*.pkg"))
                {
                    try
                    {
                        var zip = OpenPkgShared(pkg);
                        _pkgArchives[pkg] = zip;
                        foreach (var e in zip.Entries)
                        {
                            string key = e.FullName.Replace('\\', '/').ToLowerInvariant();
                            if (!_pkgIndex.ContainsKey(key)) _pkgIndex[key] = pkg;
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        static byte[] ReadPkgEntry(string gameRoot, string entryName)
        {
            try
            {
                BuildPkgIndex(gameRoot);
                string key = (entryName ?? "").Replace('\\', '/').ToLowerInvariant();
                string pkg;
                if (!_pkgIndex.TryGetValue(key, out pkg)) return null;
                ZipArchive zip;
                if (!_pkgArchives.TryGetValue(pkg, out zip)) return null;
                var entry = zip.GetEntry(entryName) ?? zip.GetEntry(entryName.Replace('\\', '/'));
                if (entry == null)
                {
                    foreach (var e in zip.Entries)
                        if (string.Equals(e.FullName.Replace('\\', '/'), key, StringComparison.OrdinalIgnoreCase))
                        { entry = e; break; }
                }
                if (entry == null) return null;
                using (var s = entry.Open())
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
            catch { }
            return null;
        }

        static List<string> ListPkgEntries(string gameRoot, string prefix)
        {
            var list = new List<string>();
            try
            {
                BuildPkgIndex(gameRoot);
                string p = (prefix ?? "").Replace('\\', '/').ToLowerInvariant();
                foreach (string key in _pkgIndex.Keys)
                    if (key.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                        list.Add(key);
            }
            catch { }
            return list;
        }

        class TankModel
        {
            public Mesh3D Mesh;
            public System.Collections.Generic.Dictionary<string, Tex> Textures =
                new System.Collections.Generic.Dictionary<string, Tex>();
            public System.Collections.Generic.Dictionary<string, Tex> Normals =
                new System.Collections.Generic.Dictionary<string, Tex>();
        }

        /// <summary>按坦克拼出模型：车体 + 炮塔 + 火炮 + 履带。</summary>
        TankModel LoadTankMesh(TankEntry tank, out string log)
        {
            return LoadTankMesh(tank, 0, out log);
        }

        TankModel LoadTankMesh(TankEntry tank, int lod, out string log)
        {
            log = "";
            if (tank == null) return null;
            string root = GameDir;
            if (string.IsNullOrEmpty(root)) return null;

            string nat = NationFolder(tank.Nation);
            if (nat == null) return null;

            // 用 crash\lodN：碰撞网格是整车坐标，部件位置天然正确；
            // normal 网格是分件局部坐标，没有 visual 节点变换会全部叠在原点。
            string basePath = "vehicles/" + nat + "/" + tank.Slug + "/crash/lod" + lod + "/";
            var entries = ListPkgEntries(root, basePath.Replace('/', '\\'));
            if (entries.Count == 0) entries = ListPkgEntries(root, basePath);
            if (entries.Count == 0) { log = "包里没有这台车的模型：" + basePath; return null; }

            var all = new Mesh3D();
            var model = new TankModel();
            model.Mesh = all;
            int loaded = 0;

            foreach (string e in entries)
            {
                string name = Path.GetFileName(e).ToLowerInvariant();
                if (!name.EndsWith(".primitives_processed")) continue;

                string part = null;
                if (name.StartsWith("hull")) part = "hull";
                else if (name.StartsWith("turret")) part = "turret";
                else if (name.StartsWith("gun")) part = "gun";
                else if (name.StartsWith("chassis")) part = "chassis";
                if (part == null) continue;
                byte[] data = ReadPkgEntry(root, e.Replace("/", "\\"));
                if (data == null) data = ReadPkgEntry(root, e);
                var m = ParsePrimitives(data, part);
                if (m == null) continue;

                int baseIdx = all.VertexCount;
                all.Pos.AddRange(m.Pos);
                all.Nrm.AddRange(m.Nrm);
                all.Uv.AddRange(m.Uv);
                foreach (int idx in m.Indices) all.Indices.Add(idx + baseIdx);
                foreach (string pt in m.PartOfTriangle) all.PartOfTriangle.Add(pt);
                loaded++;
            }

            // 贴图在坦克根目录（不在 crash/lod0 下）
            string tankRoot = ("vehicles/" + nat + "/" + tank.Slug + "/").Replace("/", "\\");
            var texEntries = ListPkgEntries(root, tankRoot);
            if (texEntries.Count == 0) texEntries = ListPkgEntries(root, "vehicles/" + nat + "/" + tank.Slug + "/");

            // 贴图：<坦克>_<部件>_01_AM.dds（WoT 的 AM 就是反照率）
            foreach (string e in texEntries)
            {
                string name = Path.GetFileName(e).ToLowerInvariant();
                if (!name.EndsWith("_am.dds")) continue;
                if (name.Contains("_hd")) continue;

                string part = null;
                if (name.Contains("_hull_")) part = "hull";
                else if (name.Contains("_turret_")) part = "turret";
                else if (name.Contains("_gun")) part = "gun";
                else if (name.Contains("_chassis_")) part = "chassis";
                if (part == null || model.Textures.ContainsKey(part)) continue;

                byte[] td = ReadPkgEntry(root, e.Replace("/", "\\"));
                if (td == null) td = ReadPkgEntry(root, e);
                var tex = LoadDds(td);
                if (tex != null) model.Textures[part] = tex;
            }

            // 法线贴图：<坦克>_<部件>_*_ANM.dds
            foreach (string e in texEntries)
            {
                string name = Path.GetFileName(e).ToLowerInvariant();
                if (!name.EndsWith("_anm.dds")) continue;
                if (name.Contains("_hd")) continue;

                string part = null;
                if (name.Contains("_hull_")) part = "hull";
                else if (name.Contains("_turret_")) part = "turret";
                else if (name.Contains("_gun")) part = "gun";
                else if (name.Contains("_chassis_")) part = "chassis";
                if (part == null || model.Normals.ContainsKey(part)) continue;

                byte[] nd = ReadPkgEntry(root, e.Replace("/", "\\"));
                if (nd == null) nd = ReadPkgEntry(root, e);
                var nm = LoadDds(nd);
                if (nm != null) model.Normals[part] = nm;
            }

            log = "部件 " + loaded + " 个，顶点 " + all.VertexCount + "，三角面 " + (all.Indices.Count / 3) +
                  "，贴图 " + model.Textures.Count + " 张";
            return loaded > 0 ? model : null;
        }

        // ============================ 窗口 ============================

        TankModel LoadTankLod(TankEntry t, int lod)
        {
            string l;
            return LoadTankMesh(t, lod, out l);
        }



        // 游戏运行时 .pkg 被独占打开，ZipFile.OpenRead 会失败/卡住；
        // 用 FileShare.ReadWrite 自己开流再交给 ZipArchive。
        static ZipArchive OpenPkgShared(string path)
        {
            var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return new ZipArchive(fs, ZipArchiveMode.Read);
        }

        static Model3DForm _open3D;

        void ShowTankModel3D(TankEntry tank)
        {
            string log;
            var model = LoadTankMesh(tank, out log);
            int startLod = 0;
            if (model != null)
            {
                int tris = model.Mesh.Indices.Count / 3;
                if (tris > 120000)
                {
                    var m1 = LoadTankLod(tank, 1);
                    if (m1 != null)
                    {
                        model = m1;
                        startLod = 1;
                        log += "  → 已自动切到 lod1（三角面 " + (model.Mesh.Indices.Count / 3) + "）";
                    }
                }
            }
            if (model == null)
            {
                MessageBox.Show(this, "没有找到 " + (tank == null ? "" : tank.Name) + " 的模型。\n" + log,
                    "3D 预览", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Func<int, TankModel> loader = delegate(int lod) { return LoadTankLod(tank, lod); };
                if (_open3D != null && !_open3D.IsDisposed)
                {
                    _open3D.SetModel(model, tank.Name, log, loader, startLod);
                    if (!_open3D.Visible) _open3D.Show(this);
                    _open3D.BringToFront();
                    _open3D.Activate();
                    return;
                }

                var form3d = new Model3DForm(model, tank.Name, log, loader, startLod);
                _open3D = form3d;
                form3d.FormClosed += delegate
                {
                    try { form3d.Dispose(); } catch { }
                    _open3D = null;
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                };
                form3d.Show(this);
            }
            catch (Exception)
            {
            }
        }

        class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
                UpdateStyles();
            }
        }

        class Model3DForm : Form
        {
            Mesh3D _mesh;
            TankModel _model;
            float _yaw = 0.6f, _pitch = -0.25f, _dist = 2.6f;
            float _turretAngle = 0f;   // 炮塔额外旋转（度）
            bool _useNormal;
            Label _infoLabel;
            ComboBox _lodBox;
            bool[] _turretVert;
            float _pivotX, _pivotZ;
            Timer _autoTimer;

            Func<int, TankModel> _lodLoader;

            public Model3DForm(TankModel model, string title, string info, Func<int, TankModel> lodLoader, int startLod)
            {
                _lodLoader = lodLoader;
                _model = model;
                _mesh = model.Mesh;
                BuildTurretMask();
                Text = "3D 预览 - " + title;
                ClientSize = new Size(860, 620);
                StartPosition = FormStartPosition.CenterParent;
                BackColor = Color.FromArgb(24, 26, 32);
                DoubleBuffered = true;

                var lodBox = new ComboBox();
                _lodBox = lodBox;
                lodBox.DropDownStyle = ComboBoxStyle.DropDownList;
                lodBox.Items.Add("高清 (lod0)");
                lodBox.Items.Add("流畅 (lod1)");
                lodBox.Items.Add("极简 (lod2)");
                lodBox.SelectedIndex = Math.Max(0, Math.Min(2, startLod));
                lodBox.Width = 140;

                var topBar = new Panel();
                topBar.Dock = DockStyle.Top;
                topBar.Height = 30;
                topBar.BackColor = Color.FromArgb(32, 34, 40);
                lodBox.Location = new Point(8, 3);
                topBar.Controls.Add(lodBox);

                var autoChk = new CheckBox();
                autoChk.Text = "自动旋转";
                autoChk.ForeColor = Color.FromArgb(200, 205, 212);
                autoChk.Location = new Point(160, 4);
                autoChk.Width = 90;
                topBar.Controls.Add(autoChk);

                var turretLabel = new Label();
                turretLabel.Text = "炮塔";
                turretLabel.ForeColor = Color.FromArgb(200, 205, 212);
                turretLabel.Location = new Point(262, 6);
                turretLabel.Width = 36;
                topBar.Controls.Add(turretLabel);

                var turretBar = new TrackBar();
                turretBar.Minimum = -180;
                turretBar.Maximum = 180;
                turretBar.TickFrequency = 45;
                turretBar.Value = 0;
                turretBar.Location = new Point(298, 1);
                turretBar.Width = 220;
                topBar.Controls.Add(turretBar);

                var btnShot = new Button();
                btnShot.Text = "保存截图";
                btnShot.Location = new Point(526, 3);
                btnShot.Size = new Size(84, 24);
                topBar.Controls.Add(btnShot);

                var nmChk = new CheckBox();
                nmChk.Text = "法线";
                nmChk.ForeColor = Color.FromArgb(200, 205, 212);
                nmChk.Location = new Point(618, 4);
                nmChk.Width = 64;
                nmChk.Checked = false;
                topBar.Controls.Add(nmChk);
                Controls.Add(topBar);

                var hint = new Label();
                _infoLabel = hint;
                hint.Text = info + "    左键拖动旋转 / 滚轮缩放";
                hint.ForeColor = Color.FromArgb(150, 154, 160);
                hint.Dock = DockStyle.Bottom;
                hint.Height = 24;
                hint.TextAlign = ContentAlignment.MiddleLeft;
                hint.Padding = new Padding(8, 0, 0, 0);
                Controls.Add(hint);

                var canvas = new BufferedPanel();
                canvas.Dock = DockStyle.Fill;
                canvas.BackColor = Color.FromArgb(24, 26, 32);

                canvas.Paint += delegate(object s, PaintEventArgs e) { Render(e.Graphics, canvas.ClientSize); };
                canvas.MouseDown += delegate(object s, MouseEventArgs e) { _drag = e.Location; _dragging = true; };
                canvas.MouseUp += delegate { _dragging = false; };
                canvas.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (!_dragging) return;
                    _yaw += (e.X - _drag.X) * 0.01f;
                    _pitch += (e.Y - _drag.Y) * 0.01f;
                    if (_pitch < -1.3f) _pitch = -1.3f;
                    if (_pitch > 1.3f) _pitch = 1.3f;
                    _drag = e.Location;
                    canvas.Invalidate();
                };
                lodBox.SelectedIndexChanged += delegate
                {
                    try
                    {
                        var m = _lodLoader(lodBox.SelectedIndex);
                        if (m != null && m.Mesh != null)
                        {
                            _model = m;
                            _mesh = m.Mesh;
                            canvas.Invalidate();
                        }
                    }
                    catch { }
                };

                btnShot.Click += delegate
                {
                    try
                    {
                        var bmp = new Bitmap(canvas.ClientSize.Width, canvas.ClientSize.Height);
                        using (var gg = Graphics.FromImage(bmp)) Render(gg, canvas.ClientSize);
                        string dir = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "screenshots");
                        Directory.CreateDirectory(dir);
                        string path = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                        bmp.Dispose();
                        MessageBox.Show(this, "已保存：\n" + path, "保存截图", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, ex.Message, "保存截图", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };

                nmChk.CheckedChanged += delegate { _useNormal = nmChk.Checked; canvas.Invalidate(); };

                turretBar.ValueChanged += delegate
                {
                    _turretAngle = turretBar.Value;
                    canvas.Invalidate();
                };

                // 关闭时只隐藏，下次再点「3D 预览」直接复用，避免反复创建窗体
                FormClosing += delegate(object s, FormClosingEventArgs e)
                {
                    if (e.CloseReason == CloseReason.UserClosing)
                    {
                        e.Cancel = true;
                        Hide();
                    }
                };

                _autoTimer = new Timer();
                _autoTimer.Interval = 40;
                _autoTimer.Tick += delegate
                {
                    _yaw += 0.03f;
                    canvas.Invalidate();
                };
                autoChk.CheckedChanged += delegate { _autoTimer.Enabled = autoChk.Checked; };
                FormClosed += delegate { _autoTimer.Enabled = false; };

                canvas.MouseWheel += delegate(object s, MouseEventArgs e)
                {
                    _dist *= (e.Delta > 0) ? 0.9f : 1.1f;
                    if (_dist < 0.8f) _dist = 0.8f;
                    if (_dist > 8f) _dist = 8f;
                    canvas.Invalidate();
                };
                Controls.Add(canvas);
                canvas.BringToFront();
            }

            Point _drag;
            bool _dragging;


            public void SetModel(TankModel model, string title, string info, Func<int, TankModel> lodLoader, int startLod)
            {
                _model = model;
                _mesh = model.Mesh;
                _lodLoader = lodLoader;
                Text = "3D 预览 - " + title;
                if (_infoLabel != null) _infoLabel.Text = info;
                if (_lodBox != null) _lodBox.SelectedIndex = Math.Max(0, Math.Min(2, startLod));
                BuildTurretMask();
                Invalidate(true);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                _mesh = null;
                _model = null;
                _lodLoader = null;
                base.OnFormClosed(e);
            }

            void BuildTurretMask()
            {
                _turretVert = new bool[_mesh.VertexCount];
                float sx = 0, sz = 0; int cnt = 0;
                for (int t = 0; t < _mesh.PartOfTriangle.Count; t++)
                {
                    string part = _mesh.PartOfTriangle[t];
                    if (part != "turret" && part != "gun") continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int idx = _mesh.Indices[t * 3 + k];
                        if (idx >= 0 && idx < _turretVert.Length)
                        {
                            _turretVert[idx] = true;
                            sx += _mesh.Pos[idx * 3]; sz += _mesh.Pos[idx * 3 + 2]; cnt++;
                        }
                    }
                }
                if (cnt > 0) { _pivotX = sx / cnt; _pivotZ = sz / cnt; }
            }
            void Render(Graphics g, Size size)
            {
                g.Clear(Color.FromArgb(24, 26, 32));
                if (size.Width < 40 || size.Height < 40) return;

                var bg = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                var zbuf = new float[size.Width * size.Height];
                for (int i = 0; i < zbuf.Length; i++) zbuf[i] = float.MinValue;

                // 居中 + 缩放
                int n = _mesh.VertexCount;
                var px = new float[n];
                var py = new float[n];
                var pz = new float[n];
                int uvCount = _mesh.Uv.Count / 2;

                float cx = (float)(size.Width / 2.0);
                float cy = (float)(size.Height / 2.0);
                float scale = Math.Min(size.Width, size.Height) * 0.42f / _dist;

                float cyw = (float)Math.Cos(_yaw), syw = (float)Math.Sin(_yaw);
                float trad = _turretAngle * (float)Math.PI / 180f;
                float tcos = (float)Math.Cos(trad), tsin = (float)Math.Sin(trad);
                float cpt = (float)Math.Cos(_pitch), spt = (float)Math.Sin(_pitch);

                for (int i = 0; i < n; i++)
                {
                    float x = _mesh.Pos[i * 3];
                    float y = _mesh.Pos[i * 3 + 1];
                    float z = _mesh.Pos[i * 3 + 2];

                    // 炮塔/火炮单独绕 Y 轴旋转
                    if (tsin != 0f && _turretVert != null && _turretVert[i])
                    {
                        float px0 = x - _pivotX, pz0 = z - _pivotZ;
                        float tx = px0 * tcos + pz0 * tsin + _pivotX;
                        float tz = -px0 * tsin + pz0 * tcos + _pivotZ;
                        x = tx; z = tz;
                    }

                    // 炮塔/火炮单独绕 Y 轴旋转
                    if (tsin != 0f && _turretVert != null && _turretVert[i])
                    {
                        float px0 = x - _pivotX, pz0 = z - _pivotZ;
                        float tx = px0 * tcos + pz0 * tsin + _pivotX;
                        float tz = -px0 * tsin + pz0 * tcos + _pivotZ;
                        x = tx; z = tz;
                    }

                    // 绕 Y 轴
                    float x1 = x * cyw + z * syw;
                    float z1 = -x * syw + z * cyw;
                    // 绕 X 轴
                    float y2 = y * cpt - z1 * spt;
                    float z2 = y * spt + z1 * cpt;

                    px[i] = cx + x1 * scale;
                    py[i] = cy - y2 * scale;
                    pz[i] = z2;
                }

                var bmpData = bg.LockBits(new Rectangle(0, 0, size.Width, size.Height),
                    ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                unsafe
                {
                    byte* basePtr = (byte*)bmpData.Scan0;
                    int stride = bmpData.Stride;

                    for (int t = 0; t < _mesh.Indices.Count; t += 3)
                    {
                        int i0 = _mesh.Indices[t], i1 = _mesh.Indices[t + 1], i2 = _mesh.Indices[t + 2];
                        if (i0 >= n || i1 >= n || i2 >= n) continue;

                        float x0 = px[i0], y0 = py[i0], x1 = px[i1], y1 = py[i1], x2 = px[i2], y2 = py[i2];
                        float z0 = pz[i0], z1v = pz[i1], z2v = pz[i2];

                        // 简单的面法线光照
                        float ex1 = x1 - x0, ey1 = y1 - y0, ez1 = z1v - z0;
                        float ex2 = x2 - x0, ey2 = y2 - y0, ez2 = z2v - z0;
                        float nx = ey1 * ez2 - ez1 * ey2;
                        float ny = ez1 * ex2 - ex1 * ez2;
                        float nz = ex1 * ey2 - ey1 * ex2;
                        float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                        if (len < 1e-6f) continue;

                        float lnx = nx / len, lny = ny / len, lnz = nz / len;
                        float diff = lnx * 0.35f + lny * 0.55f + lnz * 0.75f;
                        if (diff < 0) diff = -diff;
                        float light = 0.35f + 0.75f * diff;

                        // 贴图（逐像素采样，见下面的内层循环）
                        int triIndex = t / 3;
                        string part = (triIndex < _mesh.PartOfTriangle.Count) ? _mesh.PartOfTriangle[triIndex] : null;
                        Tex tex = null;
                        Tex nmap = null;
                        if (part != null && _model != null)
                        {
                            _model.Textures.TryGetValue(part, out tex);
                            _model.Normals.TryGetValue(part, out nmap);
                        }

                        bool hasUv = _mesh.Uv.Count >= (Math.Max(i0, Math.Max(i1, i2)) + 1) * 2;
                        float u0v = 0, v0v = 0, u1v = 0, v1v = 0, u2v = 0, v2v = 0;
                        if (hasUv)
                        {
                            u0v = _mesh.Uv[i0 * 2]; v0v = _mesh.Uv[i0 * 2 + 1];
                            u1v = _mesh.Uv[i1 * 2]; v1v = _mesh.Uv[i1 * 2 + 1];
                            u2v = _mesh.Uv[i2 * 2]; v2v = _mesh.Uv[i2 * 2 + 1];
                        }
                        int minX = (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2)));
                        int maxX = (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)));
                        int minY = (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2)));
                        int maxY = (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)));
                        if (maxX < 0 || minX >= size.Width || maxY < 0 || minY >= size.Height) continue;

                        float area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
                        if (Math.Abs(area) < 1e-5f) continue;
                        if (area > 0f) continue;   // 背面剔除，减少穿透噪点
                        float inv = 1f / area;

                        for (int y = Math.Max(0, minY); y <= Math.Min(size.Height - 1, maxY); y++)
                        {
                            for (int x = Math.Max(0, minX); x <= Math.Min(size.Width - 1, maxX); x++)
                            {
                                float w0 = ((x1 - x) * (y2 - y) - (x2 - x) * (y1 - y)) * inv;
                                float w1 = ((x2 - x) * (y0 - y) - (x0 - x) * (y2 - y)) * inv;
                                float w2 = 1f - w0 - w1;
                                if (w0 < 0 || w1 < 0 || w2 < 0) continue;

                                float z = w0 * z0 + w1 * z1v + w2 * z2v;
                                int zi = y * size.Width + x;
                                if (z <= zbuf[zi]) continue;
                                zbuf[zi] = z;
                                float pixelLight = light;
                                int tr = 150, tg = 160, tb = 175;
                                if (tex != null && hasUv)
                                {
                                    float uu = w0 * u0v + w1 * u1v + w2 * u2v;
                                    float vv = w0 * v0v + w1 * v1v + w2 * v2v;
                                    if (_useNormal && nmap != null)
                                    {
                                        int nc = nmap.SampleBilinear(uu, vv);
                                        float nxx = ((nc >> 16) & 0xFF) / 127.5f - 1f;
                                        float nyy = ((nc >> 8) & 0xFF) / 127.5f - 1f;
                                        float bump = 1f + 0.12f * (nxx * 0.6f + nyy * 0.6f);
                                        if (bump < 0.86f) bump = 0.86f;
                                        if (bump > 1.14f) bump = 1.14f;
                                        pixelLight = light * bump;
                                    }
                                    int tc = tex.SampleBilinear(uu, vv);
                                    if (((tc >> 24) & 0xFF) < 8) continue;   // 透明像素跳过
                                    tr = (tc >> 16) & 0xFF; tg = (tc >> 8) & 0xFF; tb = tc & 0xFF;
                                }
                                int cr = (int)(tr * pixelLight), cg = (int)(tg * pixelLight), cb = (int)(tb * pixelLight);
                                if (cr > 255) cr = 255; if (cg > 255) cg = 255; if (cb > 255) cb = 255;

                                byte* row = basePtr + y * stride + x * 4;
                                row[0] = (byte)cb; row[1] = (byte)cg; row[2] = (byte)cr; row[3] = 255;
                            }
                        }
                    }
                }
                bg.UnlockBits(bmpData);
                g.DrawImage(bg, 0, 0);
                bg.Dispose();
            }
        }
    }
}
