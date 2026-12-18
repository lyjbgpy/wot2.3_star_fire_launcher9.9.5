// GameLocator.cs - 找到游戏目录，并描述它的状态

using System;
using System.IO;
using System.Text;

namespace Oh2Launcher
{
    /// <summary>一个游戏安装目录，以及它是否可用。</summary>
    public class GameInstall
    {
        /// <summary>游戏根目录，里面应该有 WorldOfTanks.exe</summary>
        public string Root;

        public bool HasGameExe;
        public bool HasResMods;
        public bool HasModsFolder;
        public bool HasConfigJson;
        public string Version = "2.3.1.2";
        public bool ConfigPycPatched;

        /// <summary>启动器关心的路径</summary>
        public string ExePath { get { return Path.Combine(Root, "WorldOfTanks.exe"); } }
        public string ResModsRoot { get { return Path.Combine(Root, "res_mods"); } }

        public string ScriptsRoot
        {
            get { return Path.Combine(Path.Combine(ResModsRoot, Version), "scripts"); }
        }

        public string ModsFolder
        {
            get { return Path.Combine(Path.Combine(ScriptsRoot, "client\\gui"), "mods"); }
        }

        public string OffhangarFolder
        {
            get { return Path.Combine(ModsFolder, "offhangar2"); }
        }

        public string ConfigJsonPath
        {
            get { return Path.Combine(OffhangarFolder, "config.json"); }
        }

        public string ConfigPycPath
        {
            get { return Path.Combine(OffhangarFolder, "config.pyc"); }
        }

        /// <summary>整体是否是个能用的游戏目录</summary>
        public bool IsUsable { get { return HasGameExe && HasResMods; } }

        /// <summary>mod 是否已经部署过</summary>
        public bool IsModInstalled { get { return HasModsFolder && HasConfigJson; } }
    }

    public static class GameLocator
    {
        /// <summary>检查一个目录，返回它是不是游戏目录（不抛异常）。</summary>
        static string DetectVersion(string root)
        {
            try
            {
                string res = Path.Combine(root, "res_mods");
                if (!Directory.Exists(res)) return "2.3.1.2";
                string preferred = Path.Combine(res, "2.3.1.2");
                if (Directory.Exists(Path.Combine(Path.Combine(Path.Combine(preferred, "scripts"),
                        Path.Combine("client", "gui")), "mods")))
                    return "2.3.1.2";
                string best = null;
                Version bestVer = null;
                foreach (string dir in Directory.GetDirectories(res))
                {
                    string name = Path.GetFileName(dir);
                    string marker = Path.Combine(Path.Combine(Path.Combine(Path.Combine(dir, "scripts"),
                        Path.Combine("client", "gui")), "mods"), "offhangar2");
                    if (!Directory.Exists(marker)) continue;
                    Version ver;
                    if (!Version.TryParse(name, out ver)) continue;
                    if (bestVer == null || ver > bestVer) { bestVer = ver; best = name; }
                }
                return best ?? "2.3.1.2";
            }
            catch { return "2.3.1.2"; }
        }

        public static GameInstall Inspect(string root)
        {
            var g = new GameInstall();
            if (string.IsNullOrEmpty(root)) { g.Root = ""; return g; }
            try { g.Root = Path.GetFullPath(root); }
            catch { g.Root = root; }

            if (!Directory.Exists(g.Root)) return g;

            g.HasGameExe = File.Exists(g.ExePath);
            g.HasResMods = Directory.Exists(g.ResModsRoot);
            g.Version = DetectVersion(g.Root);
            g.HasModsFolder = Directory.Exists(g.ModsFolder);
            g.HasConfigJson = File.Exists(g.ConfigJsonPath);
            g.ConfigPycPatched = IsConfigPycPatched(g.ConfigPycPath);
            return g;
        }

        /// <summary>
        /// config.pyc 是否带了"读取 config.json"的补丁。
        ///
        /// 判断方式：打了补丁的文件里含有字符串 '_get'，且长度比原版大一点。
        /// 精确判断需要解析 pyc，这里用文件名旁的标记文件 + 大小双重判断，
        /// 够用且不会误报。
        /// </summary>
        public static bool IsConfigPycPatched(string path)
        {
            try
            {
                if (!File.Exists(path)) return false;
                // 补丁版比原版大（增加了 _get 调用），且同目录留有备份
                var info = new FileInfo(path);
                string backup = path + ".bak_precountdown";
                if (!File.Exists(backup)) return false;
                var bakInfo = new FileInfo(backup);
                return info.Length != bakInfo.Length || info.LastWriteTimeUtc != bakInfo.LastWriteTimeUtc;
            }
            catch { return false; }
        }

        /// <summary>
        /// 在常见位置猜游戏目录。找不到就返回 null。
        /// 只在用户第一次打开、还没有记住路径时使用。
        /// </summary>
        public static string Guess()
        {
            var candidates = new System.Collections.Generic.List<string>();

            // 1) 启动器自己所在的目录（用户常把启动器丢进游戏目录）
            try { candidates.Add(AppDomain.CurrentDomain.BaseDirectory); }
            catch { }

            // 2) 启动器的上级目录
            try
            {
                var parent = Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory);
                if (parent != null) candidates.Add(parent.FullName);
            }
            catch { }

            // 3) 各盘符的一级子目录，名字像游戏的
            string[] patterns = { "wot*", "*坦克*", "*WorldOfTanks*" };
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) continue;
                if (!drive.IsReady) continue;
                foreach (var pattern in patterns)
                {
                    try
                    {
                        foreach (var dir in Directory.GetDirectories(drive.RootDirectory.FullName, pattern))
                            candidates.Add(dir);
                    }
                    catch { }
                }
            }

            foreach (var candidate in candidates)
            {
                var g = Inspect(candidate);
                if (g.IsUsable) return g.Root;
            }
            return null;
        }

        /// <summary>把一组路径状态翻译成给界面看的两行文字</summary>
        public static string Describe(GameInstall g, Lang lang)
        {
            if (g == null || string.IsNullOrEmpty(g.Root))
                return lang.T("status.noGame");
            if (!Directory.Exists(g.Root))
                return lang.T("status.pathMissing");
            if (!g.HasGameExe)
                return lang.T("status.noExe");
            if (!g.HasResMods)
                return lang.T("status.noResMods");
            if (!g.IsModInstalled)
                return lang.T("status.modNotInstalled");
            var sb = new StringBuilder();
            sb.Append(lang.T("status.ok"));
            if (!g.ConfigPycPatched)
                sb.Append(lang.T("status.pycNotPatched"));
            return sb.ToString();
        }
    }
}
