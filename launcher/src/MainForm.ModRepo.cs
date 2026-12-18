// MainForm.ModRepo.cs - mod 仓库：列表 + 逐个部署
//
// 用户的 mod 源目录里混着 .wotmod / .zip / .rar。统一规则是：不管什么包，
// 里面装的都是 .wotmod 文件，最终都复制到 <游戏目录>\mods\2.3.1.2\ 下。
// 所以部署 = 拿到包里的 .wotmod，复制进去。
//
// zip 用 .NET 自带解压；rar 需要外部工具（7-Zip 或 WinRAR），找不到就
// 明确告诉用户，而不是静默失败。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.IO.Compression;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        FlowLayoutPanel _modRepoList;
        static HashSet<string> _conflictMods;
        Label _lblModRepoInfo, _lblModRepoSummary, _lblModRepoNote;

        /// <summary>游戏里的 mods/2.3.1.2 目录（wotmod 都放这儿）。</summary>
        string WotmodDir
        {
            get
            {
                // _game 可能在页面第一次刷新时还没就绪（构建顺序问题），
                // 退回配置里存的路径，避免"明明装了却显示未部署"。
                string root = null;
                if (_game != null && _game.IsUsable) root = _game.Root;
                if (string.IsNullOrEmpty(root) && !string.IsNullOrEmpty(_settings.GamePath)
                    && Directory.Exists(_settings.GamePath))
                    root = _settings.GamePath;
                if (string.IsNullOrEmpty(root)) return null;
                return Path.Combine(Path.Combine(root, "mods"), "2.3.1.2");
            }
        }

        /// <summary>缓存找到的解压程序，避免每次部署都扫一遍磁盘。</summary>
        static string _extractor;

        static string FindExtractor()
        {
            if (_extractor != null) return _extractor.Length == 0 ? null : _extractor;

            string[] candidates = new string[]
            {
                @"C:\Program Files\7-Zip\7z.exe",
                @"C:\Program Files (x86)\7-Zip\7z.exe",
                @"C:\Program Files\WinRAR\UnRAR.exe",
                @"C:\Program Files\WinRAR\WinRAR.exe",
                @"C:\Program Files (x86)\WinRAR\UnRAR.exe",
                @"C:\Program Files (x86)\WinRAR\WinRAR.exe",
            };
            foreach (string path in candidates)
            {
                try { if (File.Exists(path)) { _extractor = path; return path; } }
                catch { }
            }
            _extractor = "";
            return null;
        }

        /// <summary>
        /// 实际使用的 mod 仓库目录。
        ///
        /// 优先用设置里存的；没设过就看 exe 同级的 modrepo\ —— 那是给"整个包
        /// 发给别人"准备的：把 mod 丢进 modrepo\，别人解压后不用手动选路径。
        /// </summary>
        string ResolveModSource()
        {
            // 优先 exe 同级的 modrepo\ —— 那是打包发布时随包带出去的仓库，
            // 别人解压后开箱即用，不用手动选路径。
            // 空目录（只放了说明文件）不算，免得它盖掉用户自己设的路径。
            try
            {
                string bundled = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "modrepo");
                if (Directory.Exists(bundled) && HasAnyMod(bundled))
                    return bundled;
            }
            catch { }

            if (!string.IsNullOrEmpty(_settings.ModSource) && Directory.Exists(_settings.ModSource))
                return _settings.ModSource;

            // 没有独立仓库时，直接读 payload 里的内置 mod 清单
            try
            {
                string payloadMods = Path.Combine(Path.Combine(Deployer.PayloadRoot, "mods"), "2.3.1.2");
                if (Directory.Exists(payloadMods)) return payloadMods;
            }
            catch { }

            return _settings.ModSource;
        }

        /// <summary>目录里有没有可部署的 mod 文件。</summary>
        static bool HasAnyMod(string dir)
        {
            try
            {
                foreach (string file in Directory.GetFiles(dir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".wotmod" || ext == ".zip" || ext == ".rar") return true;
                }
            }
            catch { }
            return false;
        }
        /// <summary>仓库里的一个 mod 文件。</summary>
        class RepoMod
        {
            public string Path;
            public string Name;
            public long Bytes;
            public string Kind;          // wotmod / zip / rar
            public string[] Payload;     // 包里会落地到 mods 的文件名
            public bool Deployed;
        }

        List<RepoMod> ScanModRepo()
        {
            var list = new List<RepoMod>();
            string root = ResolveModSource();
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return list;

            string[] files;
            try { files = Directory.GetFiles(root); }
            catch { return list; }

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".wotmod" && ext != ".zip" && ext != ".rar") continue;

                var item = new RepoMod();
                item.Path = file;
                item.Name = Path.GetFileName(file);
                try { item.Bytes = new FileInfo(file).Length; } catch { }
                item.Kind = ext.TrimStart('.');
                item.Payload = GetPayloadNames(item);

                // 已部署 = mods/2.3.1.2 下已经存在这些文件
                item.Deployed = item.Payload != null && item.Payload.Length > 0;
                if (item.Deployed && WotmodDir != null)
                {
                    foreach (string name in item.Payload)
                    {
                        try
                        {
                            if (!File.Exists(Path.Combine(WotmodDir, name))) { item.Deployed = false; break; }
                        }
                        catch { item.Deployed = false; break; }
                    }
                }
                else
                {
                    item.Deployed = false;
                }

                list.Add(item);
            }
            return list;
        }

        /// <summary>包里会落地成哪些 .wotmod 文件名。拿不到就返回空。</summary>
        string[] GetPayloadNames(RepoMod item)
        {
            try
            {
                if (item.Kind == "wotmod")
                    return new string[] { item.Name };

                if (item.Kind == "zip")
                {
                    var names = new List<string>();
                    using (var archive = ZipFile.OpenRead(item.Path))
                    {
                        foreach (var entry in archive.Entries)
                        {
                            if (entry.FullName.EndsWith(".wotmod", StringComparison.OrdinalIgnoreCase))
                                names.Add(Path.GetFileName(entry.FullName));
                        }
                    }
                    return names.ToArray();
                }

                if (item.Kind == "rar")
                {
                    // rar 只能靠外部工具列目录；没有工具就留空（按钮仍可点，部署时再报错）
                    string exe = FindExtractor();
                    if (exe == null) return new string[0];
                    string output = RunExtractor(exe, "l -ba \"" + item.Path + "\"");
                    var names = new List<string>();
                    foreach (string line in (output ?? "").Split('\n'))
                    {
                        string trimmed = line.Trim();
                        int at = trimmed.IndexOf(".wotmod", StringComparison.OrdinalIgnoreCase);
                        if (at < 0) continue;
                        string tail = trimmed.Substring(0, at + 7);
                        int sep = tail.LastIndexOfAny(new char[] { ' ', '\\', '/' });
                        names.Add(sep >= 0 ? tail.Substring(sep + 1) : tail);
                    }
                    return names.ToArray();
                }
            }
            catch { }
            return new string[0];
        }

        static string RunExtractor(string exe, string arguments)
        {
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo();
                info.FileName = exe;
                info.Arguments = arguments;
                info.UseShellExecute = false;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                info.CreateNoWindow = true;

                using (var process = System.Diagnostics.Process.Start(info))
                {
                    string text = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(15000);
                    return text;
                }
            }
            catch { return null; }
        }

        // ==================================================================
        // 列表
        // ==================================================================

        /// <summary>扫描已安装的 mod，返回有冲突的文件名集合（同文件被多个包改）。</summary>
        static HashSet<string> ComputeConflicts(string modsDir)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in ComputeConflictDetails(modsDir)) result.Add(kv.Key);
            return result;
        }

        void RefreshModRepoList()
        {
            _conflictMods = ComputeConflicts(WotmodDir);
            if (_modRepoList == null) return;

            var mods = ScanModRepo();
            _modRepoList.SuspendLayout();
            try
            {
                _modRepoList.Controls.Clear();
                foreach (var mod in mods)
                    _modRepoList.Controls.Add(BuildModRow(mod));
            }
            finally
            {
                _modRepoList.ResumeLayout();
            }

            RelayoutModsPage();

            // 等滚动条布局完成后再按实际可视宽度收一次行宽，避免横向滚动条
            try
            {
                _modRepoList.BeginInvoke((MethodInvoker)delegate
                {
                    if (_modRepoList == null || _modRepoList.IsDisposed) return;
                    int w = _modRepoList.ClientSize.Width - 2 * SystemInformation.VerticalScrollBarWidth - 12;
                    if (w < 400) w = Math.Max(300, _modRepoList.ClientSize.Width - 12);
                    foreach (Control c in _modRepoList.Controls) c.Width = w;
                });
            }
            catch { }

            if (_lblModRepoInfo != null)
            {
                string resolved = ResolveModSource();
                if (string.IsNullOrEmpty(resolved) || !Directory.Exists(resolved))
                {
                    _lblModRepoInfo.Text = _lang.T("modrepo.noSource");
                    _lblModRepoInfo.ForeColor = Color.FromArgb(180, 95, 0);
                }
                else
                {
                    _lblModRepoInfo.Text = resolved;
                    _lblModRepoInfo.ForeColor = Color.Gray;
                }
            }

            if (_lblModRepoSummary != null)
            {
                int done = 0;
                foreach (var mod in mods) if (mod.Deployed) done++;
                _lblModRepoSummary.Text = _lang.T("modrepo.summary", mods.Count, done);
                _lblModRepoSummary.ForeColor = mods.Count > 0 && done == mods.Count
                    ? Color.FromArgb(20, 120, 40) : Color.FromArgb(60, 64, 70);
            }
            // 底部说明带上绝对路径：新用户最想知道的就是"mod 该放哪"
            if (_lblModRepoNote != null)
            {
                string resolvedNote = ResolveModSource();
                string where = string.IsNullOrEmpty(resolvedNote)
                    ? _lang.T("modrepo.pathUnset")
                    : resolvedNote;
                _lblModRepoNote.Text = _lang.T("modrepo.pathHint", where);
            }

        }

        /// <summary>取 mod 配图：先看旁边同名图片，没有就从 zip 里找一张。</summary>
        /// <summary>检查 wotmod 里有没有 meta.xml；没有的话游戏根本不认。</summary>
        bool WotmodHasMeta(string fileName)
        {
            try
            {
                string dir = ResolveModSource() ?? "";
                string path = Path.Combine(dir, fileName);
                if (!File.Exists(path)) return true;

                using (var archive = ZipFile.OpenRead(path))
                {
                    foreach (var e in archive.Entries)
                        if (string.Equals(e.FullName, "meta.xml", StringComparison.OrdinalIgnoreCase))
                            return true;
                }
            }
            catch { }
            return false;
        }

        Image LoadModImage(RepoMod mod)
        {
            // 先找 mod 文件同目录的同名图片
            try
            {
                string dir = Path.GetDirectoryName(mod.Path);
                string noExt = Path.GetFileNameWithoutExtension(mod.Name);
                foreach (string ext in new string[] { ".png", ".jpg", ".jpeg" })
                {
                    string candidate = Path.Combine(dir, noExt + ext);
                    if (File.Exists(candidate)) return Image.FromFile(candidate);
                }
            }
            catch { }
            string side = FindModImage(mod.Name);
            if (side != null) return Image.FromFile(side);

            if (!mod.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return null;

            string path = Path.Combine(ResolveModSource() ?? "", mod.Name);
            if (!File.Exists(path)) return null;

            try
            {
                using (var archive = ZipFile.OpenRead(path))
                {
                    foreach (var entry in archive.Entries)
                    {
                        string name = entry.FullName;
                        string ext = Path.GetExtension(name).ToLowerInvariant();
                        if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                        if (name.EndsWith("/")) continue;
                        using (var s = entry.Open())
                        using (var ms = new MemoryStream())
                        {
                            s.CopyTo(ms);
                            ms.Position = 0;
                            return Image.FromStream(ms);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        void ShowModImageFrom(string title, Image image)
        {
            try
            {
                var f = new Form();
                f.Text = title;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ClientSize = new Size(760, 580);
                f.BackColor = Color.FromArgb(20, 22, 26);
                f.MinimizeBox = false;

                var box = new PictureBox();
                box.Dock = DockStyle.Fill;
                box.SizeMode = PictureBoxSizeMode.Zoom;
                box.BackColor = Color.FromArgb(20, 22, 26);
                box.Image = image;
                f.Controls.Add(box);

                f.ShowDialog(this);
            }
            catch { }
        }

        /// <summary>点缩略图弹出大图，方便看清 mod 效果。</summary>
        void ShowModImagePreview(string title, string path)
        {
            try
            {
                using (var img = Image.FromFile(path))
                {
                    var f = new Form();
                    f.Text = title + "  ·  " + Path.GetFileName(path);
                    f.StartPosition = FormStartPosition.CenterParent;
                    f.ClientSize = new Size(760, 580);
                    f.BackColor = Color.FromArgb(20, 22, 26);
                    f.MinimizeBox = false;

                    var box = new PictureBox();
                    box.Dock = DockStyle.Fill;
                    box.SizeMode = PictureBoxSizeMode.Zoom;
                    box.BackColor = Color.FromArgb(20, 22, 26);
                    box.Image = (Image)img.Clone();
                    f.Controls.Add(box);

                    f.ShowDialog(this);
                }
            }
            catch { }
        }

        /// <summary>一行两排：上面是名字，下面是说明；右侧大小 + 部署按钮。</summary>
        Control BuildModRow(RepoMod mod)
        {
            int rowWidth = Math.Max(600, _modRepoList.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 60);

            var row = new Panel();
            row.Margin = new Padding(0, 0, 0, 8);
        row.Size = new Size(rowWidth, 132);
            row.Margin = new Padding(0, 0, 0, 2);

            int textLeft = 4;
            try
            {
                Image image = LoadModImage(mod);
                if (image != null)
                {
                    var pic = new PictureBox();
                    pic.Location = new Point(4, 8);
                    pic.Size = new Size(168, 106);
                    pic.SizeMode = PictureBoxSizeMode.Zoom;
                    pic.BorderStyle = BorderStyle.FixedSingle;
                    pic.BackColor = Color.FromArgb(20, 22, 26);
                    pic.Cursor = Cursors.Hand;
                    pic.Image = image;
                    Image capturedImage = image;
                    string capturedName = mod.Name;
                    pic.Click += delegate { ShowModImageFrom(capturedName, capturedImage); };
                    row.Controls.Add(pic);
                    textLeft = 182;
                }
            }
            catch { textLeft = 4; }

            ModMeta meta = FindModMeta(mod.Name);

            // 第一行：mod 名称
            var name = new Label();
            name.Location = new Point(textLeft, 8);
            name.Size = new Size(rowWidth - textLeft - 210, 18);
            name.Text = mod.Name;
            name.Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
            name.ForeColor = Color.FromArgb(40, 44, 52);
            if (_conflictMods != null && _conflictMods.Contains(mod.Name))
            {
                name.ForeColor = Color.FromArgb(200, 40, 40);
                name.Text = mod.Name + "   ⚠ 与其他 mod 冲突";
            }
            row.Controls.Add(name);

            // 右上：文件大小
            var size = new Label();
            size.Location = new Point(rowWidth - 200, 8);
            size.Size = new Size(104, 18);
            size.Text = FormatBytes(mod.Bytes);
            size.TextAlign = ContentAlignment.MiddleRight;
            size.ForeColor = Color.Gray;
            row.Controls.Add(size);

            // 第二行：说明
            var desc = new Label();
            desc.Location = new Point(textLeft, 28);
            desc.Size = new Size(rowWidth - textLeft - 100, 46);
            desc.Text = DescribeModText(mod.Name);
            if (mod.Name.EndsWith(".wotmod", StringComparison.OrdinalIgnoreCase) && !WotmodHasMeta(mod.Name))
            {
                desc.Text = "【缺少 meta.xml，游戏不会加载这个包】" + desc.Text;
                desc.ForeColor = Color.FromArgb(190, 40, 40);
            }
            desc.ForeColor = Color.FromArgb(110, 114, 120);
            desc.Font = new Font(Font.FontFamily, 8.5f, FontStyle.Regular);
            row.Controls.Add(desc);

            // 第三行：作者
            var author = new Label();
            author.Location = new Point(textLeft, 80);
            author.Size = new Size(rowWidth - textLeft - 100, 16);
            author.Text = "作者：" + (meta != null && meta.Author.Length > 0 ? meta.Author : "佚名");
            author.ForeColor = Color.FromArgb(150, 154, 160);
            author.Font = new Font(Font.FontFamily, 8.25f, FontStyle.Regular);
            row.Controls.Add(author);

            var btn = new Button();
            btn.Size = new Size(76, 26);
            btn.Location = new Point(rowWidth - 96, 78);

            if (mod.Deployed)
            {
                btn.Text = _lang.T("modrepo.uninstall");
                btn.Enabled = true;
                btn.ForeColor = Color.FromArgb(170, 40, 40);
                var capturedMod = mod;
                btn.Click += delegate { UninstallSingleMod(capturedMod); };
            }
            else
            {
                btn.Text = _lang.T("modrepo.deploy");
                btn.ForeColor = Color.FromArgb(30, 110, 60);
                btn.Enabled = true;
                string captured = mod.Path;
                btn.Click += delegate { DeploySingleMod(captured); };
            }
            row.Controls.Add(btn);

            // 每条 mod 下面一条浅灰分割线
            row.Paint += delegate(object sender, PaintEventArgs pe)
            {
                using (var pen = new Pen(Color.FromArgb(228, 230, 235)))
                    pe.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
            };

            return row;
        }

        // ==================================================================
        /// <summary>把 mod 仓库里所有还没部署的 mod 一次性装上去。</summary>
        Button _btnModsOpen, _btnModsRepo, _btnModsDeployAll, _btnModsUninstall;
        Panel _modsDivider;

        /// <summary>列表高度跟着 mod 数量走，整页只留一条滚动条（不显示列表自己的小滚动条）。</summary>
        void RelayoutModsPage()
        {
            if (_modRepoList == null) return;
            int rows = _modRepoList.Controls.Count;
            int h = rows * 141 + 12;
            if (h < 300) h = 300;

            _modRepoList.AutoScroll = false;
            _modRepoList.Height = h;

            // 行宽按列表实际宽度重算一遍，保证右侧按钮不会被裁掉
            int rowW = Math.Max(400, _modRepoList.ClientSize.Width - 36);
            foreach (Control row in _modRepoList.Controls)
            {
                row.Width = rowW;
                foreach (Control ch in row.Controls)
                {
                    if (ch is Button) ch.Left = rowW - ch.Width - 24;
                }
            }

            // 按钮放上面，列表在下面
            int btnY = 96;
            if (_btnModsOpen != null) _btnModsOpen.Top = btnY;
            if (_btnModsRepo != null) _btnModsRepo.Top = btnY;
            if (_btnModsDeployAll != null) _btnModsDeployAll.Top = btnY;
            if (_btnModsUninstall != null) _btnModsUninstall.Top = btnY;
            if (_btnModsConflicts != null) _btnModsConflicts.Top = btnY;

            var parentCard = _modRepoList.Parent;
            if (_modsDivider != null && parentCard != null)
            {
                _modsDivider.Left = 16;
                _modsDivider.Top = btnY + 38;
                _modsDivider.Width = parentCard.Width - 32;
                _modsDivider.Height = 1;
                _modsDivider.BringToFront();
            }

            _modRepoList.Top = btnY + 44;
            int y = _modRepoList.Top + h + 8;

            if (_lblModRepoNote != null) _lblModRepoNote.Top = y;

            var card = _modRepoList.Parent;
            if (card != null)
            {
                card.Height = y + 42;
                var page = card.Parent as Panel;
                if (page != null)
                    page.AutoScrollMinSize = new Size(780, card.Height + 24);
            }
        }


        /// <summary>检测 mods\2.3.1.2 里的重复：同 meta id、同内部文件路径。</summary>
        void CheckModConflicts()
        {
            string dir = WotmodDir;
            if (dir == null || !Directory.Exists(dir))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var ids = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var files = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            int scanned = 0;

            foreach (string p in Directory.GetFiles(dir, "*.wotmod"))
            {
                scanned++;
                string name = Path.GetFileName(p);
                try
                {
                    using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                    {
                        foreach (var e in zip.Entries)
                        {
                            if (e.FullName.EndsWith("/")) continue;
                            string key = e.FullName.ToLowerInvariant();
                            if (key == "meta.xml")
                            {
                                using (var s = e.Open())
                                using (var ms = new MemoryStream())
                                {
                                    s.CopyTo(ms);
                                    string txt = Encoding.UTF8.GetString(ms.ToArray());
                                    var m = System.Text.RegularExpressions.Regex.Match(txt, "<id>([^<]+)</id>");
                                    if (m.Success)
                                    {
                                        string id = m.Groups[1].Value.Trim();
                                        if (!ids.ContainsKey(id)) ids[id] = new List<string>();
                                        ids[id].Add(name);
                                    }
                                }
                                continue;
                            }

                            if (!files.ContainsKey(key)) files[key] = new List<string>();
                            files[key].Add(name);
                        }
                    }
                }
                catch { }
            }

            var lines = new List<string>();
            foreach (var kv in ids)
                if (kv.Value.Count > 1)
                    lines.Add("同 ID [" + kv.Key + "]：" + string.Join("、", kv.Value.ToArray()));

            int fileConflicts = 0;
            foreach (var kv in files)
            {
                if (kv.Value.Count <= 1) continue;
                fileConflicts++;
                if (fileConflicts <= 10)
                    lines.Add("同文件 " + kv.Key + "：" + string.Join("、", kv.Value.ToArray()));
            }
            if (fileConflicts > 10) lines.Add("……还有 " + (fileConflicts - 10) + " 个重复文件");

            LogLine("mod 冲突检测：扫描 " + scanned + " 个，ID 冲突 " + ids.Count + "，文件冲突 " + fileConflicts);

            if (lines.Count == 0)
            {
                MessageBox.Show(this, "扫描了 " + scanned + " 个 mod，没有发现冲突。",
                    "冲突检测", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            MessageBox.Show(this, "扫描 " + scanned + " 个 mod，发现：\r\n\r\n" +
                string.Join("\r\n", lines.ToArray()),
                "冲突检测", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void DeployAllRepoMods()
        {
            string modsDir = WotmodDir;
            if (modsDir == null || !Directory.Exists(modsDir))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var mods = ScanModRepo();
            int ok = 0, fail = 0, skip = 0;
            foreach (var mod in mods)
            {
                if (mod.Deployed) { skip++; continue; }
                if (IsCrosshairMod(mod.Name)) { skip++; continue; }   // 准星包不自动部署
                try
                {
                    if (DeploySingleMod(mod.Path, true)) ok++; else fail++;
                }
                catch { fail++; }
            }

            Deployer.ClearWgpc(GameDir);
                RefreshModRepoList();
            LogLine(string.Format("一键部署全部 mod：成功 {0}，失败 {1}，已部署跳过 {2}", ok, fail, skip));
            _statusLabel.Text = string.Format("一键部署完成：成功 {0} 个，失败 {1} 个，跳过 {2} 个", ok, fail, skip);
        }

        // 部署
        // ==================================================================
        /// <summary>卸载一个 mod：把它在游戏目录里对应的 .wotmod 删掉。</summary>
        bool UninstallSingleMod(RepoMod mod, bool quiet = false)
        {
            string modsDir = WotmodDir;
            if (modsDir == null || !Directory.Exists(modsDir))
            {
                if (!quiet)
                    MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            string[] names = GetPayloadNames(mod);
            if (names.Length == 0 && mod.Kind == "wotmod") names = new string[] { mod.Name };
            if (names.Length == 0)
            {
                if (!quiet)
                    MessageBox.Show(this, _lang.T("modrepo.uninstallManual", mod.Name), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            int removed = 0;
            foreach (string name in names)
            {
                try
                {
                    string target = Path.Combine(modsDir, name);
                    if (File.Exists(target)) { File.Delete(target); removed++; }
                }
                catch (Exception ex)
                {
                    LogLine("卸载失败 " + name + "：" + ex.Message);
                }
            }

            Deployer.ClearWgpc(GameDir);
            RefreshModRepoList();
            if (_statusLabel != null)
                _statusLabel.Text = _lang.T("modrepo.uninstalled", mod.Name, removed);
            LogLine("卸载 mod：" + mod.Name + "（删除 " + removed + " 个文件）");
            return removed > 0;
        }

        /// <summary>卸载所有「不在 payload 里」的 mod（payload 是首次部署的基础 mod，不能动）。</summary>
        void UninstallAllOptionalMods()
        {
            string modsDir = WotmodDir;
            if (modsDir == null || !Directory.Exists(modsDir))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string payloadDir = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "payload"), "mods");
                payloadDir = Path.Combine(payloadDir, "2.3.1.2");
                if (Directory.Exists(payloadDir))
                    foreach (string f in Directory.GetFiles(payloadDir, "*.wotmod"))
                        keep.Add(Path.GetFileName(f));
            }
            catch { }

            var files = new List<string>();
            foreach (string f in Directory.GetFiles(modsDir, "*.wotmod"))
                if (!keep.Contains(Path.GetFileName(f))) files.Add(f);

            if (files.Count == 0)
            {
                MessageBox.Show(this, _lang.T("modrepo.nothingToUninstall"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this, _lang.T("modrepo.uninstallAllAsk", files.Count), _lang.T("dialog.warn"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            int removed = 0;
            foreach (string f in files)
            {
                try { File.Delete(f); removed++; }
                catch (Exception ex) { LogLine("卸载失败 " + Path.GetFileName(f) + "：" + ex.Message); }
            }

            RefreshModRepoList();
            if (_statusLabel != null) _statusLabel.Text = _lang.T("modrepo.uninstallAllDone", removed);
            LogLine("卸载全部可选 mod：删除 " + removed + " 个文件");
        }


        bool DeploySingleMod(string path, bool quiet = false)
        {
            string modsDir = WotmodDir;
            if (modsDir == null)
            {
                if (!quiet)
                    MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            string label = Path.GetFileName(path);
            try
            {
                Directory.CreateDirectory(modsDir);

                // 准星只能有一个：部署新的之前先把旧的删掉
                try
                {
                    string incoming = Path.GetFileName(path);
                    if (incoming.IndexOf("准星", StringComparison.Ordinal) >= 0)
                    {
                        foreach (string old in Directory.GetFiles(modsDir, "*准星*.wotmod"))
                        {
                            if (!string.Equals(Path.GetFileName(old), incoming, StringComparison.OrdinalIgnoreCase))
                            {
                                File.Delete(old);
                                LogLine("准星互斥：卸载旧的 " + Path.GetFileName(old));
                            }
                        }
                    }
                }
                catch { }
                int copied = 0;

                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".wotmod")
                {
                    File.Copy(path, Path.Combine(modsDir, Path.GetFileName(path)), true);
                    copied = 1;
                }
                else if (ext == ".zip")
                {
                    using (var archive = ZipFile.OpenRead(path))
                    {
                        foreach (var entry in archive.Entries)
                        {
                            if (!entry.FullName.EndsWith(".wotmod", StringComparison.OrdinalIgnoreCase))
                                continue;
                            string target = Path.Combine(modsDir, Path.GetFileName(entry.FullName));
                            DeleteIfExists(target);
                            entry.ExtractToFile(target, true);
                            copied++;
                        }
                    }
                }
                else if (ext == ".rar")
                {
                    string exe = FindExtractor();
                    if (exe == null)
                    {
                        if (!quiet)
                            MessageBox.Show(this, _lang.T("modrepo.need7z"), _lang.T("dialog.warn"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return false;
                    }
                    copied = ExtractRarWotmods(exe, path, modsDir);
                }

                RefreshModRepoList();

                if (copied > 0)
                {
                    Deployer.ClearWgpc(GameDir);
                    _statusLabel.Text = _lang.T("modrepo.done", label, copied);
                    return true;
                }

                if (!quiet)
                    MessageBox.Show(this, _lang.T("modrepo.empty", label), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                if (!quiet)
                    MessageBox.Show(this, _lang.T("modrepo.failed", label, ex.Message),
                        _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        static void DeleteIfExists(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        int ExtractRarWotmods(string exe, string archivePath, string modsDir)
        {
            string temp = Path.Combine(Path.GetTempPath(), "oh2_modrepo_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            int copied = 0;
            try
            {
                // 7z: e 解到目录；WinRAR: x 解到目录。两者都支持 *.wotmod 过滤
                RunExtractor(exe, "e -y -o\"" + temp + "\" \"" + archivePath + "\" *.wotmod");

                foreach (string file in Directory.GetFiles(temp, "*.wotmod", SearchOption.AllDirectories))
                {
                    string target = Path.Combine(modsDir, Path.GetFileName(file));
                    DeleteIfExists(target);
                    File.Copy(file, target, true);
                    copied++;
                }
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
            return copied;
        }

        void OnPickModSource()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = _lang.T("modrepo.pickSource");
                if (!string.IsNullOrEmpty(_settings.ModSource) && Directory.Exists(_settings.ModSource))
                    dialog.SelectedPath = _settings.ModSource;

                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                _settings.ModSource = dialog.SelectedPath;
                _settings.Save();
                RefreshModRepoList();
            }
        }
    }
}
