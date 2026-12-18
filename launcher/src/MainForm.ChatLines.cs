// MainForm.ChatLines.cs - 战斗发言配置
//
// 左侧事件，右侧该事件的发言；数据存在启动器同目录的「战斗发言.txt」，
// 保存时同步到 游戏目录\mods\configs\oh2_chat_lines.txt，由配套 mod 读取。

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
        class ChatEvent
        {
            public string Name = "";
            public string Tags = "";
            public List<string> Lines = new List<string>();
        }

        List<ChatEvent> _chatEvents = new List<ChatEvent>();
        ListBox _chatEventList;
        ListBox _chatLineList;
        CheckBox _chkChatEnabled;
        Label _lblChatInfo;
        NumericUpDown _numChatStart, _numChatGapMin, _numChatGapMax;
        NumericUpDown _numChatWindow, _numChatBurstMin, _numChatBurstMax, _numChatChance;
        ComboBox _cmbChatAllyColor, _cmbChatEnemyColor, _cmbChatSelfColor, _cmbChatFreq;
        CheckBox _chkChatSelfSpeak;
        bool _chatFreqApplying;
        bool _chatConfigLoaded;
        Timer _chatAutoTimer;
        DateTime _chatFileStamp;

        string ChatFilePath
        {
            get
            {
                return Path.Combine(Path.Combine(Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory, "mods"), "configs"), "战斗发言.txt");
            }
        }

        string ChatGamePath
        {
            get
            {
                string root = GameDir;
                return string.IsNullOrEmpty(root) ? null
                    : Path.Combine(Path.Combine(Path.Combine(root, "mods"), "configs"), "oh2_chat_lines.txt");
            }
        }

        Panel BuildChatPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.chat", 0, 0, width, 660);

            _chkChatEnabled = new CheckBox();
            _chkChatEnabled.Location = new Point(16, 36);
            _chkChatEnabled.Size = new Size(260, 24);
            _chkChatEnabled.Text = "开启战斗发言（队友 + 敌人）";
            _chkChatEnabled.Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
            _chkChatEnabled.CheckedChanged += delegate { };
            card.Controls.Add(_chkChatEnabled);

            _lblChatInfo = AddRawLabel(card, "", 300, 40, width - 320, Color.Gray, null);

            AddLabel(card, "开局等待", 16, 72, 64);
            _numChatStart = AddNum(card, 84, 70, 0, 120, 6, 1, 0, 50);
            AddRawLabel(card, "秒", 140, 72, 20, Color.Gray, null);

            AddLabel(card, "发言间隔", 180, 72, 64);
            _numChatGapMin = AddNum(card, 248, 70, 1, 120, 15, 1, 0, 50);
            AddRawLabel(card, "~", 302, 72, 14, Color.Gray, null);
            _numChatGapMax = AddNum(card, 316, 70, 1, 240, 30, 1, 0, 50);
            AddRawLabel(card, "秒", 370, 72, 20, Color.Gray, null);

            AddLabel(card, "窗口时长", 16, 104, 64);
            _numChatWindow = AddNum(card, 84, 102, 1, 60, 9, 1, 0, 50);
            AddRawLabel(card, "秒", 140, 104, 20, Color.Gray, null);

            AddLabel(card, "发言条数", 180, 104, 64);
            _numChatBurstMin = AddNum(card, 248, 102, 1, 20, 1, 1, 0, 50);
            AddRawLabel(card, "~", 302, 104, 14, Color.Gray, null);
            _numChatBurstMax = AddNum(card, 316, 102, 1, 20, 3, 1, 0, 50);
            AddRawLabel(card, "条", 370, 104, 20, Color.Gray, null);

            AddLabel(card, "发言频率", 16, 132, 64);
            _cmbChatFreq = new ComboBox();
            _cmbChatFreq.Location = new Point(84, 130);
            _cmbChatFreq.Size = new Size(90, 24);
            _cmbChatFreq.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbChatFreq.Items.AddRange(new object[] { "冷淡", "普通", "频繁" });
            _cmbChatFreq.SelectedIndexChanged += delegate { ApplyChatPreset();  };
            card.Controls.Add(_cmbChatFreq);

            AddRawLabel(card, "发言字体颜色：", 396, 72, 100, Color.FromArgb(60, 64, 70), null);

            _cmbChatSelfColor = new ComboBox();
            _cmbChatSelfColor.Location = new Point(500, 96);
            _cmbChatSelfColor.Size = new Size(96, 24);
            _cmbChatSelfColor.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbChatSelfColor.Items.AddRange(new object[] { "自己：橙色", "自己：白色", "自己：亮白", "自己：绿色", "自己：红色" });
            _cmbChatSelfColor.SelectedIndexChanged += delegate { };
            card.Controls.Add(_cmbChatSelfColor);

            AddRawLabel(card, "玩家的行为触发发言概率", 190, 132, 160, Color.FromArgb(60, 64, 70), null);
            _numChatChance = AddNum(card, 350, 130, 0, 100, 35, 1, 0, 46);
            AddRawLabel(card, "%", 400, 132, 20, Color.Gray, null);

            AddRawLabel(card, "开局等待 = 进战斗后等多久开第一轮；发言间隔 = 上一轮结束后再等多久；窗口时长 = 这一轮持续多久；发言条数 = 这一轮说几条。行为触发概率 = 打中/被打中/点亮/被点亮时额外发言的概率。",
                16, 160, width - 32, Color.Gray, new Font("微软雅黑", 8f));

            AddRawLabel(card, "事件", 16, 186, 120, Color.FromArgb(60, 64, 70),
                new Font(Font.FontFamily, 9.5f, FontStyle.Bold));
            AddRawLabel(card, "发言内容", 270, 72, 200, Color.FromArgb(60, 64, 70),
                new Font(Font.FontFamily, 9.5f, FontStyle.Bold));

            _chatEventList = new ListBox();
            _chatEventList.Location = new Point(16, 210);
            _chatEventList.Size = new Size(240, 272);
            _chatEventList.IntegralHeight = false;
            _chatEventList.Font = new Font("微软雅黑", 9.5f);
            _chatEventList.SelectedIndexChanged += delegate { FillChatLines(); };
            card.Controls.Add(_chatEventList);

            _chatLineList = new ListBox();
            _chatLineList.Location = new Point(270, 210);
            _chatLineList.Size = new Size(492, 272);
            _chatLineList.IntegralHeight = false;
            _chatLineList.Font = new Font("微软雅黑", 9f);
            card.Controls.Add(_chatLineList);

                        _cmbChatAllyColor = new ComboBox();
            _cmbChatAllyColor.Location = new Point(500, 68);
            _cmbChatAllyColor.Size = new Size(90, 24);
            _cmbChatAllyColor.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbChatAllyColor.Items.AddRange(new object[] { "队友：绿色", "队友：白色", "队友：红色", "队友：棕色" });
            _cmbChatAllyColor.SelectedIndexChanged += delegate { };
            card.Controls.Add(_cmbChatAllyColor);

                        _cmbChatEnemyColor = new ComboBox();
            _cmbChatEnemyColor.Location = new Point(608, 68);
            _cmbChatEnemyColor.Size = new Size(90, 24);
            _cmbChatEnemyColor.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbChatEnemyColor.Items.AddRange(new object[] { "敌人：亮白", "敌人：白色", "敌人：绿色", "敌人：红色", "敌人：棕色" });
            _cmbChatEnemyColor.SelectedIndexChanged += delegate { };
            card.Controls.Add(_cmbChatEnemyColor);

            _chkChatSelfSpeak = new CheckBox();
            _chkChatSelfSpeak.Location = new Point(620, 94);
            _chkChatSelfSpeak.Size = new Size(150, 24);
            _chkChatSelfSpeak.Text = "允许玩家自己发言";
            _chkChatSelfSpeak.CheckedChanged += delegate { };
            card.Controls.Add(_chkChatSelfSpeak);

            var btnSave = new Button();
            btnSave.Location = new Point(500, 130);
            btnSave.Size = new Size(90, 26);
            btnSave.Text = "保存";
            btnSave.Click += delegate { SaveChatConfig(); };
            card.Controls.Add(btnSave);

            _chatAutoTimer = new Timer();
            _chatAutoTimer.Interval = 1200;
            _chatAutoTimer.Tick += delegate
            {
                if (_currentPage != "chat") return;
                CheckChatFileChanged();
            };
            _chatAutoTimer.Start();
            page.Disposed += delegate { if (_chatAutoTimer != null) _chatAutoTimer.Stop(); };

            AddRawLabel(card, "编辑方式：点「打开发言文件」用记事本改 战斗发言.txt，保存后回来点「保存设置」同步到游戏。",
                16, 576, width - 32, Color.Gray, null);

            LoadChatConfig();
            return page;
        }


        void SyncChatLinesToGame()
        {
            try
            {
                if (!File.Exists(ChatFilePath)) return;
                string gamePath = ChatGamePath;
                if (string.IsNullOrEmpty(gamePath)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(gamePath));
                File.Copy(ChatFilePath, gamePath, true);
            }
            catch { }
        }

        void LoadChatConfig()
        {
            try
            {
                string oldPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "战斗发言.txt");
                if (!File.Exists(ChatFilePath) && File.Exists(oldPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ChatFilePath));
                    File.Move(oldPath, ChatFilePath);
                }
            }
            catch { }
            bool prevLoading = _loadingValues;
            _loadingValues = true;
            try
            {
            _chatEvents = new List<ChatEvent>();
            try
            {
                string path = ChatFilePath;
                if (File.Exists(path))
                {
                    ChatEvent current = null;
                    foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        int closeBracket = line.IndexOf(']');
                        if (line.StartsWith("[") && closeBracket > 1)
                        {
                            current = new ChatEvent();
                            current.Name = line.Substring(1, closeBracket - 1).Trim();
                            current.Tags = line.Substring(closeBracket + 1).Trim();
                            _chatEvents.Add(current);
                        }
                        else if (current != null)
                        {
                            current.Lines.Add(line);
                        }
                    }
                }
            }
            catch { }

            FillChatEventList();

            bool enabled = true;
            try
            {
                if (_config != null && _config.Loaded)
                    enabled = _config.GetBool("BOTS_CHAT_ENABLED", true);
            }
            catch { }
            if (_chkChatEnabled != null) _chkChatEnabled.Checked = enabled;

            if (_numChatStart != null)
                SetNum(_numChatStart, _config != null && _config.Loaded ? _config.GetNumber("BOTS_CHAT_START", 6) : 6);
            if (_numChatGapMin != null)
                SetNum(_numChatGapMin, _config != null && _config.Loaded ? _config.GetNumber("BOTS_CHAT_GAP_MIN", 15) : 15);
            if (_numChatGapMax != null)
                SetNum(_numChatGapMax, _config != null && _config.Loaded ? _config.GetNumber("BOTS_CHAT_GAP_MAX", 30) : 30);
            if (_numChatWindow != null)
                SetNum(_numChatWindow, _config != null && _config.Loaded ? _config.GetNumber("BOTS_CHAT_WINDOW", 9) : 9);
            if (_numChatBurstMin != null)
                SetNum(_numChatBurstMin, _config != null && _config.Loaded ? _config.GetNumber("BOTS_CHAT_BURST_MIN", 1) : 1);
            if (_numChatBurstMax != null)
                SetNum(_numChatBurstMax, _config != null && _config.Loaded ? _config.GetNumber("BOTS_CHAT_BURST_MAX", 3) : 3);
            if (_chkChatSelfSpeak != null)
                _chkChatSelfSpeak.Checked = _config != null && _config.Loaded
                    ? _config.GetBool("BOTS_CHAT_SELF_ENABLED", false) : false;

            if (_numChatChance != null)
                SetNum(_numChatChance, _config != null && _config.Loaded ? _config.GetNumber("BOTS_CHAT_EVENT_CHANCE", 35) : 35);

            if (_cmbChatAllyColor != null)
                _cmbChatAllyColor.SelectedIndex = ColorIndex(_config != null && _config.Loaded
                    ? _config.GetString("BOTS_CHAT_ALLY_COLOR", "green") : "green", true);
            if (_cmbChatSelfColor != null)
                _cmbChatSelfColor.SelectedIndex = SelfColorIndex(_config != null && _config.Loaded
                    ? _config.GetString("BOTS_CHAT_SELF_COLOR", "brown") : "brown");
            if (_cmbChatEnemyColor != null)
                _cmbChatEnemyColor.SelectedIndex = ColorIndex(_config != null && _config.Loaded
                    ? _config.GetString("BOTS_CHAT_ENEMY_COLOR", "red") : "red", false);

            _chatFreqApplying = true;
            if (_cmbChatFreq != null)
            {
                string preset = _config != null && _config.Loaded ? _config.GetString("BOTS_CHAT_PRESET", "normal") : "normal";
                _cmbChatFreq.SelectedIndex = preset == "light" ? 0 : (preset == "heavy" ? 2 : 1);
            }
            _chatFreqApplying = false;


            if (_lblChatInfo != null)
            {
                string status = "mod：未加载";
                try
                {
                    string modsDir = Path.Combine(Path.Combine(GameDir ?? "", "mods"), "2.3.1.2");
                    string marker = Path.Combine(Path.Combine(Path.Combine(GameDir ?? "", "mods"), "configs"), "oh2_chat_loaded.txt");
                    string modFile = Path.Combine(modsDir, "功能_战斗发言_1.0.0.wotmod");
                    if (File.Exists(marker))
                    {
                        status = "mod：" + File.ReadAllText(marker).Trim();
                        try
                        {
                            DateTime loaded;
                            string txt = File.ReadAllText(marker).Trim().Replace("loaded ", "");
                            if (DateTime.TryParse(txt, out loaded))
                            {
                                
                                if (File.Exists(modFile) && File.GetLastWriteTime(modFile) > loaded.AddSeconds(5))
                                {
                                    bool running = false;
                                    try { running = System.Diagnostics.Process.GetProcessesByName("WorldOfTanks").Length > 0; } catch { }
                                    status = running
                                        ? "mod：游戏运行中，重启后生效"
                                        : "mod：已就绪，下次启动游戏生效";
                                }
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                _lblChatInfo.Text = "共 " + _chatEvents.Count + " 个事件 · " + status;
            }
            ShowStatus("战斗发言：已载入 " + _chatEvents.Count + " 个事件", false);
            }
            finally { _loadingValues = prevLoading; }
            _chatConfigLoaded = true;
        }

        void FillChatEventList()
        {
            if (_chatEventList == null) return;
            int keep = _chatEventList.SelectedIndex;
            _chatEventList.BeginUpdate();
            _chatEventList.Items.Clear();
            foreach (var e in _chatEvents) _chatEventList.Items.Add(e.Name);
            _chatEventList.EndUpdate();
            if (_chatEventList.Items.Count > 0)
                _chatEventList.SelectedIndex = Math.Max(0, Math.Min(keep, _chatEventList.Items.Count - 1));
        }

        void FillChatLines()
        {
            if (_chatLineList == null) return;
            _chatLineList.Items.Clear();
            int i = _chatEventList == null ? -1 : _chatEventList.SelectedIndex;
            if (i < 0 || i >= _chatEvents.Count) return;
            foreach (string line in _chatEvents[i].Lines) _chatLineList.Items.Add(line);
        }

        ChatEvent SelectedChatEvent()
        {
            int i = _chatEventList == null ? -1 : _chatEventList.SelectedIndex;
            return i >= 0 && i < _chatEvents.Count ? _chatEvents[i] : null;
        }

        void AddChatEvent()
        {
            string name = PromptText("新增事件", "事件名：", "");
            if (string.IsNullOrEmpty(name)) return;
            _chatEvents.Add(new ChatEvent { Name = name.Trim() });
            FillChatEventList();
            _chatEventList.SelectedIndex = _chatEvents.Count - 1;
        }

        void RenameChatEvent()
        {
            var e = SelectedChatEvent();
            if (e == null) return;
            string name = PromptText("重命名事件", "事件名：", e.Name);
            if (string.IsNullOrEmpty(name)) return;
            e.Name = name.Trim();
            FillChatEventList();
        }

        void DeleteChatEvent()
        {
            var e = SelectedChatEvent();
            if (e == null) return;
            if (MessageBox.Show(this, "删除事件「" + e.Name + "」及其全部发言？", "确认",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _chatEvents.Remove(e);
            FillChatEventList();
        }

        void EditChatLines()
        {
            var e = SelectedChatEvent();
            if (e == null) return;

            var dlg = new Form();
            dlg.Text = "编辑发言 - " + e.Name;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.ClientSize = new Size(560, 460);
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;

            var box = new TextBox();
            box.Multiline = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.Dock = DockStyle.Fill;
            box.Font = new Font("微软雅黑", 9.5f);
            box.Text = string.Join("\r\n", e.Lines.ToArray());

            var ok = new Button();
            ok.Text = "确定";
            ok.DialogResult = DialogResult.OK;
            ok.Dock = DockStyle.Bottom;
            ok.Height = 34;

            dlg.Controls.Add(box);
            dlg.Controls.Add(ok);
            dlg.AcceptButton = ok;

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            e.Lines.Clear();
            foreach (string line in box.Text.Replace("\r\n", "\n").Split('\n'))
            {
                string s = line.Trim();
                if (s.Length > 0) e.Lines.Add(s);
            }
            FillChatLines();
        }

        static readonly string[] AllyColorKeys = new string[] { "green", "black", "red", "brown" };
        static readonly string[] EnemyColorKeys = new string[] { "white", "black", "green", "red", "brown" };
        static readonly string[] SelfColorKeys = new string[] { "brown", "black", "white", "green", "red" };

        string ColorKey(ComboBox box, bool ally)
        {
            string[] keys = ally ? AllyColorKeys : EnemyColorKeys;
            int i = box == null ? 0 : box.SelectedIndex;
            if (i < 0 || i >= keys.Length) i = 0;
            return keys[i];
        }

        int ColorIndex(string key, bool ally)
        {
            string[] keys = ally ? AllyColorKeys : EnemyColorKeys;
            string want = string.IsNullOrEmpty(key) ? (ally ? "green" : "red") : key;
            int i = Array.IndexOf(keys, want);
            return i < 0 ? 0 : i;
        }

        string SelfColorKey()
        {
            int i = _cmbChatSelfColor == null ? 0 : _cmbChatSelfColor.SelectedIndex;
            if (i < 0 || i >= SelfColorKeys.Length) i = 0;
            return SelfColorKeys[i];
        }

        int SelfColorIndex(string key)
        {
            int i = Array.IndexOf(SelfColorKeys, string.IsNullOrEmpty(key) ? "brown" : key);
            return i < 0 ? 0 : i;
        }

        void ApplyChatPreset()
        {
            if (_chatFreqApplying || _cmbChatFreq == null) return;
            ApplyPresetValues(_cmbChatFreq.SelectedIndex);
        }

        void ApplyPresetValues(int idx)
        {
            if (_numChatStart == null) return;
            if (idx == 0)
            {
                _numChatStart.Value = 8; _numChatGapMin.Value = 40; _numChatGapMax.Value = 60;
                _numChatWindow.Value = 15; _numChatBurstMin.Value = 1; _numChatBurstMax.Value = 2;
            }
            else if (idx == 2)
            {
                _numChatStart.Value = 3; _numChatGapMin.Value = 20; _numChatGapMax.Value = 40;
                _numChatWindow.Value = 7; _numChatBurstMin.Value = 2; _numChatBurstMax.Value = 3;
            }
            else
            {
                _numChatStart.Value = 5; _numChatGapMin.Value = 30; _numChatGapMax.Value = 50;
                _numChatWindow.Value = 11; _numChatBurstMin.Value = 1; _numChatBurstMax.Value = 3;
            }
        }

        void CheckChatFileChanged()
        {
            try
            {
                if (!File.Exists(ChatFilePath)) return;
                DateTime stamp = File.GetLastWriteTimeUtc(ChatFilePath);
                if (stamp == _chatFileStamp) return;
                _chatFileStamp = stamp;
                LoadChatConfig();
                SyncChatLinesToGame();
                ShowStatus("战斗发言：检测到 txt 修改，已重新载入并同步", false);
            }
            catch { }
        }

        void OpenChatFile()
        {
            try
            {
                if (!File.Exists(ChatFilePath))
                {
                    MessageBox.Show(this, "还没生成发言文件，先点一次「保存设置」。", "提示",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                System.Diagnostics.Process.Start("notepad.exe", ChatFilePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "打开失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void SaveChatConfig(bool quiet = false)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# 战斗发言配置（启动器生成）");
                sb.AppendLine("# 格式：[事件名] 下面每行一条发言");
                sb.AppendLine();
                foreach (var e in _chatEvents)
                {
                    sb.AppendLine("[" + e.Name + "]" + (string.IsNullOrEmpty(e.Tags) ? "" : " " + e.Tags));
                    foreach (string line in e.Lines) sb.AppendLine(line);
                    sb.AppendLine();
                }

                string text = sb.ToString();
                Directory.CreateDirectory(Path.GetDirectoryName(ChatFilePath));
                File.WriteAllText(ChatFilePath, text, new UTF8Encoding(false));
                try { _chatFileStamp = File.GetLastWriteTimeUtc(ChatFilePath); } catch { }

                string gamePath = ChatGamePath;
                if (!string.IsNullOrEmpty(gamePath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(gamePath));
                    File.WriteAllText(gamePath, text, new UTF8Encoding(false));
                }

                if (_config != null && _config.Loaded)
                {
                    _config.Set("BOTS_CHAT_ENABLED", _chkChatEnabled.Checked);
                    _config.Set("BOTS_CHAT_START", (double)(int)_numChatStart.Value);
                    _config.Set("BOTS_CHAT_GAP_MIN", (double)(int)_numChatGapMin.Value);
                    _config.Set("BOTS_CHAT_GAP_MAX", (double)(int)_numChatGapMax.Value);
                    string presetKey = _cmbChatFreq == null ? "normal" : (_cmbChatFreq.SelectedIndex == 0 ? "light" : (_cmbChatFreq.SelectedIndex == 2 ? "heavy" : "normal"));
                    _config.Set("BOTS_CHAT_PRESET", presetKey);
                    _config.Set("BOTS_CHAT_ALLY_COLOR", ColorKey(_cmbChatAllyColor, true));
                    _config.Set("BOTS_CHAT_ENEMY_COLOR", ColorKey(_cmbChatEnemyColor, false));
                    _config.Set("BOTS_CHAT_SELF_COLOR", SelfColorKey());
                    _config.Set("BOTS_CHAT_SELF_ENABLED", _chkChatSelfSpeak.Checked);
                    _config.Set("BOTS_CHAT_WINDOW", (double)(int)_numChatWindow.Value);
                    _config.Set("BOTS_CHAT_BURST_MIN", (double)(int)_numChatBurstMin.Value);
                    _config.Set("BOTS_CHAT_BURST_MAX", (double)(int)_numChatBurstMax.Value);
                    _config.Set("BOTS_CHAT_EVENT_CHANCE", (double)(int)_numChatChance.Value);
                    string err;
                    _config.Save(out err);
                }

                ShowStatus("战斗发言已保存（" + _chatEvents.Count + " 个事件）", false);
                if (!quiet)
                    ShowToast("战斗发言", "配置已保存，下次进游戏生效。", Color.FromArgb(70, 160, 90));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        string PromptText(string title, string label, string value)
        {
            var dlg = new Form();
            dlg.Text = title;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.ClientSize = new Size(320, 130);
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;

            var lbl = new Label();
            lbl.Text = label;
            lbl.Location = new Point(14, 14);
            lbl.Size = new Size(280, 20);
            dlg.Controls.Add(lbl);

            var box = new TextBox();
            box.Location = new Point(14, 38);
            box.Size = new Size(290, 24);
            box.Text = value;
            dlg.Controls.Add(box);

            var ok = new Button();
            ok.Text = "确定";
            ok.DialogResult = DialogResult.OK;
            ok.Location = new Point(120, 80);
            ok.Size = new Size(80, 28);
            dlg.Controls.Add(ok);

            var cancel = new Button();
            cancel.Text = "取消";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Location = new Point(210, 80);
            cancel.Size = new Size(80, 28);
            dlg.Controls.Add(cancel);

            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;

            return dlg.ShowDialog(this) == DialogResult.OK ? box.Text : null;
        }
    }
}
