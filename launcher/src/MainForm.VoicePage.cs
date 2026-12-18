// MainForm.VoicePage.cs - 语音配置页
//
// 流程：
//   1. 点「刷新乘员」→ 往游戏目录写 oh2_crew_export.req
//   2. 游戏内 mod 导出 oh2_crew_list.json（乘员 + 可选语音组）
//   3. 筛选/选中乘员 → 选语音组 → 点「应用」→ 写 oh2_crew_set.json
//   4. mod 调 recruits.applySpecialCrew 把那台车的车长换成该语音组

using System;
using System.Collections;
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
        class CrewEntry
        {
            public int InvID;
            public int Vehicle;
            public int NationID;
            public string Name = "";
            public string NameCn = "";
            public string Role = "";
            public string Nation = "";
            public string VehicleName = "";
            public bool Female;

            public string DisplayName { get { return NameCn.Length > 0 ? NameCn : Name; } }

            public override string ToString()
            {
                return DisplayName + "（" + Role + (Female ? "，女" : "") + 
                    (VehicleName.Length > 0 ? "，" + VehicleName : "") + "）";
            }
        }

        class VoiceGroup
        {
            public string Name = "";
            public string Tag = "";
            public string Lang = "其他";
            public string Sex = "未知";
            public string Style = "未分类";
            public bool HasVoice = true;
            public string Desc = "";
            public bool Applyable = true;
            public string GamePath = "";
            public override string ToString()
            {
                string head = HasVoice ? Name : Name + "（无语音包）";
                if (!string.IsNullOrEmpty(GamePath)) head += "    · " + GamePath;
                return head;
            }
        }

        List<CrewEntry> _crew;
        ToolTip _voicePathTip;

        class VoiceMap
        {
            public string Mode = "";
            public string Folder = "";
            public string Label = "";
        }

        List<VoiceMap> _voiceMaps;

        string VoiceMapPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "voice_maps.json"); }
        }

        /// <summary>按 _voiceMaps 重写松散 XML；没有映射就删掉文件。</summary>
        void WriteLooseFromMaps()
        {
            string root = GameDir;
            if (string.IsNullOrEmpty(root)) return;

            string dir = Path.Combine(root, Path.Combine("res_mods", Path.Combine("2.3.1.2",
                Path.Combine("gui", "soundModes"))));
            string file = Path.Combine(dir, "main_sound_modes.xml");

            try
            {
                if (_voiceMaps == null || _voiceMaps.Count == 0)
                {
                    if (File.Exists(file)) File.Delete(file);
                    return;
                }

                string template = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "sound_modes_base.xml");
                if (!File.Exists(template)) return;

                string xml = File.ReadAllText(template, Encoding.UTF8);
                foreach (var m in _voiceMaps)
                    xml = PatchSoundMode(xml, ResolveModeName(xml, m.Mode) ?? m.Mode,
                        m.Folder, m.Folder + "/voiceover.bnk");

                Directory.CreateDirectory(dir);
                File.WriteAllText(file, xml, new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>双击底部列表：删掉这条映射。</summary>
        void DeleteSelectedMap()
        {
            try
            {
                LoadVoiceMaps();
                int idx = _mapList.SelectedIndex;
                if (_voiceMaps.Count == 0 || idx < 0 || idx >= _voiceMaps.Count) return;

                string what = _voiceMaps[idx].Label;
                if (MessageBox.Show(this, "删掉这条映射？\r\n\r\n" + what, "语音映射",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;

                _voiceMaps.RemoveAt(idx);
                SaveVoiceMaps();
                WriteLooseFromMaps();
                FillMapList();
                LogLine("已删除语音映射：" + what);
            }
            catch { }
        }

        string VoiceUiPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "voice_ui.txt"); }
        }

        void SaveVoiceUiState()
        {
            try
            {
                var g = _crewList == null ? null : _crewList.SelectedItem as VoiceGroup;
                var v = _voiceList == null ? null : _voiceList.SelectedItem as VoiceGroup;
                string mode = g == null ? "" : SoundModeName(g.Tag);
                string voice = v == null ? "" : v.Name;
                File.WriteAllText(VoiceUiPath, mode + "\n" + voice, new UTF8Encoding(false));
            }
            catch { }
        }

        string[] LoadVoiceUiState()
        {
            try
            {
                if (!File.Exists(VoiceUiPath)) return null;
                string[] lines = File.ReadAllLines(VoiceUiPath, Encoding.UTF8);
                if (lines.Length >= 2) return lines;
            }
            catch { }
            return null;
        }

        void FillMapList()
        {
            if (_mapList == null) return;
            try
            {
                LoadVoiceMaps();
                _mapList.BeginUpdate();
                _mapList.Items.Clear();
                if (_voiceMaps.Count == 0)
                {
                    _mapList.Items.Add("（还没有映射。左边选乘员组，右边选语音，点「语音制作」）");
                }
                else
                {
                    foreach (var m in _voiceMaps)
                    {
                        string label = m.Label.Length > 0 ? m.Label : m.Mode;
                        _mapList.Items.Add(label + "    [" + m.Mode + " -> " + m.Folder + "]");
                    }
                }
                _mapList.EndUpdate();
            }
            catch { }
        }

        void LoadVoiceMaps()
        {
            if (_voiceMaps != null) return;
            _voiceMaps = new List<VoiceMap>();
            try
            {
                string path = VoiceMapPath;
                if (!File.Exists(path)) return;

                var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                var arr = root == null ? null : (root.ContainsKey("maps") ? root["maps"] as IList : null);
                if (arr == null) return;

                foreach (var item in arr)
                {
                    var d = item as IDictionary<string, object>;
                    if (d == null) continue;
                    var m = new VoiceMap();
                    m.Mode = Convert.ToString(d.ContainsKey("mode") ? d["mode"] : "");
                    m.Folder = Convert.ToString(d.ContainsKey("folder") ? d["folder"] : "");
                    m.Label = Convert.ToString(d.ContainsKey("label") ? d["label"] : "");
                    if (m.Mode.Length > 0) _voiceMaps.Add(m);
                }
            }
            catch { }
        }

        void SaveVoiceMaps()
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("{\"maps\":[");
                for (int i = 0; i < _voiceMaps.Count; i++)
                {
                    var m = _voiceMaps[i];
                    if (i > 0) sb.Append(',');
                    sb.Append("{\"mode\":\"" + m.Mode.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\",");
                    sb.Append("\"folder\":\"" + m.Folder.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\",");
                    sb.Append("\"label\":\"" + m.Label.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"}");
                }
                sb.Append("]}");
                File.WriteAllText(VoiceMapPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        List<VoiceGroup> _voiceGroups;
        ListBox _crewList, _voiceList, _mapList;
        ComboBox _voiceCombo, _crewNation, _crewRole, _crewGender;
        ComboBox _voiceLang, _voiceSex, _voiceStyle, _voiceHas;
        TextBox _voiceSearch;
        Label _voiceDesc;
        TextBox _crewSearch, _voiceDetail;
        Label _voiceStatus;
        static Dictionary<string, string> _crewNameMap;
        readonly Dictionary<string, Image> _crewAvatarCache = new Dictionary<string, Image>();

        Panel BuildVoicePage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.voice", 0, 0, width, 660);

            var btnRefresh = new Button();
            btnRefresh.Location = new Point(16, 40);
            btnRefresh.Size = new Size(110, 28);
            btnRefresh.Text = _lang.T("voice.refresh");
            btnRefresh.Click += delegate { RequestCrewExport(); };
            card.Controls.Add(btnRefresh);

            _voiceStatus = AddRawLabel(card, _lang.T("voice.hint"), 136, 44, width - 160, Color.Gray, null);

            // ---- 左：乘员组 ----
            var lblLeft = AddRawLabel(card, "乘员组（有独立语音）", 16, 74, 320, Color.FromArgb(90, 90, 96), null);
            lblLeft.Height = 20;

            _crewSearch = new TextBox();
            _crewSearch.Location = new Point(16, 96);
            _crewSearch.Size = new Size(320, 23);
            _crewSearch.TextChanged += delegate { FillCrew(); };
            card.Controls.Add(_crewSearch);

            _crewList = new ListBox();
            _crewList.Location = new Point(16, 126);
            _crewList.Size = new Size(320, 316);
            _crewList.IntegralHeight = false;
            _crewList.ItemHeight = 22;
            _crewList.SelectedIndexChanged += delegate { ShowCrewInfo(); SaveVoiceUiState(); };
            card.Controls.Add(_crewList);

            // ---- 中间竖线 ----
            var divider = new Panel();
            divider.Location = new Point(348, 74);
            divider.Size = new Size(1, 400);
            divider.BackColor = Color.FromArgb(210, 210, 214);
            card.Controls.Add(divider);

            // ---- 右：语音组 ----
            var lblRight = AddRawLabel(card, "语音组", 364, 74, 200, Color.FromArgb(90, 90, 96), null);
            lblRight.Height = 20;

            _voiceSearch = new TextBox();
            _voiceSearch.Location = new Point(364, 96);
            _voiceSearch.Size = new Size(180, 23);
            _voiceSearch.TextChanged += delegate { FillVoiceGroups(); };
            card.Controls.Add(_voiceSearch);

            _voiceLang = AddFilterBox(card, 552, 96, 88);
            _voiceSex = AddFilterBox(card, 646, 96, 114);
            _voiceStyle = AddFilterBox(card, 364, 124, 140);

            _voiceLang.Items.AddRange(new object[] { "语种：全部", "中文", "俄语", "英语", "德语", "法语", "日语", "其他" });
            _voiceSex.Items.AddRange(new object[] { "性别：全部", "男", "女", "未知" });
            _voiceStyle.Items.AddRange(new object[] { "风格：全部", "卡通", "动漫", "影视", "粗犷", "阴柔", "未分类" });
            _voiceLang.SelectedIndex = 0;
            _voiceSex.SelectedIndex = 0;
            _voiceStyle.SelectedIndex = 0;

            _voiceLang.SelectedIndexChanged += delegate { FillVoiceGroups(); };
            _voiceSex.SelectedIndexChanged += delegate { FillVoiceGroups(); };
            _voiceStyle.SelectedIndexChanged += delegate { FillVoiceGroups(); };

            _voiceList = new ListBox();
            _voiceList.Location = new Point(364, 154);
            _voiceList.Size = new Size(396, 214);
            _voiceList.IntegralHeight = false;
            _voiceList.ItemHeight = 22;
            _voiceList.SelectedIndexChanged += delegate { UpdateVoiceDesc(); SaveVoiceUiState(); };
            card.Controls.Add(_voiceList);

            _voiceDesc = AddRawLabel(card, "", 364, 374, 396, Color.FromArgb(90, 90, 96), null);
            _voiceDesc.AutoSize = false;
            _voiceDesc.Height = 36;

            var btnListen = new Button();
            btnListen.Location = new Point(364, 414);
            btnListen.Size = new Size(88, 32);
            btnListen.Text = _lang.T("voice.listen");
            btnListen.Click += delegate { PlayVoicePreview(); };
            card.Controls.Add(btnListen);
            _btnVoiceListen = btnListen;

            var btnAllClips = new Button();
            btnAllClips.Location = new Point(458, 414);
            btnAllClips.Size = new Size(100, 32);
            btnAllClips.Text = _lang.T("voice.allClips");
            btnAllClips.Click += delegate { ShowAllVoiceClips(); };
            card.Controls.Add(btnAllClips);

            var btnApply = new Button();
            btnApply.Location = new Point(564, 414);
            btnApply.Size = new Size(96, 32);
            btnApply.Text = _lang.T("voice.apply");
            btnApply.Click += delegate { ApplyVoice(); ToastSaved("语音配置"); };
            card.Controls.Add(btnApply);
            _btnVoiceApply = btnApply;

            var btnProbe = new Button();
            btnProbe.Location = new Point(666, 414);
            btnProbe.Size = new Size(94, 32);
            btnProbe.Text = _lang.T("voice.probe");
            btnProbe.Click += delegate { RunVoiceProbe(); };
            card.Controls.Add(btnProbe);

            // ---- 底部：已制作的映射（直接显示，不用点） ----
            var lblMaps = AddRawLabel(card, "已制作的语音映射（双击可删除）", 16, 448, 400, Color.FromArgb(90, 90, 96), null);
            lblMaps.Height = 20;

            _mapList = new ListBox();
            _mapList.Location = new Point(16, 470);
            _mapList.Size = new Size(744, 76);
            _mapList.IntegralHeight = false;
            _mapList.ItemHeight = 20;
            _mapList.DoubleClick += delegate { DeleteSelectedMap(); };
            card.Controls.Add(_mapList);

            _voicePathTip = new ToolTip();
            _voicePathTip.InitialDelay = 1000;
            _voicePathTip.ReshowDelay = 200;
            _voicePathTip.AutoPopDelay = 20000;
            _voicePathTip.ShowAlways = true;
            AttachVoicePathTip(_crewList);
            AttachVoicePathTip(_voiceList);

            _voiceCard = card;
            FillMapList();
            page.Resize += delegate { ResizeVoiceLayout(); };

            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(780, 680);

            page.VisibleChanged += delegate { if (page.Visible) LoadCrew(); };
            LoadCrew();

            return page;
        }

        string GameDir
        {
            get
            {
                string root = GameRootOrNull();
                if (string.IsNullOrEmpty(root) && _settings != null &&
                    !string.IsNullOrEmpty(_settings.GamePath) && Directory.Exists(_settings.GamePath))
                    root = _settings.GamePath;
                return root;
            }
        }

        void RequestCrewExport()
        {
            string root = GameDir;
            if (string.IsNullOrEmpty(root))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                File.WriteAllText(Path.Combine(root, "oh2_crew_export.req"), "1", new UTF8Encoding(false));
                _voiceStatus.Text = _lang.T("voice.requested");
                LogLine("已请求导出乘员名单");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void LoadCrew()
        {
            _crew = new List<CrewEntry>();
            _voiceGroups = new List<VoiceGroup>();

            string root = GameDir;
            string path = string.IsNullOrEmpty(root) ? null : Path.Combine(root, "oh2_crew_list.json");
            if (path == null || !File.Exists(path))
            {
                if (_voiceStatus != null) _voiceStatus.Text = _lang.T("voice.hint");
                FillVoiceFilters();
                FillCrew();
                return;
            }

            try
            {
                var rootObj = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                if (rootObj == null) { FillVoiceFilters(); FillCrew(); return; }

                object crewObj, groupsObj;
                if (rootObj.TryGetValue("crew", out crewObj))
                {
                    foreach (object row in (crewObj as IEnumerable) ?? new object[0])
                    {
                        var d = row as IDictionary<string, object>;
                        if (d == null) continue;
                        var c = new CrewEntry();
                        c.InvID = TBInt(d, "invID");
                        c.Vehicle = TBInt(d, "vehicle");
                        c.NationID = TBInt(d, "nationID");
                        c.Name = TBStr(d, "name");
                        c.Female = TBStr(d, "isFemale") == "True" || TBStr(d, "isFemale") == "true";
                        c.Role = RoleName(TBStr(d, "role"));
                        c.Nation = NationName(c.NationID);
                        if (c.Name.Length == 0) c.Name = _lang.T("voice.unnamed");
                        c.NameCn = TranslateCrewName(c.Name);
                        c.VehicleName = VehicleNameOf(TBInt(d, "vehicleTypeID"));
                        _crew.Add(c);
                    }
                }

                if (rootObj.TryGetValue("groups", out groupsObj))
                {
                    foreach (object row in (groupsObj as IEnumerable) ?? new object[0])
                    {
                        var d = row as IDictionary<string, object>;
                        if (d == null) continue;
                        var g = new VoiceGroup();
                        g.Name = TBStr(d, "name");
                        g.Tag = TBStr(d, "tag");
                        if (g.Name.Length > 0) _voiceGroups.Add(g);
                    }
                }
            }
            catch { }

            LoadVoiceMeta();

            FillVoiceGroups();

            FillVoiceFilters();
            FillCrew();
        }

        void FillVoiceFilters()
        {
            if (_crewNation == null) return;

            _crewNation.Items.Clear();
            _crewNation.Items.Add(_lang.T("tankbook.all"));
            var nations = new SortedSet<string>();
            foreach (var c in _crew) nations.Add(c.Nation);
            foreach (string n in nations) _crewNation.Items.Add(n);
            _crewNation.SelectedIndex = 0;

            _crewRole.Items.Clear();
            _crewRole.Items.Add(_lang.T("tankbook.all"));
            var roles = new SortedSet<string>();
            foreach (var c in _crew) roles.Add(c.Role);
            foreach (string r in roles) _crewRole.Items.Add(r);
            _crewRole.SelectedIndex = 0;

            if (_crewGender != null)
            {
                _crewGender.Items.Clear();
                _crewGender.Items.Add(_lang.T("tankbook.all"));
                _crewGender.Items.Add(_lang.T("voice.male"));
                _crewGender.Items.Add(_lang.T("voice.female"));
                _crewGender.SelectedIndex = 0;
            }
        }


        static readonly Dictionary<string, string> _builtInVoiceNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Custom_zh_CN_Guan_Yu", "关羽（游戏内置）" },
            { "HW25_zh_CN_FullCrewCN", "通用中文乘员（游戏内置）" },
            { "HW25_zh_CN_DaKun", "大坤（游戏内置）" },
            { "HW25_zh_CN_LuJun", "陆钧（游戏内置）" },
            { "HW25_zh_CN_Titi", "Titi（游戏内置）" },
            { "HW25_zh_CN_Panchezhang", "潘车长（游戏内置）" },
            { "HW22_zh_CN_crew", "中文乘员组（游戏内置）" },
            { "sabaton", "Sabaton 乐队（游戏内置）" },
            { "gup_crew_25_hippo_cn", "河马乘员（游戏内置）" },
            { "gup_erwin_cn", "埃尔温（游戏内置）" },
            { "YHA_cn_CN", "YHA 中文（游戏内置）" }
        };

        /// <summary>游戏包里存在、但导出名单没列的语音（关羽、通用中文、Sabaton 等）。</summary>
        void AddBuiltInVoiceGroups(HashSet<string> used)
        {
            if (_voiceIndex == null) return;

            var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in _voiceGroups) if (!string.IsNullOrEmpty(g.Tag)) have.Add(g.Tag);

            var added = new List<VoiceGroup>();
            foreach (var kv in _voiceIndex)
            {
                if (used != null && used.Contains(kv.Value)) continue;

                string key = kv.Key;
                bool builtIn = key.Contains("zhcn") || key.Contains("custom") || key.Contains("cncn") ||
                               key.Contains("sabaton") || key.Contains("gup");
                if (!builtIn) continue;

                string folder = FolderOfBank(kv.Value);
                if (string.IsNullOrEmpty(folder) || have.Contains(folder)) continue;

                string label;
                if (!_builtInVoiceNames.TryGetValue(folder, out label))
                    label = folder + "（游戏内置）";

                var g = new VoiceGroup();
                g.Name = label;
                g.Tag = folder;
                g.HasVoice = true;
                g.Style = "内置";
                g.Lang = (folder.IndexOf("zh_cn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          folder.IndexOf("_cn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          folder.IndexOf("CN", StringComparison.Ordinal) >= 0) ? "中文" : "英语";
                g.Sex = "未知";
                g.Desc = label + "，直接来自游戏资源包（仅试听，应用需要游戏里有对应乘员组）";
                g.Applyable = false;
                int bar = kv.Value.LastIndexOf('|');
                g.GamePath = (bar >= 0 ? kv.Value.Substring(bar + 1) : kv.Value).Replace('\\', '/');
                added.Add(g);
                have.Add(folder);
            }

            if (added.Count > 0)
            {
                _voiceGroups.AddRange(added);
                LogLine("语音：补充游戏内置语音组 " + added.Count + " 个");
            }
        }

        static string FolderOfBank(string source)
        {
            try
            {
                int p = source.LastIndexOf('/');
                if (p <= 0) return "";
                string folder = source.Substring(0, p);
                int q = folder.LastIndexOf('/');
                return q >= 0 ? folder.Substring(q + 1) : folder;
            }
            catch { return ""; }
        }

        void LoadVoiceMeta()
        {
            try
            {
                string path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "voices_meta.json");
                if (!File.Exists(path)) return;

                var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                if (root == null) return;

                foreach (var g in _voiceGroups)
                {
                    IDictionary<string, object> d = null;
                    object row;
                    if (!string.IsNullOrEmpty(g.Tag) && root.TryGetValue(g.Tag, out row)) d = row as IDictionary<string, object>;
                    if (d == null && root.TryGetValue(g.Name, out row)) d = row as IDictionary<string, object>;
                    if (d == null) continue;

                    g.Lang = TBStr(d, "lang");
                    g.Sex = TBStr(d, "sex");
                    g.Style = TBStr(d, "style");
                    g.Desc = TBStr(d, "desc");
                    object hv;
                    if (d.TryGetValue("has", out hv)) g.HasVoice = Convert.ToBoolean(hv);
                }
            }
            catch { }

            // 用真实存在的 bnk 校正「是否已有语音」和语种
            string root2 = GameDir;
            var usedBanks = new HashSet<string>();
            if (!string.IsNullOrEmpty(root2))
            {
                foreach (var g in _voiceGroups)
                {
                    string bnk = FindVoiceBankEntry(root2, g.Tag, g.Name);
                    g.HasVoice = bnk != null;
                if (bnk != null)
                {
                    int bar = bnk.LastIndexOf('|');
                    g.GamePath = (bar >= 0 ? bnk.Substring(bar + 1) : bnk).Replace('\\', '/');
                }
                    if (bnk != null)
                    {
                        usedBanks.Add(bnk);
                        string low = bnk.ToLowerInvariant();
                        if (low.Contains("_ru_") || low.Contains("/ru")) g.Lang = "俄语";
                        else if (low.Contains("_en_")) g.Lang = "英语";
                        else if (low.Contains("_zh_") || low.Contains("_cn_")) g.Lang = "中文";
                        else if (low.Contains("_de_")) g.Lang = "德语";
                        else if (low.Contains("_fr_")) g.Lang = "法语";
                        else if (low.Contains("_ja_")) g.Lang = "日语";
                    }
                }

                AddBuiltInVoiceGroups(usedBanks);
            }
        }

        string VoiceFilterValue(ComboBox box, string prefix)
        {
            if (box == null || box.SelectedIndex <= 0) return null;
            string s = Convert.ToString(box.SelectedItem);
            int p = s.IndexOf('：');
            return p >= 0 ? s.Substring(p + 1) : s;
        }

        bool VoicePassFilters(VoiceGroup g, string needle)
        {
            string lang = VoiceFilterValue(_voiceLang, "语种");
            string sex = VoiceFilterValue(_voiceSex, "性别");
            string style = VoiceFilterValue(_voiceStyle, "风格");
            string has = VoiceFilterValue(_voiceHas, "语音");

            if (!g.HasVoice) return false;   // 本机没有语音包的组直接不列出
            if (lang != null && lang != "全部" && g.Lang != lang) return false;
            if (sex != null && sex != "全部" && g.Sex != sex) return false;
            if (style != null && style != "全部" && g.Style != style) return false;

            if (!string.IsNullOrEmpty(needle) &&
                g.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                (g.Tag ?? "").IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                (g.Desc ?? "").IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                return false;
            return true;
        }

        void UpdateVoiceDesc()
        {
            if (_voiceDesc == null) return;
            var g = _voiceList == null ? null : _voiceList.SelectedItem as VoiceGroup;
            if (g == null) { _voiceDesc.Text = ""; return; }

            var parts = new List<string>();
            if (!string.IsNullOrEmpty(g.Lang) && g.Lang != "其他") parts.Add(g.Lang);
            if (!string.IsNullOrEmpty(g.Sex) && g.Sex != "未知") parts.Add(g.Sex + "声");
            if (!string.IsNullOrEmpty(g.Style) && g.Style != "未分类") parts.Add(g.Style + "风格");
            parts.Add(g.HasVoice ? "本机已有语音包" : "本机缺少该语音包");

            string styleText;
            switch (g.Style)
            {
                case "粗犷": styleText = "声音雄厚低沉，炮火里听着带劲"; break;
                case "阴柔": styleText = "声音柔和偏轻，适合安静打法"; break;
                case "卡通": styleText = "卡通风格，语气夸张带喜感"; break;
                case "动漫": styleText = "动漫风格，语调年轻化"; break;
                case "影视": styleText = "影视联动风格，有角色感"; break;
                default: styleText = "标准军用语音"; break;
            }

            string head = "";
            if (!string.IsNullOrEmpty(g.Lang) && g.Lang != "其他") head += g.Lang;
            if (!string.IsNullOrEmpty(g.Sex) && g.Sex != "未知") head += (head.Length > 0 ? "" : "") + g.Sex + "声";
            if (head.Length == 0) head = "语音组 " + g.Name;

            _voiceDesc.Text = head + "，" + styleText + "；" +
                              (g.HasVoice ? (g.Applyable ? "可试听、可应用到乘员" : "可试听；应用到乘员需要游戏里有对应乘员组") : "本机缺少该语音包");
        }


        int UsableVoiceCount()
        {
            if (_voiceGroups == null) return 0;
            int n = 0;
            foreach (var g in _voiceGroups) if (g.HasVoice) n++;
            return n;
        }


        /// <summary>鼠标停 1 秒，气泡显示完整游戏内路径。</summary>
        void AttachVoicePathTip(ListBox list)
        {
            if (list == null || _voicePathTip == null) return;
            int lastIndex = -1;

            list.MouseMove += delegate(object s, MouseEventArgs e)
            {
                int idx = list.IndexFromPoint(e.Location);
                if (idx == lastIndex) return;
                lastIndex = idx;

                string text = "";
                if (idx >= 0 && idx < list.Items.Count)
                {
                    var g = list.Items[idx] as VoiceGroup;
                    if (g != null && !string.IsNullOrEmpty(g.GamePath)) text = g.GamePath;
                }
                _voicePathTip.SetToolTip(list, text);
            };

            list.MouseLeave += delegate
            {
                lastIndex = -1;
                _voicePathTip.SetToolTip(list, "");
            };
        }

        void FillVoiceGroups()
        {
            if (_voiceList == null) return;

            string needle = _voiceSearch == null ? "" : _voiceSearch.Text.Trim();
            var keep = _voiceList.SelectedItem as VoiceGroup;

            _voiceList.BeginUpdate();
            _voiceList.Items.Clear();
            foreach (var g in _voiceGroups)
                if (VoicePassFilters(g, needle)) _voiceList.Items.Add(g);
            _voiceList.EndUpdate();

            int idx = keep == null ? -1 : _voiceList.Items.IndexOf(keep);
            if (idx < 0 && _voiceList.Items.Count > 0)
            {
                idx = 0;
                var uiState = LoadVoiceUiState();
                if (uiState != null && uiState.Length >= 2)
                {
                    for (int i = 0; i < _voiceList.Items.Count; i++)
                    {
                        var item = _voiceList.Items[i] as VoiceGroup;
                        if (item != null && item.Name == uiState[1]) { idx = i; break; }
                    }
                }
            }
            _voiceList.SelectedIndex = idx;
            UpdateVoiceDesc();
        }

        void FilterVoiceCombo(string text)
        {
            if (_voiceList == null || _voiceGroups == null) return;

            string needle = (text ?? "").Trim();
            string current = needle;

            _voiceList.BeginUpdate();
            _voiceList.Items.Clear();
            foreach (var g in _voiceGroups)
            {
                if (!VoicePassFilters(g, needle)) continue;
                _voiceCombo.Items.Add(g);
            }
            _voiceList.EndUpdate();

            _voiceCombo.Text = current;
            _voiceCombo.SelectionStart = current.Length;
        }
        void FillCrew()
        {
            if (_crewList == null || _voiceGroups == null) return;

            string needle = _crewSearch == null ? "" : _crewSearch.Text.Trim();

            int shown = 0;
            _crewList.BeginUpdate();
            _crewList.Items.Clear();
            foreach (var g in _voiceGroups)
            {
                if (string.IsNullOrEmpty(g.Tag) || !g.HasVoice) continue;
                if (needle.Length > 0 &&
                    g.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (g.Tag ?? "").IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                _crewList.Items.Add(g);
                shown++;
            }
            _crewList.EndUpdate();

            var uiState = LoadVoiceUiState();
            if (_crewList.Items.Count > 0 && _crewList.SelectedIndex < 0)
            {
                int want = -1;
                if (uiState != null)
                {
                    for (int i = 0; i < _crewList.Items.Count; i++)
                    {
                        var item = _crewList.Items[i] as VoiceGroup;
                        if (item != null && SoundModeName(item.Tag) == uiState[0]) { want = i; break; }
                    }
                }
                _crewList.SelectedIndex = want >= 0 ? want : 0;
            }

            if (_voiceStatus != null)
                _voiceStatus.Text = _lang.T("voice.loaded", shown, UsableVoiceCount());
        }

        static string RoleName(string role)
        {
            switch ((role ?? "").Trim())
            {
                case "commander": return "车长";
                case "driver": return "驾驶员";
                case "gunner": return "炮手";
                case "loader": return "装填手";
                case "radioman": return "通讯兵";
                default: return role;
            }
        }

        static string NationName(int id)
        {
            switch (id)
            {
                case 0: return "苏联";
                case 1: return "德国";
                case 2: return "美国";
                case 3: return "中国";
                case 4: return "法国";
                case 5: return "英国";
                case 6: return "日本";
                case 7: return "捷克斯洛伐克";
                case 8: return "瑞典";
                case 9: return "波兰";
                case 10: return "意大利";
                default: return "国家" + id;
            }
        }

        void ShowCrewInfo()
        {
            if (_voiceDetail == null) return;
            var g = _crewList == null ? null : _crewList.SelectedItem as VoiceGroup;
            if (g == null) { _voiceDetail.Text = ""; return; }

            var sb = new StringBuilder();
            sb.AppendLine(g.Name);
            sb.AppendLine(new string('-', 36));
            if (!string.IsNullOrEmpty(g.Tag)) sb.AppendLine("语音标签：" + g.Tag);
            sb.AppendLine("语种：" + g.Lang + "    性别：" + g.Sex + "    风格：" + g.Style);
            if (!string.IsNullOrEmpty(g.Desc)) sb.AppendLine(g.Desc);
            sb.AppendLine();
            sb.AppendLine("左侧选中要改的乘员组，右侧选中要换成的语音，");
            sb.AppendLine("点「语音制作」会生成一个 mod，装进游戏后生效。");
            _voiceDetail.Text = sb.ToString();
        }

        /// <summary>把这个语音组里的全部语音列出来，随便挑着听。</summary>
        void ShowAllVoiceClips()
        {
            string root = GameDir;
            var g = _voiceList == null ? null : _voiceList.SelectedItem as VoiceGroup;
            if (string.IsNullOrEmpty(root) || g == null)
            {
                MessageBox.Show(this, _lang.T("voice.pickFirst"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Cursor = Cursors.WaitCursor;
            List<byte[]> all = null;
            try
            {
                string entry = FindVoiceBankEntry(root, g.Tag, g.Name);
                byte[] bnk = entry == null ? null : ReadVoiceBank(root, entry);
                all = ExtractAllWems(bnk);
            }
            catch { }
            finally { Cursor = Cursors.Default; }

            // 1 KB 的碎片（呼吸、电流声之类）不显示
            var wems = new List<byte[]>();
            var numbers = new List<int>();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Length < 2048) continue;
                    wems.Add(all[i]);
                    numbers.Add(i + 1);
                }
            }

            if (wems.Count == 0)
            {
                MessageBox.Show(this, _lang.T("voice.noClips"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var f = new Form();
            f.Text = g.Name + "  ·  " + wems.Count + " 句";
            f.StartPosition = FormStartPosition.CenterParent;
            f.ClientSize = new Size(480, 540);
            f.MinimizeBox = false;

            var list = new ListBox();
            list.Location = new Point(12, 12);
            list.Size = new Size(456, 380);
            list.IntegralHeight = false;
            for (int i = 0; i < wems.Count; i++)
                list.Items.Add(_lang.T("voice.clipItem", numbers[i], Math.Max(1, wems[i].Length / 1024)));
            f.Controls.Add(list);

            var lbl = new Label();
            lbl.Location = new Point(12, 398);
            lbl.Size = new Size(456, 20);
            lbl.ForeColor = Color.Gray;
            lbl.Text = _lang.T("voice.clipHint");
            f.Controls.Add(lbl);

            var playIndex = new int[] { -1 };
            bool[] continuous = new bool[] { false };

            Action<int> playAt = delegate(int pos)
            {
                if (pos < 0 || pos >= wems.Count) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    string wav = ConvertWemToWav(wems[pos], g.Tag + "_" + numbers[pos]);
                    if (wav != null) PlayAudio(wav);
                    lbl.Text = wav == null ? _lang.T("voice.clipFail")
                        : _lang.T("voice.clipPlaying", numbers[pos]);
                }
                catch (Exception ex) { lbl.Text = ex.Message; }
                finally { Cursor = Cursors.Default; }
            };

            var btnPlay = new Button();
            btnPlay.Location = new Point(12, 424);
            btnPlay.Size = new Size(90, 30);
            btnPlay.Text = _lang.T("voice.clipPlay");
            btnPlay.Click += delegate
            {
                continuous[0] = false;
                playIndex[0] = list.SelectedIndex;
                playAt(list.SelectedIndex);
            };
            f.Controls.Add(btnPlay);

            var btnContinuous = new Button();
            btnContinuous.Location = new Point(108, 424);
            btnContinuous.Size = new Size(110, 30);
            btnContinuous.Text = _lang.T("voice.clipContinuous");
            btnContinuous.Click += delegate
            {
                continuous[0] = true;
                playIndex[0] = list.SelectedIndex < 0 ? 0 : list.SelectedIndex;
                playAt(playIndex[0]);
            };
            f.Controls.Add(btnContinuous);

            var btnStop = new Button();
            btnStop.Location = new Point(224, 424);
            btnStop.Size = new Size(84, 30);
            btnStop.Text = _lang.T("voice.clipStop");
            btnStop.Click += delegate { continuous[0] = false; StopAudio(); };
            f.Controls.Add(btnStop);

            var btnDownload = new Button();
            btnDownload.Location = new Point(12, 464);
            btnDownload.Size = new Size(90, 30);
            btnDownload.Text = _lang.T("voice.clipDownload");
            btnDownload.Click += delegate
            {
                int idx = list.SelectedIndex;
                if (idx < 0) return;
                var dlg = new SaveFileDialog();
                dlg.Filter = "WAV (*.wav)|*.wav";
                dlg.FileName = g.Name + "_" + numbers[idx] + ".wav";
                if (dlg.ShowDialog(f) != DialogResult.OK) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    string wav = ConvertWemToWav(wems[idx], g.Tag + "_" + numbers[idx]);
                    if (wav == null) { lbl.Text = _lang.T("voice.clipFail"); return; }
                    File.Copy(wav, dlg.FileName, true);
                    lbl.Text = _lang.T("voice.clipSaved", dlg.FileName);
                }
                catch (Exception ex) { lbl.Text = ex.Message; }
                finally { Cursor = Cursors.Default; }
            };
            f.Controls.Add(btnDownload);

            var btnDownloadAll = new Button();
            btnDownloadAll.Location = new Point(108, 464);
            btnDownloadAll.Size = new Size(110, 30);
            btnDownloadAll.Text = _lang.T("voice.clipDownloadAll");
            btnDownloadAll.Click += delegate
            {
                var dlg = new FolderBrowserDialog();
                dlg.Description = _lang.T("voice.clipPickFolder");
                if (dlg.ShowDialog(f) != DialogResult.OK) return;

                Cursor = Cursors.WaitCursor;
                int ok = 0;
                try
                {
                    for (int i = 0; i < wems.Count; i++)
                    {
                        string wav = ConvertWemToWav(wems[i], g.Tag + "_" + numbers[i]);
                        if (wav == null) continue;
                        string dst = Path.Combine(dlg.SelectedPath, g.Name + "_" + numbers[i] + ".wav");
                        try { File.Copy(wav, dst, true); ok++; }
                        catch { }
                        lbl.Text = _lang.T("voice.clipDownloading", i + 1, wems.Count);
                        Application.DoEvents();
                    }
                }
                finally { Cursor = Cursors.Default; }

                lbl.Text = _lang.T("voice.clipDownloadDone", ok, dlg.SelectedPath);
                MessageBox.Show(f, _lang.T("voice.clipDownloadDone", ok, dlg.SelectedPath),
                    _lang.T("dialog.info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            f.Controls.Add(btnDownloadAll);

            // 连续播放：定时看 MCI 状态，播完自动下一句
            var timer = new Timer();
            timer.Interval = 500;
            timer.Tick += delegate
            {
                if (!continuous[0]) return;
                if (IsAudioPlaying()) return;
                playIndex[0]++;
                if (playIndex[0] >= wems.Count) { continuous[0] = false; return; }
                if (playIndex[0] >= 0 && playIndex[0] < list.Items.Count)
                    list.SelectedIndex = playIndex[0];
                playAt(playIndex[0]);
            };

            list.DoubleClick += delegate { continuous[0] = false; playAt(list.SelectedIndex); };
            if (list.Items.Count > 0) list.SelectedIndex = 0;

            f.FormClosed += delegate { continuous[0] = false; timer.Stop(); timer.Dispose(); StopAudio(); };
            timer.Start();
            f.ShowDialog(this);
        }

        /// <summary>确保游戏里有执行绑定的小脚本（从 payload 复制）。</summary>
        void EnsureVoiceBindScript(string gameRoot)
        {
            try
            {
                string rel = Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.Combine(
                    "res_mods"), "2.3.1.2"), "scripts"), "client"), Path.Combine("gui", "mods"));
                string dstDir = Path.Combine(gameRoot, rel);
                string dst = Path.Combine(dstDir, "mod_oh2_voicebind.pyc");

                string src = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    Path.Combine("payload", Path.Combine(rel, "mod_oh2_voicebind.pyc")));

                if (!File.Exists(src)) return;
                Directory.CreateDirectory(dstDir);

                if (!File.Exists(dst) || new FileInfo(dst).Length != new FileInfo(src).Length)
                    File.Copy(src, dst, true);
            }
            catch { }
        }

        /// <summary>读出 mods/configs/offhangar2 里的语音绑定文件，显示谁绑了哪个语音。</summary>
        void ShowVoiceBindings()
        {
            string root = GameDir;
            if (string.IsNullOrEmpty(root)) return;

            string dir = Path.Combine(Path.Combine(Path.Combine(root, "mods"), "configs"), "offhangar2");
            var lines = new List<string>();

            // 已制作的语音映射（写进 res_mods 的那份 XML）
            try
            {
                LoadVoiceMaps();
                if (_voiceMaps.Count > 0)
                {
                    lines.Add("== 已制作的语音映射（" + _voiceMaps.Count + " 条，重启生效）==");
                    foreach (var m in _voiceMaps)
                        lines.Add("  " + (m.Label.Length > 0 ? m.Label : m.Mode) + "   [" + m.Mode + " -> " + m.Folder + "]");
                    lines.Add("");
                }
            }
            catch { }

            try
            {
                if (Directory.Exists(dir))
                {
                    string[] files = Directory.GetFiles(dir, "voice_bind_*.json*");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string f in files)
                    {
                        bool applied = f.EndsWith(".done", StringComparison.OrdinalIgnoreCase);
                        string text = File.ReadAllText(f, Encoding.UTF8);
                        var d = Json.Parse(text) as IDictionary<string, object>;
                        if (d == null) continue;

                        int vehicle = 0;
                        object v;
                        if (d.TryGetValue("vehicle", out v)) int.TryParse(Convert.ToString(v), out vehicle);

                        string tag = "";
                        object tg;
                        if (d.TryGetValue("tag", out tg)) tag = Convert.ToString(tg);

                        string who = "";
                        if (_crew != null)
                        {
                            foreach (var c in _crew)
                            {
                                if (c.Vehicle != vehicle) continue;
                                who = c.DisplayName;
                                if (!string.IsNullOrEmpty(c.Role)) who += "（" + c.Role + "）";
                                break;
                            }
                        }
                        if (string.IsNullOrEmpty(who)) who = "车 #" + vehicle;

                        string name = Path.GetFileName(f).Replace(".json.done", "").Replace(".json", "");
                        lines.Add(who + "  ->  " + tag + (applied ? "  [已生效]" : "  [待生效]") +
                                   "    [" + name + "]");
                    }
                }
            }
            catch (Exception ex) { lines.Add(ex.Message); }

            if (lines.Count == 0)
            {
                MessageBox.Show(this, "还没有语音绑定。先选乘员和语音，点「语音制作」。", "语音绑定",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var f2 = new Form();
            f2.Text = "语音绑定  ·  " + lines.Count;
            f2.StartPosition = FormStartPosition.CenterParent;
            f2.ClientSize = new Size(640, 420);

            var box = new TextBox();
            box.Location = new Point(12, 12);
            box.Size = new Size(616, 340);
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.WordWrap = false;
            box.Font = new Font("微软雅黑", 9f);
            box.Text = string.Join("\r\n", lines.ToArray());
            f2.Controls.Add(box);

            var hint = new Label();
            hint.Location = new Point(12, 358);
            hint.Size = new Size(616, 40);
            hint.ForeColor = Color.Gray;
            hint.Text = "「已生效」表示游戏读过并应用了这条绑定；「待生效」重启游戏后生效。";
            f2.Controls.Add(hint);

            f2.ShowDialog(this);
        }

        /// <summary>写一个探测请求，重启游戏后会把乘员/组信息导成 oh2_probe.json。</summary>
        void RunVoiceProbe()
        {
            string root = GameDir;
            if (string.IsNullOrEmpty(root)) return;
            try
            {
                File.WriteAllText(Path.Combine(root, "oh2_probe.req"), "1", new UTF8Encoding(false));
                EnsureVoiceBindScript(root);
                MessageBox.Show(this, _lang.T("voice.probeHint"), _lang.T("voice.probe"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ApplyVoice()
        {
            string root = GameDir;
            if (string.IsNullOrEmpty(root)) return;

            if (_crewList != null && _crewList.SelectedIndex < 0 && _crewList.Items.Count > 0)
                _crewList.SelectedIndex = 0;
            if (_voiceList != null && _voiceList.SelectedIndex < 0 && _voiceList.Items.Count > 0)
                _voiceList.SelectedIndex = 0;

            var src = _crewList == null ? null : _crewList.SelectedItem as VoiceGroup;
            var dst = _voiceList == null ? null : _voiceList.SelectedItem as VoiceGroup;
            if (src == null || dst == null)
            {
                MessageBox.Show(this, _lang.T("voice.pickFirst"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string mode = SoundModeName(src.Tag);
            string dstMode = SoundModeName(string.IsNullOrEmpty(dst.Tag) ? dst.Name : dst.Tag);
            string folder = BankFolderOf(root, dst);
            if (mode.Length == 0 || folder.Length == 0)
            {
                MessageBox.Show(this, _lang.T("voice.noTag"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string template = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "sound_modes_base.xml");
            if (!File.Exists(template))
            {
                MessageBox.Show(this, "缺少 tankdb\\sound_modes_base.xml，无法生成。", _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                string xml = File.ReadAllText(template, Encoding.UTF8);
                if (ResolveModeName(xml, mode) == null)
                {
                    MessageBox.Show(this, "在语音配置里找不到这个组的 mode：" + mode +
                        "\r\n\r\n说明它没有独立语音，换一个组试试。",
                        _lang.T("voice.makeTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // 追加/替换这条映射，然后把所有映射合并写进同一个 XML
                LoadVoiceMaps();
                var exist = _voiceMaps.Find(delegate(VoiceMap m) { return m.Mode == mode; });
                if (exist == null)
                {
                    exist = new VoiceMap();
                    exist.Mode = mode;
                    _voiceMaps.Add(exist);
                }
                exist.Folder = folder;
                exist.Label = src.Name + " -> " + dst.Name;

                foreach (var m in _voiceMaps)
                    xml = PatchSoundMode(xml, ResolveModeName(xml, m.Mode) ?? m.Mode,
                        m.Folder, m.Folder + "/voiceover.bnk");

                SaveVoiceMaps();

                string dir = Path.Combine(root, Path.Combine("res_mods", Path.Combine("2.3.1.2",
                    Path.Combine("gui", "soundModes"))));
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "main_sound_modes.xml");
                File.WriteAllText(file, xml, new UTF8Encoding(false));

                FillMapList();
                LogLine("已写入松散语音配置：" + file + "（" + mode + " -> " + folder + "）");
                MessageBox.Show(this,
                    "已生成：" + file + "\r\n\r\n" +
                    "mode：" + mode + "\r\n指向：" + folder + "\r\n\r\n" +
                    "当前共 " + _voiceMaps.Count + " 条映射，重启游戏生效。想还原就删掉这个文件。",
                    _lang.T("voice.makeTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>把 SpecialVoice 标签还原成 sound mode 名。</summary>
        static string SoundModeName(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "";
            string s = tag.Trim();
            foreach (string suffix in new string[] { "_SpecialVoice", "_specialVoice", "SpecialVoice", "_specialvoice" })
            {
                if (s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return s.Substring(0, s.Length - suffix.Length);
            }
            return s;
        }

        /// <summary>取目标语音在 audioww 下的目录。</summary>
        string BankFolderOf(string root, VoiceGroup g)
        {
            try
            {
                string src = FindVoiceBankEntry(root, g.Tag, g.Name);
                if (string.IsNullOrEmpty(src)) return "";
                int i = src.IndexOf("audioww/", StringComparison.OrdinalIgnoreCase);
                if (i < 0) return "";
                string rel = src.Substring(i + "audioww/".Length);
                if (rel.EndsWith("/voiceover.bnk", StringComparison.OrdinalIgnoreCase))
                    rel = rel.Substring(0, rel.Length - "/voiceover.bnk".Length);
                else if (rel.EndsWith("voiceover.bnk", StringComparison.OrdinalIgnoreCase))
                    rel = rel.Substring(0, rel.Length - "voiceover.bnk".Length).TrimEnd('/');
                return rel;
            }
            catch { return ""; }
        }

        /// <summary>把 dstMode 的 wwise_language / bank 原样抄到 srcMode 上。</summary>
        static string CopyModeMapping(string xml, string srcMode, string dstMode, string fallbackFolder)
        {
            string srcResolved = ResolveModeName(xml, srcMode);
            if (srcResolved == null) return xml;

            // 用语音包里的真实路径（实测这种写法在松散文件下有效）
            string lang = fallbackFolder;
            string bank = fallbackFolder + "/voiceover.bnk";

            return PatchSoundMode(xml, srcResolved, lang, bank);
        }

        /// <summary>在 XML 里找 mode 的真实名字（精确或前缀匹配）。</summary>
        static string ResolveModeName(string xml, string mode)
        {
            if (string.IsNullOrEmpty(mode)) return null;
            var names = System.Text.RegularExpressions.Regex.Matches(xml, "<name>([^<]+)</name>");
            string best = null;
            foreach (System.Text.RegularExpressions.Match m in names)
            {
                string n = m.Groups[1].Value;
                if (string.Equals(n, mode, StringComparison.OrdinalIgnoreCase)) return n;
                if (best == null && n.StartsWith(mode, StringComparison.OrdinalIgnoreCase)) best = n;
            }
            return best;
        }

        /// <summary>把指定 mode 的 wwise_language / bank 改成目标；找不到就追加一段。</summary>
        static string PatchSoundMode(string xml, string mode, string lang, string bank)
        {
            string pattern = "<name>" + System.Text.RegularExpressions.Regex.Escape(mode) + "</name>.*?</mode>";
            var re = new System.Text.RegularExpressions.Regex(pattern,
                System.Text.RegularExpressions.RegexOptions.Singleline);
            string block = string.Format(
                "<name>{0}</name>\r\n\t\t<wwise_language>{1}</wwise_language>\r\n\t\t<description />\r\n\t\t<invisible>true</invisible>\r\n\t\t<wwbanks>\r\n\t\t\t<bank>{2}</bank>\r\n\t\t</wwbanks>\r\n\t</mode>",
                mode, lang, bank);

            if (re.IsMatch(xml))
                return re.Replace(xml, block, 1);

            string add = "\t<mode>\r\n\t\t" + block + "\r\n";
            int pos = xml.LastIndexOf("</modes>", StringComparison.OrdinalIgnoreCase);
            if (pos < 0) return xml;
            return xml.Insert(pos, add);
        }

        static bool IsAudioPlaying()
        {
            try
            {
                var sb = new System.Text.StringBuilder(64);
                MciSendString("status vp mode", sb, sb.Capacity, IntPtr.Zero);
                return sb.ToString().Trim().Equals("playing", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static void StopAudio()
        {
            try { MciSendString("close vp", null, 0, IntPtr.Zero); }
            catch { }
        }


        /// <summary>外籍乘员名 → 中文音译（tankdb\crew_names.json），查不到就保留原名。</summary>
        static string TranslateCrewName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            if (_crewNameMap == null)
            {
                _crewNameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "crew_names.json");
                    if (File.Exists(path))
                    {
                        var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                        if (root != null)
                            foreach (var kv in root)
                                _crewNameMap[kv.Key] = Convert.ToString(kv.Value);
                    }
                }
                catch { }
            }
            string cn;
            return _crewNameMap.TryGetValue(raw, out cn) ? cn : raw;
        }

        /// <summary>车辆类型 ID → 坦克名（来自 tankdb\tanks.json）。</summary>
        string VehicleNameOf(int typeId)
        {
            if (typeId <= 0) return "";
            try
            {
                EnsureTanksLoaded();
                if (_tanks != null)
                    foreach (var t in _tanks)
                        if (t.Id == typeId) return t.Name;
            }
            catch { }
            return "";
        }

        Image CrewAvatar(string role, string nation)
        {
            string key = role + "|" + nation;
            Image img;
            if (_crewAvatarCache.TryGetValue(key, out img)) return img;

            Color back;
            switch (role)
            {
                case "车长": back = Color.FromArgb(196, 132, 40); break;
                case "驾驶员": back = Color.FromArgb(56, 120, 190); break;
                case "炮手": back = Color.FromArgb(150, 70, 70); break;
                case "装填手": back = Color.FromArgb(90, 130, 70); break;
                case "通讯兵": back = Color.FromArgb(110, 90, 150); break;
                default: back = Color.FromArgb(120, 124, 130); break;
            }

            var bmp = new Bitmap(34, 34);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(back)) g.FillEllipse(b, 0, 0, 33, 33);
                using (var pen = new Pen(Color.White, 2f)) g.DrawEllipse(pen, 1, 1, 31, 31);
                string ch = role.Length > 0 ? role.Substring(0, 1) : "?";
                using (var f2 = new Font("微软雅黑", 13f, FontStyle.Bold))
                using (var b = new SolidBrush(Color.White))
                {
                    var sz = g.MeasureString(ch, f2);
                    g.DrawString(ch, f2, b, (34 - sz.Width) / 2f, (34 - sz.Height) / 2f);
                }
            }
            _crewAvatarCache[key] = bmp;
            return bmp;
        }

        void DrawCrewRow(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _crewList.Items.Count) return;
            var c = _crewList.Items[e.Index] as CrewEntry;
            if (c == null) return;

            e.DrawBackground();
            Image avatar = CrewAvatar(c.Role, c.Nation);
            if (avatar != null) e.Graphics.DrawImage(avatar, e.Bounds.Left + 4, e.Bounds.Top + 6, 34, 34);

            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(selected ? Color.White : Color.FromArgb(40, 44, 52)))
                e.Graphics.DrawString(c.DisplayName, new Font(e.Font, FontStyle.Bold), b,
                    e.Bounds.Left + 46, e.Bounds.Top + 4);
            string sub = c.Role + (c.Female ? " · 女" : "") + " · " + c.Nation +
                         (c.VehicleName.Length > 0 ? " · " + c.VehicleName : " · 车 #" + c.Vehicle);
            using (var b = new SolidBrush(selected ? Color.White : Color.FromArgb(130, 134, 140)))
                e.Graphics.DrawString(sub, e.Font, b, e.Bounds.Left + 46, e.Bounds.Top + 24);

            using (var pen = new Pen(Color.FromArgb(236, 238, 242)))
                e.Graphics.DrawLine(pen, e.Bounds.Left + 4, e.Bounds.Bottom - 1, e.Bounds.Right - 4, e.Bounds.Bottom - 1);
        }

        Button _btnVoiceApply;
        Panel _voiceCard;
        Button _btnVoiceListen;
        void ResizeVoiceLayout()
        {
            // 固定两栏布局，不再随窗口缩放
        }

        /// <summary>试听：播放 tankdb\voices\<语音组>.wav / .mp3（没有就提示怎么放）。</summary>
        void PlayVoicePreview()
        {
            var g = _voiceList == null ? null : _voiceList.SelectedItem as VoiceGroup;
            if (g == null)
            {
                MessageBox.Show(this, _lang.T("voice.pickFirst"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string dir = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "voices");
            string key = Normalize(g.Tag.Length > 0 ? g.Tag : g.Name);
            string file = null;
            VoiceTrace("preview key=" + key + " tag=" + g.Tag + " name=" + g.Name);

            // 1) 已转好的 wav / 手工放的音频
            foreach (string ext in new string[] { ".wav", ".mp3", ".wma" })
            {
                string p = Path.Combine(dir, key + ext);
                if (File.Exists(p)) { file = p; break; }
            }

            // 2) 从 audioww-part*.pkg 取 bnk -> 切 wem -> vgmstream 转 wav
            if (file == null)
            {
                Cursor = Cursors.WaitCursor;
                try
                {
                    string root = GameDir;
                    string entry = string.IsNullOrEmpty(root) ? null : FindVoiceBankEntry(root, g.Tag, g.Name);
                    if (entry != null)
                    {
                        byte[] bnk = ReadVoiceBank(root, entry);
                        VoiceTrace("bnk: " + entry + " (" + (bnk == null ? -1 : bnk.Length) + " bytes)");
                        byte[] wem = ExtractLongestWem(bnk);
                        VoiceTrace("wem: " + (wem == null ? "null" : wem.Length + " bytes"));
                        file = ConvertWemToWav(wem, key);
                        VoiceTrace("wav: " + (file ?? "null"));
                    }
                }
                catch { }
                finally { Cursor = Cursors.Default; }
            }

            if (file == null)
            {
                try { Directory.CreateDirectory(dir); } catch { }
                MessageBox.Show(this,
                    "这个语音组没有找到可试听的音频。\n\n" +
                    "基础乘员语音（men1/women1 这类）是压在游戏引擎里的，" +
                    "只有特殊语音包（博主、战令、联动）才有独立的 voiceover.bnk。\n\n" +
                    "也可以自己放音频到：\n" + dir + "\n文件名：" + key + ".wav",
                    _lang.T("voice.listen"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            VoiceTrace("play " + file);
            PlayAudio(file);
        }

        static void PlayAudio(string path)
        {
            VoiceTrace("PlayAudio enter: " + path);
            try
            {
                MciSendString("close vp", null, 0, IntPtr.Zero);
                string cmd = "open \"" + path + "\" type waveaudio alias vp";
                int rc = MciSendString(cmd, null, 0, IntPtr.Zero);
                VoiceTrace("mci open rc=" + rc);
                if (rc != 0)
                {
                    MessageBox.Show("播放失败（MCI 错误码 " + rc + "）", "试听",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                int rc2 = MciSendString("play vp", null, 0, IntPtr.Zero);
                VoiceTrace("mci play rc=" + rc2);
            }
            catch (Exception ex)
            {
                VoiceTrace("PlayAudio EX " + ex.GetType().Name + ": " + ex.Message);
            }
        }


        [System.Runtime.InteropServices.DllImport("winmm.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "mciSendStringW")]
        static extern int MciSendString(string command, System.Text.StringBuilder ret, int len, IntPtr hwnd);
    }
}
