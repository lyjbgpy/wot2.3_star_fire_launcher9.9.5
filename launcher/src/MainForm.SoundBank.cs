// MainForm.SoundBank.cs - 游戏内音效提取
//
// 游戏里的音效都在 res\packages\audioww*.pkg 的顶层 .bnk 里：
//   engines.bnk / wpn.bnk / ambient.bnk / music_interactive.bnk / gui.bnk ...
// 每个 bnk 里有若干 wem，提取出来就能试听/导出。
//
// 这里只做「分类 → bnk 列表 → bnk 里的句子」三层，不做逐坦克映射，
// 因为 bnk 内部是 Wwise 事件 ID，没有可读的坦克名。

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        class SoundBankEntry
        {
            public string Display;   // 中文名
            public string File;      // engines.bnk
            public string Source;    // zip|pkg|entry
            public string Category;  // 分类 key

            public override string ToString() { return Display; }
        }

        List<SoundBankEntry> _soundBankIndex;
        List<byte[]> _soundClips;
        List<string> _soundClipNames;

        static readonly string[] SoundCategories = new string[]
        {
            "车辆 / 引擎履带", "火炮 / 武器", "系统提示", "环境音效", "音乐", "UI 音效", "其他",
        };

        static string SoundBankDisplay(string file)
        {
            string n = Path.GetFileNameWithoutExtension(file);
            switch (n.ToLowerInvariant())
            {
                case "engines": return "引擎（全车辆合集）";
                case "treads_pc": return "履带（玩家车辆）";
                case "treads_npc": return "履带（NPC）";
                case "turret": return "炮塔转动";
                case "wheel_vehicle_gui": return "轮式车辆";
                case "plane": return "飞机";
                case "rocket_accelerator": return "火箭加速";
                case "mechanisms": return "机械装置";
                case "phys_coll": return "碰撞";
                case "wpn": return "武器 / 开炮";
                case "fast_guns": return "速射炮";
                case "gun_reload": return "装填";
                case "expl": return "爆炸";
                case "explosive_objects": return "可爆物体";
                case "impacts_full": return "命中 / 跳弹";
                case "gui": return "界面通用";
                case "gui_blueprints": return "蓝图界面";
                case "gui_ranked_battles": return "排位界面";
                case "gui_hangar": return "车库界面";
                case "tasks": return "任务提示";
                case "task_special": return "特殊任务";
                case "tasks_holiday": return "节日任务";
                case "achievements": return "成就";
                case "lootbox_system": return "宝箱";
                case "personal_reserves": return "个人储备";
                case "ambient": return "环境氛围";
                case "ambient_2d": return "环境（2D）";
                case "combat_atmosphere": return "战场氛围";
                case "destructible_objects": return "可破坏物";
                case "objects": return "场景物体";
                case "objects_generative": return "程序化物体";
                case "music_interactive": return "战斗音乐";
                case "onboarding_music": return "新手音乐";
                case "loginscreen": return "登录界面音乐";
                case "hangar_v4": return "车库音乐";
                case "shop": return "商店";
                case "menu_guide": return "菜单提示";
                case "customization": return "涂装界面";
                case "researches": return "研发界面";
                case "about_vehicle": return "车辆介绍";
                case "clans": return "军团界面";
                case "mode_selector": return "模式选择";
                case "account_dashboard": return "账号面板";
                case "dog_tags_hangar": return "狗牌（车库）";
                case "personal_missions": return "个人任务";
                case "crew": return "乘员界面";
                case "consumables": return "消耗品";
                case "damage": return "受伤";
                case "damaged_modules": return "模块损坏";
                case "death_camera": return "死亡镜头";
                case "epic_battle": return "前线模式";
                case "field_modernization": return "战地改装";
                case "map_box": return "地图方框";
                case "custom_elements": return "自定义元素";
                case "custom_styles": return "自定义样式";
                case "cn_wot_plus": return "国服内容";
                default: return n;
            }
        }

        static string SoundCategoryOf(string file)
        {
            string n = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();

            if (n.Contains("engine") || n.Contains("tread") || n.Contains("turret") ||
                n.Contains("wheel") || n == "plane" || n.Contains("rocket") ||
                n == "mechanisms" || n == "phys_coll")
                return "车辆 / 引擎履带";

            if (n == "wpn" || n.Contains("gun") || n == "expl" ||
                n.Contains("explosive") || n.Contains("impact"))
                return "火炮 / 武器";

            if (n == "ambient" || n.StartsWith("env_") || n == "combat_atmosphere" ||
                n.Contains("destructible") || n == "objects" || n.StartsWith("objects_"))
                return "环境音效";

            if (n.Contains("music") || n == "loginscreen" || n.StartsWith("hangar"))
                return "音乐";

            if (n.StartsWith("gui") || n == "tasks" || n.StartsWith("task") ||
                n == "achievements" || n.Contains("lootbox") || n.Contains("reserve") ||
                n == "customization" || n == "researches" || n == "shop" ||
                n == "menu_guide" || n == "mode_selector" || n == "clans" ||
                n == "about_vehicle" || n == "account_dashboard" || n.Contains("dog_tag"))
                return "UI 音效";

            if (n == "crew" || n == "consumables" || n == "damage" ||
                n.Contains("module") || n.Contains("camera") || n.Contains("mission"))
                return "系统提示";

            return "其他";
        }

        /// <summary>扫一遍 audioww*.pkg，把顶层 bnk 建成索引。</summary>
        void EnsureSoundBankIndex()
        {
            if (_soundBankIndex != null) return;

            var index = new List<SoundBankEntry>();
            try
            {
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) { _soundBankIndex = index; return; }

                string pkgDir = Path.Combine(Path.Combine(root, "res"), "packages");
                if (!Directory.Exists(pkgDir)) { _soundBankIndex = index; return; }

                foreach (string pkg in Directory.GetFiles(pkgDir, "audioww*.pkg"))
                {
                    try
                    {
                        using (var fs = new FileStream(pkg, FileMode.Open, FileAccess.Read,
                                                       FileShare.ReadWrite | FileShare.Delete))
                        using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                        {
                            foreach (var e in zip.Entries)
                            {
                                string n = e.FullName;
                                if (!n.EndsWith(".bnk", StringComparison.OrdinalIgnoreCase)) continue;
                                if (n.IndexOf('/') != n.LastIndexOf('/')) continue;   // 只取顶层
                                string file = n.Substring(n.LastIndexOf('/') + 1);
                                var item = new SoundBankEntry();
                                item.File = file;
                                item.Display = SoundBankDisplay(file);
                                item.Category = SoundCategoryOf(file);
                                item.Source = "zip|" + pkg + "|" + n;
                                index.Add(item);
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }

            index.Sort(delegate(SoundBankEntry a, SoundBankEntry b)
            {
                return string.Compare(a.Display, b.Display, StringComparison.CurrentCulture);
            });
            _soundBankIndex = index;
        }

        ComboBox _soundCatCombo;
        ListBox _soundBankList, _soundClipList;
        Label _soundStatus;
        string _soundBankFile;
        string _soundBankSource;

        void FillSoundBanks()
        {
            if (_soundBankList == null) return;
            if (_soundBankIndex == null || _soundBankIndex.Count == 0)
            {
                if (_soundStatus != null) _soundStatus.Text = "正在扫描音效包…";
                _soundBankIndex = null;
                EnsureSoundBankIndex();
            }

            string cat = _soundCatCombo == null ? "车辆 / 引擎履带" : Convert.ToString(_soundCatCombo.SelectedItem);
            _soundBankList.BeginUpdate();
            _soundBankList.Items.Clear();
            foreach (var b in _soundBankIndex)
            {
                if (b.Category != cat) continue;
                _soundBankList.Items.Add(b);
            }
            _soundBankList.EndUpdate();

            if (_soundBankList.Items.Count > 0) _soundBankList.SelectedIndex = 0;
            else if (_soundStatus != null) _soundStatus.Text = "这个分类下没有音效包。";
        }

        void FillSoundClips()
        {
            _soundClips = new List<byte[]>();
            _soundClipNames = new List<string>();
            if (_soundClipList == null) return;

            _soundClipList.BeginUpdate();
            _soundClipList.Items.Clear();
            _soundClipList.EndUpdate();

            var bank = _soundBankList == null ? null : _soundBankList.SelectedItem as SoundBankEntry;
            string root = GameDir;
            if (bank == null || string.IsNullOrEmpty(root))
            {
                if (_soundStatus != null) _soundStatus.Text = "";
                return;
            }

            Cursor = Cursors.WaitCursor;
            _soundBankFile = bank.File;
            _soundBankSource = bank.Source;
            try
            {
                byte[] bnk = ReadVoiceBank(root, bank.Source);
                var all = ExtractAllWems(bnk);
                foreach (var w in all)
                {
                    _soundClips.Add(w);
                    _soundClipNames.Add(bank.Display);
                }

                string gamePath = bank.Source;
                int bar = gamePath.LastIndexOf('|');
                if (bar >= 0) gamePath = gamePath.Substring(bar + 1);
                gamePath = gamePath.Replace('\\', '/');

                _soundClipList.BeginUpdate();
                for (int i = 0; i < _soundClips.Count; i++)
                    _soundClipList.Items.Add("第 " + (i + 1) + " 段  ·  " +
                        Math.Max(1, _soundClips[i].Length / 1024) + " KB  ·  " + gamePath);
                _soundClipList.EndUpdate();

                if (_soundClipList.Items.Count > 0) _soundClipList.SelectedIndex = 0;
                if (_soundStatus != null)
                    _soundStatus.Text = bank.Display + "：共 " + _soundClips.Count + " 段";
            }
            catch (Exception ex)
            {
                if (_soundStatus != null) _soundStatus.Text = ex.Message;
            }
            finally { Cursor = Cursors.Default; }
        }

        void PlaySoundClip()
        {
            if (_soundClips == null || _soundClipList == null) return;
            int i = _soundClipList.SelectedIndex;
            if (i < 0 || i >= _soundClips.Count) return;

            try
            {
                Cursor = Cursors.WaitCursor;
                string wav = ConvertWemToWav(_soundClips[i], "sfx_" + Path.GetFileNameWithoutExtension(_soundBankFile ?? "bank") + "_" + (i + 1));
                if (wav != null) PlayAudio(wav);
                if (_soundStatus != null)
                    _soundStatus.Text = wav == null ? "这段解码失败" : ("正在播放第 " + (i + 1) + " 段");
            }
            catch (Exception ex) { if (_soundStatus != null) _soundStatus.Text = ex.Message; }
            finally { Cursor = Cursors.Default; }
        }


        Timer _soundAutoTimer;
        bool _soundAutoOn;
        int _soundAutoIndex;

        void StartSoundAutoPlay()
        {
            if (_soundClips == null || _soundClipList == null || _soundClipList.Items.Count == 0) return;

            _soundAutoOn = true;
            _soundAutoIndex = Math.Max(0, _soundClipList.SelectedIndex);
            PlaySoundClip();

            if (_soundAutoTimer == null)
            {
                _soundAutoTimer = new Timer();
                _soundAutoTimer.Interval = 500;
                _soundAutoTimer.Tick += delegate
                {
                    if (!_soundAutoOn) return;
                    if (IsAudioPlaying()) return;

                    _soundAutoIndex++;
                    if (_soundAutoIndex >= _soundClipList.Items.Count)
                    {
                        _soundAutoOn = false;
                        if (_soundAutoTimer != null) _soundAutoTimer.Stop();
                        if (_soundStatus != null) _soundStatus.Text = "自动播放结束";
                        return;
                    }
                    _soundClipList.SelectedIndex = _soundAutoIndex;
                    PlaySoundClip();
                };
            }
            _soundAutoTimer.Start();
            if (_soundStatus != null) _soundStatus.Text = "自动播放中…（点停止结束）";
        }

        void StopSoundAutoPlay()
        {
            _soundAutoOn = false;
            if (_soundAutoTimer != null) _soundAutoTimer.Stop();
        }

        void DownloadSoundClip()
        {
            if (_soundClips == null || _soundClipList == null) return;
            int i = _soundClipList.SelectedIndex;
            if (i < 0 || i >= _soundClips.Count) return;

            var dlg = new SaveFileDialog();
            dlg.Filter = "WAV (*.wav)|*.wav";
            dlg.FileName = (_soundBankFile ?? "sound") + "_" + (i + 1) + ".wav";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                Cursor = Cursors.WaitCursor;
                string wav = ConvertWemToWav(_soundClips[i], "sfx_" + (i + 1));
                if (wav == null) { if (_soundStatus != null) _soundStatus.Text = "解码失败"; return; }
                File.Copy(wav, dlg.FileName, true);
                if (_soundStatus != null) _soundStatus.Text = "已保存：" + dlg.FileName;
            }
            catch (Exception ex) { if (_soundStatus != null) _soundStatus.Text = ex.Message; }
            finally { Cursor = Cursors.Default; }
        }

        void DownloadAllSoundClips()
        {
            if (_soundClips == null || _soundClips.Count == 0) return;

            var dlg = new FolderBrowserDialog();
            dlg.Description = "选择保存到的文件夹";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            Cursor = Cursors.WaitCursor;
            int ok = 0;
            try
            {
                for (int i = 0; i < _soundClips.Count; i++)
                {
                    string wav = ConvertWemToWav(_soundClips[i], "sfx_" + (i + 1));
                    if (wav == null) continue;
                    try
                    {
                        File.Copy(wav, Path.Combine(dlg.SelectedPath,
                            (_soundBankFile ?? "sound") + "_" + (i + 1) + ".wav"), true);
                        ok++;
                    }
                    catch { }
                    if (_soundStatus != null) _soundStatus.Text = "正在导出 " + (i + 1) + "/" + _soundClips.Count;
                    Application.DoEvents();
                }
            }
            finally { Cursor = Cursors.Default; }

            if (_soundStatus != null) _soundStatus.Text = "已导出 " + ok + " 段到：" + dlg.SelectedPath;
            MessageBox.Show(this, "已导出 " + ok + " 段到：\n" + dlg.SelectedPath,
                _lang.T("dialog.info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

    }
}
