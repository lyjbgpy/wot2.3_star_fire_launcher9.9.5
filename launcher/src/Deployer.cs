// Deployer.cs - 把"文件仓库"里的 mod 文件复制到游戏目录
//
// 文件仓库（payload）结构，与游戏目录镜像：
//   payload\res_mods\2.3.1.2\scripts\client\gui\mods\...
//
// 部署规则：
//   * 目标不存在        -> 复制
//   * 目标存在、内容相同  -> 跳过
//   * 目标存在、内容不同  -> 覆盖，但先把旧文件备份成 *.deploy_bak
//   * config.json 特殊：目标已存在时不覆盖（保住用户设置）

using System;
using System.Collections.Generic;
using System.IO;

namespace Oh2Launcher
{
    public class DeployResult
    {
        public int Copied;
        public int Skipped;
        public int Overwritten;
        public int Preserved;
        public List<string> Errors = new List<string>();
        /// <summary>这次部署涉及哪些顶层目录（res_mods、mods…）</summary>
        public List<string> Trees = new List<string>();
        public string Message = "";
        /// <summary>部署完还缺多少文件（没复制成功的）</summary>
        public int Missing;
        public List<string> MissingSample = new List<string>();
    }

    public static class Deployer
    {
        public const string PAYLOAD_FOLDER = "payload";
        public const string PROTECTED_FILE = "config.json";

        /// <summary>
        /// Windows 的 MAX_PATH 是 260 字符，而 offhangar2 的 native_shop 里有
        /// 几个文件加上游戏目录前缀后就超了（例如
        /// payment-method-list-bottom-shadow-long.png）。File.Copy 会抛
        /// PathTooLongException，结果就是"部署少一个文件"，在别人机器上
        /// 表现为商店某个图标裂开。
        ///
        /// `\\?\` 前缀让 Win32 API 跳过长度校验，不需要改注册表，
        /// 也不需要用户开启 LongPathsEnabled。
        /// </summary>
        public static string LongPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (path.StartsWith(@"\\?\")) return path;
            if (path.Length < 180) return path;

            // 注意：不能用 Path.GetFullPath 来规范化。
            // .NET 4.x 下它自己对超过 260 字符的路径就抛 PathTooLongException，
            // 于是 catch 一路把原路径返回，前缀永远加不上 —— 这正是最初
            // 部署少 41 个文件的真正原因。
            bool absolute = (path.Length >= 2 && path[1] == ':')
                            || path.StartsWith(@"\\");
            if (!absolute)
            {
                try { path = Path.GetFullPath(path); }
                catch { return path; }
            }
            if (path.StartsWith(@"\\")) return @"\\?\UNC\" + path.Substring(2);
            return @"\\?\" + path;
        }

        /// <summary>
        /// 取目录名，不调用 Path.GetDirectoryName。
        ///
        /// .NET 4.0 的 Path.GetDirectoryName / GetFileName 对超过 260 字符的
        /// 路径**自己**就抛 PathTooLongException（包装成 ArgumentException，
        /// 消息"路径中具有非法字符"）。这就是部署少几十个文件的真正原因：
        /// 失败发生在取出目录名这一步，还没走到复制。
        /// 纯字符串处理没有这个限制。
        /// </summary>
        internal static bool DbOn = false;
        static void DbLog(string s)
        {
            if (!DbOn) return;
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "deploy.log"), s + "\r\n", System.Text.Encoding.UTF8); }
            catch { }
        }

        public static string DirName(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            int i = path.LastIndexOfAny(new char[] { '\\', '/' });
            if (i < 0) return "";
            if (i == 2 && path.Length > 1 && path[1] == ':') return path.Substring(0, 3);
            return path.Substring(0, i);
        }

        /// <summary>取文件名，同样绕开 Path.GetFileName 的长度限制</summary>
        public static string BaseName(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            int i = path.LastIndexOfAny(new char[] { '\\', '/' });
            return i < 0 ? path : path.Substring(i + 1);
        }

        // ------------------------------------------------------------------
        // 长路径必须走 Win32。
        //
        // 只加 `\\?\` 前缀是不够的：.NET 4.0 的 System.IO 在调 CopyFile /
        // CreateDirectory 之前会自己做一次 MAX_PATH 检查，超了直接抛
        // ArgumentException("路径中具有非法字符")，前缀根本到不了内核。
        // 真正的长路径支持要 .NET 4.6.2+ 加运行时开关，而别人机器上的
        // .NET 版本不可控。
        //
        // 所以超过 240 字符的路径一律交给 kernel32，短路径仍走托管 API。
        // ------------------------------------------------------------------
        [System.Runtime.InteropServices.DllImport("kernel32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern bool CopyFileW(string existingFile, string newFile, bool failIfExists);

        [System.Runtime.InteropServices.DllImport("kernel32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern bool CreateDirectoryW(string path, IntPtr security);

        [System.Runtime.InteropServices.DllImport("kernel32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern uint GetFileAttributesW(string path);

        [System.Runtime.InteropServices.DllImport("kernel32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFileW(string path);

        const uint INVALID_FILE_ATTRIBUTES = 0xFFFFFFFF;
        const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;

        public static bool IsLong(string path)
        {
            return path != null && path.Length >= 180;
        }

        static bool DirExistsNative(string path)
        {
            uint attr = GetFileAttributesW(LongPath(path));
            return attr != INVALID_FILE_ATTRIBUTES && (attr & FILE_ATTRIBUTE_DIRECTORY) != 0;
        }

        static bool FileExistsNative(string path)
        {
            uint attr = GetFileAttributesW(LongPath(path));
            return attr != INVALID_FILE_ATTRIBUTES && (attr & FILE_ATTRIBUTE_DIRECTORY) == 0;
        }

        public static bool MakeDirPublic(string path) { MakeDir(path); return DirExistsNative(path); }

        public static bool CopyOne(string from, string to) { try { CopyFile(from, to, true); return true; } catch { return false; } }

        static void MakeDir(string path)
        {
            if (IsLong(path)) { CreateDirectoryW(LongPath(path), IntPtr.Zero); return; }
            try { Directory.CreateDirectory(path); }
            catch { }
        }

        static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (IsLong(path))
            {
                if (DirExistsNative(path)) return;
            }
            else if (Directory.Exists(path)) return;

            string parent = DirName(path);
            if (!string.IsNullOrEmpty(parent) && parent != path) EnsureFolder(parent);
            MakeDir(path);
        }

        public static bool FileExists(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (IsLong(path)) return FileExistsNative(path);
            try { return File.Exists(path); }
            catch { return false; }
        }

        static void DeleteIfExists(string path)
        {
            if (!FileExists(path)) return;
            if (IsLong(path)) { DeleteFileW(LongPath(path)); return; }
            try { File.Delete(path); } catch { }
        }

        static void CopyFile(string from, string to, bool overwrite)
        {
            bool longFrom = IsLong(from);
            bool longTo = IsLong(to);

            if (!longFrom && !longTo)
            {
                File.Copy(from, to, overwrite);
                return;
            }

            // 长路径：交给 kernel32，它认 `\\?\` 前缀
            if (!overwrite && FileExists(to)) return;
            if (CopyFileW(LongPath(from), LongPath(to), !overwrite)) return;

            // Win32 也失败时，退回流式复制
            using (var input = File.OpenRead(LongPath(from)))
            using (var output = File.Create(LongPath(to)))
            {
                var buffer = new byte[64 * 1024];
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                    output.Write(buffer, 0, n);
            }
        }

        /// <summary>payload 目录（与 exe 同级的 payload 文件夹）</summary>
        public static string PayloadRoot
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PAYLOAD_FOLDER); }
        }

        /// <summary>payload 里的 res_mods 子树（用于统计和单文件部署）</summary>
        public static string PayloadResMods
        {
            get { return Path.Combine(Path.Combine(PayloadRoot, "res_mods"), "2.3.1.2"); }
        }

        public static bool HasPayload
        {
            get { return Directory.Exists(PayloadResMods); }
        }

        /// <summary>统计 payload 里的文件数，用于界面提示</summary>
        public static int CountPayloadFiles()
        {
            try
            {
                if (!HasPayload) return 0;
                return Directory.GetFiles(PayloadResMods, "*", SearchOption.AllDirectories).Length;
            }
            catch { return 0; }
        }

        /// <summary>payload 的总字节数，用于部署前的空间检查</summary>
        public static long PayloadBytes()
        {
            try
            {
                if (!HasPayload) return 0;
                long total = 0;
                foreach (string f in Directory.GetFiles(PayloadResMods, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; }
                    catch { }
                }
                return total;
            }
            catch { return 0; }
        }

        /// <summary>
        /// 部署前估算需要的空间，并和目标盘的剩余空间比较。
        ///
        /// 为什么要提前算：556 MB 的 mod 装到一半没空间了，用户看到的是一堆
        /// "磁盘空间不足"的错误弹窗，而真正的原因（该清盘了）要翻半天才看得懂。
        /// 只有目标目录里还不存在的文件才需要空间，所以比 payload 总大小要小。
        /// </summary>
        public static bool CheckSpace(string targetRoot, out long needed, out long free)
        {
            needed = 0;
            free = 0;
            try
            {
                if (!HasPayload) return false;

                string target = Path.Combine(Path.Combine(targetRoot, "res_mods"), "2.3.1.2");
                foreach (string src in Directory.GetFiles(PayloadResMods, "*", SearchOption.AllDirectories))
                {
                    string rel = src.Substring(PayloadResMods.Length).TrimStart('\\', '/');
                    string dst = Path.Combine(target, rel);
                    long size = 0;
                    try { size = new FileInfo(src).Length; } catch { }
                    if (!FileExists(dst)) needed += size;
                }
                // 留 64 MB 余量，别把盘刚好填满
                needed += 64L * 1024 * 1024;

                string root = Path.GetPathRoot(Path.GetFullPath(targetRoot));
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (string.Equals(drive.Name, root, StringComparison.OrdinalIgnoreCase) && drive.IsReady)
                    {
                        free = drive.AvailableFreeSpace;
                        break;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
        /// <summary>启动前必须存在的关键文件（缺了游戏会 import 失败）。</summary>
        static readonly string[] CriticalRelPaths = new string[]
        {
            @"res_mods\2.3.1.2\scripts\client\gui\mods\offhangar2\simulation\__init__.pyc",
            @"res_mods\2.3.1.2\scripts\client\gui\mods\offhangar2\simulation\runtime.pyc",
            @"res_mods\2.3.1.2\scripts\client\gui\mods\oh2_native_missions\__init__.pyc",
            @"res_mods\2.3.1.2\scripts\client\gui\mods\mod_zzzzzzz_oh2_botfight.pyc",
            @"res_mods\2.3.1.2\scripts\client\gui\mods\mod_offhangar2.pyc",
        };

        /// <summary>缺几个关键文件（0 = 部署完整）。</summary>
        public static int CountMissingCritical(string targetRoot)
        {
            int n = 0;
            try
            {
                if (string.IsNullOrEmpty(targetRoot)) return 0;
                foreach (string rel in CriticalRelPaths)
                {
                    string p = Path.Combine(targetRoot, rel);
                    if (!File.Exists(p)) n++;
                }
            }
            catch { }
            return n;
        }

        /// <summary>执行部署。targetRoot 是游戏根目录。</summary>
        /// <summary>
        /// 执行部署：把 payload 下的每一个顶层目录（res_mods、mods…）镜像到游戏根目录。
        ///
        /// 早期版本只部署 res_mods，但 8.5.1 的启动器包还带 mods\2.3.1.2\*.wotmod
        /// 三个插件（rocket-fix / skinrestore / profileforge），少了它们开局会报错。
        /// 所以这里不再写死 res_mods，而是照 payload 的结构整体镜像。
        /// </summary>

        /// <summary>
        /// 删掉游戏根目录的 data.wgpc（WG 的包索引缓存）。
        /// 加/减 mod 后索引可能还是旧的，会导致「装了没生效」。
        /// </summary>
        public static void ClearWgpc(string gameRoot)
        {
            try
            {
                if (string.IsNullOrEmpty(gameRoot)) return;
                string[] candidates = new string[]
                {
                    Path.Combine(gameRoot, "data.wgpdc"),
                    Path.Combine(Path.Combine(gameRoot, "res"), "data.wgpdc"),
                    Path.Combine(gameRoot, "data.wgpc"),
                    Path.Combine(Path.Combine(gameRoot, "res"), "data.wgpc"),
                };
                foreach (string p in candidates)
                {
                    try
                    {
                        if (File.Exists(p)) { File.Delete(p); DbLog("deleted wgpc: " + p); }
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static DeployResult Deploy(string targetRoot, Action<int, int, string> progress = null)
        {
            var result = new DeployResult();
            try
            {
                if (!HasPayload)
                {
                    result.Message = "payload 不存在: " + PayloadRoot;
                    return result;
                }

                string[] topDirs = Directory.GetDirectories(PayloadRoot);
                if (topDirs.Length == 0)
                {
                    result.Message = "payload 是空的: " + PayloadRoot;
                    return result;
                }

                // 部署前先清空 res_mods\2.3.1.2：玩家自己塞进去的旧文件全部删掉，
                // 避免旧版脚本 / 残留 wotmod 和新部署的内容混在一起。
                string resMods = Path.Combine(Path.Combine(targetRoot, "res_mods"), "2.3.1.2");
                // 部署会清空 res_mods，先把用户的 config.json 读进内存，部署完再放回去
                byte[] savedConfig = null;
                string savedConfigPath = Path.Combine(resMods,
                    Path.Combine(Path.Combine(Path.Combine(Path.Combine("scripts", "client"), "gui"), "mods"),
                        Path.Combine("offhangar2", "config.json")));
                try
                {
                    if (File.Exists(savedConfigPath)) savedConfig = File.ReadAllBytes(savedConfigPath);
                }
                catch { }
                try
                {
                    if (Directory.Exists(resMods)) Directory.Delete(resMods, true);
                }
                catch (Exception ex)
                {
                    DbLog("清空 res_mods 失败（可能游戏还开着）：" + ex.Message);
                }

                int totalFiles = 0;
                foreach (string d in topDirs)
                    totalFiles += Directory.GetFiles(d, "*", SearchOption.AllDirectories).Length;
                int doneFiles = 0;


                foreach (string sourceDir in topDirs)
                {
                    string topName = BaseName(sourceDir);
                    string targetDir = Path.Combine(targetRoot, topName);
                    EnsureFolder(targetDir);
                    result.Trees.Add(topName);

                    string[] files = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories);
                    foreach (string src in files)
                    {
                        string dst = "";
                        try
                        {
                            string rel = src.Substring(sourceDir.Length).TrimStart('\\', '/');
                            dst = Path.Combine(targetDir, rel);
                            EnsureFolder(DirName(dst));

                            bool exists = FileExists(dst);

                            // config.json 已存在时不动它：用户的设置比默认值重要
                            if (exists && string.Equals(BaseName(dst), PROTECTED_FILE,
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                result.Preserved++;
                                continue;
                            }

                            if (exists && SameContent(src, dst))
                            {
                                result.Skipped++;
                                continue;
                            }

                            if (exists)
                            {
                                try { CopyFile(dst, dst + ".deploy_bak", true); }
                                catch { }
                                result.Overwritten++;
                            }
                            else
                            {
                                result.Copied++;
                            }

                            CopyFile(src, dst, true);
                            doneFiles++;
                            if (progress != null && (doneFiles % 25 == 0 || doneFiles >= totalFiles))
                            {
                                try { progress(doneFiles, totalFiles, rel); } catch { }
                            }
                            {
                            }
                        }
                        catch (Exception ex)
                        {
                            if (result.Errors.Count < 20)
                            {
                                string shown = "";
                                try { shown = BaseName(src); } catch { shown = "?"; }
                                string tail = "";
                                try { tail = dst.Substring(Math.Max(0, dst.Length - 45)); } catch { }
                                result.Errors.Add(shown + " | " + ex.GetType().Name + ": " +
                                    ex.Message + " | dstlen=" + dst.Length + " | ..." + tail);
                            }
                        }
                    }
                }


                if (savedConfig != null)
                {
                    try
                    {
                        EnsureFolder(DirName(savedConfigPath));
                        File.WriteAllBytes(savedConfigPath, savedConfig);
                        result.Preserved++;
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                result.Message = ex.Message;
            }

            try { CountMissing(targetRoot, result); } catch { }
            // 加/减 mod 后 WG 的包索引会过期，删掉让游戏重新生成
            ClearWgpc(targetRoot);
            return result;
        }

        /// <summary>部署后核对：payload 里有哪些文件没落到目标目录。</summary>
        static void CountMissing(string targetRoot, DeployResult result)
        {
            try
            {
                if (!HasPayload) return;
                foreach (string sourceDir in Directory.GetDirectories(PayloadRoot))
                {
                    string topName = BaseName(sourceDir);
                    string targetDir = Path.Combine(targetRoot, topName);
                    foreach (string src in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
                    {
                        string rel = src.Substring(sourceDir.Length).TrimStart('\\', '/');
                        string dst = Path.Combine(targetDir, rel);
                        if (FileExists(dst)) continue;
                        result.Missing++;
                        if (result.MissingSample.Count < 8)
                            result.MissingSample.Add(rel);
                    }
                }
            }
            catch { }
        }


        /// <summary>
        /// 清空式重新部署：把 res_mods\2.3.1.2 整个挪走（做回滚点），再全量部署，
        /// 最后把原来的 config.json 放回去。部署失败会自动回滚。
        /// </summary>
        public static DeployResult Redeploy(string targetRoot, Action<int, int, string> progress = null)
        {
            string resMods = Path.Combine(Path.Combine(targetRoot, "res_mods"), "2.3.1.2");
            if (!Directory.Exists(resMods))
                return Deploy(targetRoot, progress);

            // 1) 先把 config.json 记到内存里（用户的设置优先）
            var saved = new System.Collections.Generic.Dictionary<string, byte[]>();
            try
            {
                foreach (string f in Directory.GetFiles(resMods, PROTECTED_FILE, SearchOption.AllDirectories))
                {
                    try { saved[f] = File.ReadAllBytes(f); } catch { }
                }
            }
            catch { }

            // 2) 旧目录改名当回滚点
            string backup = resMods + ".old-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            bool moved = false;
            try
            {
                Directory.Move(resMods, backup);
                moved = true;
            }
            catch
            {
                try { Directory.Delete(resMods, true); } catch { }
            }

            // 3) 全量部署
            DeployResult r = Deploy(targetRoot, progress);

            if (r.Message.Length > 0 || r.Errors.Count > 0)
            {
                if (moved)
                {
                    try
                    {
                        if (Directory.Exists(resMods)) Directory.Delete(resMods, true);
                        Directory.Move(backup, resMods);
                    }
                    catch { }
                }
                r.Errors.Add("重新部署失败，已尝试回滚到原目录");
                return r;
            }

            // 4) 还原 config.json
            foreach (var kv in saved)
            {
                try
                {
                    string rel = kv.Key.Substring(resMods.Length).TrimStart('\\', '/');
                    string dst = Path.Combine(resMods, rel);
                    EnsureFolder(DirName(dst));
                    File.WriteAllBytes(dst, kv.Value);
                    r.Preserved++;
                }
                catch { }
            }

            // 5) 删掉回滚点
            if (moved)
            {
                try { Directory.Delete(backup, true); } catch { }
            }

            return r;
        }

        public static bool DeployFile(string targetRoot, string relativePath, out string error)
        {
            error = "";
            try
            {
                string src = Path.Combine(PayloadResMods, relativePath);
                string dst = Path.Combine(Path.Combine(Path.Combine(targetRoot, "res_mods"), "2.3.1.2"), relativePath);
                if (!FileExists(src)) { error = "仓库里没有 " + relativePath; return false; }
                EnsureFolder(DirName(dst));
                CopyFile(src, dst, true);
                            {
                            }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>取文件大小；长路径走 Win32，失败返回 -1</summary>
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct FILETIME_T { public uint Low; public uint High; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct WIN32_FILE_ATTRIBUTE_DATA
        {
            public uint dwFileAttributes;
            public FILETIME_T ftCreationTime;
            public FILETIME_T ftLastAccessTime;
            public FILETIME_T ftLastWriteTime;
            public uint nFileSizeHigh;
            public uint nFileSizeLow;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern bool GetFileAttributesExW(string path, int infoLevel, ref WIN32_FILE_ATTRIBUTE_DATA data);

        static long SizeNative(string path)
        {
            try
            {
                WIN32_FILE_ATTRIBUTE_DATA data = new WIN32_FILE_ATTRIBUTE_DATA();
                if (!GetFileAttributesExW(LongPath(path), 0, ref data)) return -1;
                return ((long)data.nFileSizeHigh << 32) | (long)data.nFileSizeLow;
            }
            catch { return -1; }
        }

        public static long FileSize(string path)
        {
            try
            {
                if (IsLong(path)) return SizeNative(path);
                return new FileInfo(path).Length;
            }
            catch { return -1; }
        }

        /// <summary>
        /// 两个文件是否视为"同一个"。
        ///
        /// 只比大小，不逐字节比较。逐字节那版在长路径上读不了文件，
        /// 而 File.OpenRead 一旦抛异常就被 catch 成"不同"，结果是每次
        /// 部署都重写 600 多个商店图片——慢，而且没必要。
        /// 对"部署 mod 文件"这个用途，大小相同就当作相同足够了。
        /// </summary>
        static bool SameContent(string a, string b)
        {
            long lenA = FileSize(a);
            long lenB = FileSize(b);
            if (lenA < 0 || lenB < 0) return false;   // 取不到大小：当作不同，宁可重写
            return lenA == lenB;
        }
    }

    /// <summary>启动器自己的设置，存在 exe 同级 launcher.ini</summary>
    public class AppSettings
    {
        public string GamePath = "";
        public string Language = "zh";
        public string LastBackup = "";
        public string ModSource = "";   // mod 仓库目录（用户自己收集的 mod 放这里）
        public string LastClose = "";   // 上次关闭启动器的时间（ticks）
        public double StoreBalance = 6.0;   // 二雷商城余额（元）
        public long StoreSpentGold = 0;     // 商城已消耗的金币
        public string StoreBought = "";     // 商城已买的车名，逗号分隔
        public double StoreRecharged = 0;   // 商城累计充值（元）
        public string NavOrder = "";        // 左侧导航自定义顺序（逗号分隔的 key）

        static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launcher.ini"); }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    if (key == "GamePath") s.GamePath = val;
                    else if (key == "Language") s.Language = val;
                    else if (key == "LastBackup") s.LastBackup = val;
                    else if (key == "ModSource") s.ModSource = val;
                    else if (key == "LastClose") s.LastClose = val;
                    else if (key == "StoreBalance") { double b; if (double.TryParse(val, out b)) s.StoreBalance = b; }
                    else if (key == "StoreSpentGold") { long g; if (long.TryParse(val, out g)) s.StoreSpentGold = g; }
                    else if (key == "StoreBought") s.StoreBought = val;
                    else if (key == "StoreRecharged") { double r; if (double.TryParse(val, out r)) s.StoreRecharged = r; }
                    else if (key == "NavOrder") s.NavOrder = val;
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("GamePath=" + GamePath);
                sb.AppendLine("Language=" + Language);
                sb.AppendLine("LastBackup=" + LastBackup);
                sb.AppendLine("ModSource=" + ModSource);
                sb.AppendLine("LastClose=" + LastClose);
                    sb.AppendLine("StoreBalance=" + StoreBalance.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("StoreSpentGold=" + StoreSpentGold);
                sb.AppendLine("StoreBought=" + StoreBought);
                sb.AppendLine("StoreRecharged=" + StoreRecharged.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("NavOrder=" + NavOrder);
                File.WriteAllText(FilePath, sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }
    }
}
