// MainForm.Records.cs - 战斗记录/统计与存档同步
//
// 游戏侧的 mod 把记录写到“游戏目录”：
//   <游戏目录>\oh2_battle_log.json
//   <游戏目录>\mods\configs\offhangar2\career_records.json / crew_records.json / series_records.json
//
// 这里把它们镜像到存档目录（%APPDATA%\Wargaming.net\WorldOfTanks\offhangar2\records），
// 这样备份存档时记录也跟着走；换电脑/换存档，记录不会丢。

using System;
using System.Collections.Generic;
using System.IO;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        static readonly string[] RecordFiles = new string[]
        {
            "oh2_battle_log.json",
            "career_records.json",
            "crew_records.json",
            "series_records.json",
        };

        /// <summary>%APPDATA%\Wargaming.net\WorldOfTanks\offhangar2</summary>
        static string SaveRootDir
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(Path.Combine(Path.Combine(appData,
                    "Wargaming.net"), "WorldOfTanks"), "offhangar2"));
            }
        }

        static string SaveRecordsDir
        {
            get { return Path.Combine(SaveRootDir, "records"); }
        }

        string GameDirForRecords
        {
            get
            {
                if (_game != null && _game.IsUsable) return _game.Root;
                if (!string.IsNullOrEmpty(_settings.GamePath)) return _settings.GamePath;
                return null;
            }
        }

        static string GamePathOf(string root, string name)
        {
            if (name == "oh2_battle_log.json") return Path.Combine(root, name);
            return Path.Combine(Path.Combine(Path.Combine(Path.Combine(root, "mods"),
                "configs"), "offhangar2"), name);
        }

        /// <summary>存档里的记录 → 游戏目录（进游戏/看记录前调用）。</summary>
        void SyncRecordsToGame()
        {
            try
            {
                string root = GameDirForRecords;
                if (string.IsNullOrEmpty(root) || !Directory.Exists(SaveRecordsDir)) return;
                Directory.CreateDirectory(Path.Combine(Path.Combine(Path.Combine(root, "mods"),
                    "configs"), "offhangar2"));

                foreach (string name in RecordFiles)
                {
                    string src = Path.Combine(SaveRecordsDir, name);
                    if (!File.Exists(src)) continue;
                    try { File.Copy(src, GamePathOf(root, name), true); }
                    catch { }
                }
            }
            catch { }
        }

        /// <summary>游戏目录的记录 → 存档目录（退游戏后调用）。</summary>
        void SyncRecordsFromGame()
        {
            try
            {
                string root = GameDirForRecords;
                if (string.IsNullOrEmpty(root)) return;
                Directory.CreateDirectory(SaveRecordsDir);

                foreach (string name in RecordFiles)
                {
                    string src = GamePathOf(root, name);
                    if (!File.Exists(src)) continue;
                    try { File.Copy(src, Path.Combine(SaveRecordsDir, name), true); }
                    catch { }
                }
            }
            catch { }
        }

        /// <summary>第一次跑新版：存档目录还没有记录，就把游戏目录里的搬过去。</summary>
        void MigrateRecordsIfNeeded()
        {
            try
            {
                if (!Directory.Exists(SaveRecordsDir)) SyncRecordsFromGame();
            }
            catch { }
        }
    }
}
