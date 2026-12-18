// MainForm.VoicePreview.cs - 语音试听：从 audioww-part*.pkg 里取 bnk，切 wem，用 vgmstream 转 wav
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        static readonly Dictionary<string, string> _voiceIndex = new Dictionary<string, string>();
        static string _voiceIndexRoot;

        /// <summary>扫一遍 audioww 包，建 目录名(归一化) -> bnk 条目 的索引。</summary>
        static void BuildVoiceIndex(string gameRoot)
        {
            if (_voiceIndexRoot == gameRoot && _voiceIndex.Count > 0) return;
            _voiceIndex.Clear();
            _voiceIndexRoot = gameRoot;

            // 1) 游戏自带语音包（res/packages/audioww*.pkg）
            string pkgDir = Path.Combine(Path.Combine(gameRoot, "res"), "packages");
            if (Directory.Exists(pkgDir))
            {
                foreach (string pkg in Directory.GetFiles(pkgDir, "audioww*.pkg"))
                    AddZipSource(pkg, "pkg|" + pkg + "|");
            }

            // 2) 装成 wotmod 的语音包（修复_中国乘员语音、夏一可等）
            string modDir = Path.Combine(Path.Combine(gameRoot, "mods"), "2.3.1.2");
            if (Directory.Exists(modDir))
            {
                foreach (string mod in Directory.GetFiles(modDir, "*.wotmod"))
                    AddZipSource(mod, "zip|" + mod + "|");
            }

            // 3) 直接铺在 res_mods 里的 audioww（有人手动解压的情况）
            string loose = Path.Combine(Path.Combine(Path.Combine(gameRoot, "res_mods"), "2.3.1.2"), "audioww");
            if (Directory.Exists(loose))
            {
                foreach (string f in Directory.GetFiles(loose, "voiceover.bnk", SearchOption.AllDirectories))
                {
                    string folder = Path.GetFileName(Path.GetDirectoryName(f));
                    AddVoiceKey(folder, "file|" + f);
                }
            }
        }

        static void AddZipSource(string path, string prefix)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    foreach (var e in zip.Entries)
                    {
                        string n = e.FullName;
                        if (!n.EndsWith("voiceover.bnk", StringComparison.OrdinalIgnoreCase)) continue;
                        string folder = n.Substring(0, n.Length - "voiceover.bnk".Length).TrimEnd('/');
                        string last = folder.Substring(folder.LastIndexOf('/') + 1);
                        AddVoiceKey(last, prefix + n);
                    }
                }
            }
            catch { }
        }

        static void AddVoiceKey(string folder, string source)
        {
            string norm = Normalize(folder);
            if (norm.Length > 0 && !_voiceIndex.ContainsKey(norm))
                _voiceIndex[norm] = source;
        }

        /// <summary>按语音组名找 voiceover.bnk 的来源（pkg| / zip| / file|）。</summary>
        static string FindVoiceBankEntry(string gameRoot, string tag, string displayName)
        {
            if (string.IsNullOrEmpty(gameRoot)) return null;
            BuildVoiceIndex(gameRoot);
            if (_voiceIndex.Count == 0) return null;

            string want = Normalize(tag.Length > 0 ? tag : displayName);
            if (want.Length == 0) return null;

            string exact;
            if (_voiceIndex.TryGetValue(want, out exact)) return exact;

            string wantCore = CoreName(want);
            string best = null;
            int bestScore = 0;

            foreach (var kv in _voiceIndex)
            {
                if (kv.Key.Length == 0) continue;
                if (kv.Key.Contains(want) || want.Contains(kv.Key)) return kv.Value;

                string keyCore = CoreName(kv.Key);
                if (wantCore.Length < 4 || keyCore.Length < 4) continue;

                int score = 0;
                if (keyCore.Contains(wantCore) || wantCore.Contains(keyCore))
                    score = Math.Min(wantCore.Length, keyCore.Length);
                else
                    score = CommonPrefix(wantCore, keyCore);

                if (score >= 5 && score > bestScore)
                {
                    bestScore = score;
                    best = kv.Value;
                }
            }
            return best;
        }

        /// <summary>只留字母，并去掉 common 噪音词，方便「wt_CN2024_bmeng」对上「WT24_zh_CN_bMeng」。</summary>
        static string CoreName(string norm)
        {
            string s = norm;
            foreach (string noise in new string[] { "specialvoice", "voice", "tankmen", "lesta", "commander", "zhcn", "enus" })
                s = s.Replace(noise, "");
            var sb = new StringBuilder();
            foreach (char c in s) if (c >= 'a' && c <= 'z') sb.Append(c);
            return sb.ToString();
        }

        static int CommonPrefix(string a, string b)
        {
            int n = Math.Min(a.Length, b.Length);
            int i = 0;
            while (i < n && a[i] == b[i]) i++;
            return i;
        }

        /// <summary>取出 bnk 内容。source 形如 pkg|路径|条目、zip|路径|条目、file|完整路径。</summary>
        static byte[] ReadVoiceBank(string gameRoot, string source)
        {
            if (string.IsNullOrEmpty(source)) return null;

            try
            {
                if (source.StartsWith("file|", StringComparison.Ordinal))
                {
                    string p = source.Substring(5);
                    return File.Exists(p) ? File.ReadAllBytes(p) : null;
                }

                int p1 = source.IndexOf('|');
                int p2 = source.IndexOf('|', p1 + 1);
                if (p1 < 0 || p2 < 0) return null;

                string container = source.Substring(p1 + 1, p2 - p1 - 1);
                string entry = source.Substring(p2 + 1);

                using (var fs = new FileStream(container, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    var e = zip.GetEntry(entry);
                    if (e == null) return null;
                    using (var s = e.Open())
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
            }
            catch { return null; }
        }

        static readonly List<string> _tmpKeep = new List<string>();

        static string writes(string entry, byte[] data)
        {
            string dir = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "voices");
            try { Directory.CreateDirectory(dir); } catch { }
            string safe = entry.Replace('/', '_').Replace(':', '_');
            if (safe.Length > 60) safe = safe.Substring(safe.Length - 60);
            string path = Path.Combine(dir, "_bnk_" + safe);
            try { File.WriteAllBytes(path, data); } catch { return null; }
            return path;
        }

        static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant())
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>从 .bnk 里取一个 wem（取最长的那个，通常是一句完整语音）。</summary>
        static byte[] ExtractLongestWem(byte[] bnk)
        {
            if (bnk == null || bnk.Length < 64) return null;
            int didx = IndexOf(bnk, Encoding.ASCII.GetBytes("DIDX"));
            int data = IndexOf(bnk, Encoding.ASCII.GetBytes("DATA"));
            if (didx < 0 || data < 0) return null;

            int count = (int)BitConverter.ToUInt32(bnk, didx + 4) / 12;
            int dataStart = data + 8;

            int bestOff = -1, bestLen = 0;
            for (int i = 0; i < count; i++)
            {
                int p = didx + 8 + i * 12;
                if (p + 12 > bnk.Length) break;
                int off = (int)BitConverter.ToUInt32(bnk, p + 4);
                int len = (int)BitConverter.ToUInt32(bnk, p + 8);
                if (len <= 0) continue;
                if (dataStart + off + len > bnk.Length) continue;
                if (len > bestLen) { bestLen = len; bestOff = off; }
            }
            if (bestOff < 0) return null;

            var wem = new byte[bestLen];
            Array.Copy(bnk, dataStart + bestOff, wem, 0, bestLen);
            return wem;
        }

        /// <summary>把 bnk 里所有 wem 都取出来（按数据顺序）。</summary>
        static List<byte[]> ExtractAllWems(byte[] bnk)
        {
            var list = new List<byte[]>();
            if (bnk == null || bnk.Length < 64) return list;

            int didx = IndexOf(bnk, Encoding.ASCII.GetBytes("DIDX"));
            int data = IndexOf(bnk, Encoding.ASCII.GetBytes("DATA"));
            if (didx < 0 || data < 0) return list;

            int count = (int)BitConverter.ToUInt32(bnk, didx + 4) / 12;
            int dataStart = data + 8;

            var rows = new List<int[]>();
            for (int i = 0; i < count; i++)
            {
                int p = didx + 8 + i * 12;
                if (p + 12 > bnk.Length) break;
                int off = (int)BitConverter.ToUInt32(bnk, p + 4);
                int len = (int)BitConverter.ToUInt32(bnk, p + 8);
                if (len <= 0) continue;
                if (dataStart + off + len > bnk.Length) continue;
                rows.Add(new int[] { off, len });
            }

            rows.Sort(delegate(int[] a, int[] b) { return a[0].CompareTo(b[0]); });

            foreach (var r in rows)
            {
                var wem = new byte[r[1]];
                Array.Copy(bnk, dataStart + r[0], wem, 0, r[1]);
                list.Add(wem);
            }
            return list;
        }

        static int IndexOf(byte[] hay, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= hay.Length; i++)
            {
                bool ok = true;
                for (int j = 0; j < needle.Length; j++)
                    if (hay[i + j] != needle[j]) { ok = false; break; }
                if (ok) return i;
            }
            return -1;
        }

        static string VgmstreamPath()
        {
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools");
            foreach (string p in new string[]
            {
                Path.Combine(dir, "vgmstream-cli.exe"),
                Path.Combine(Path.Combine(dir, "vgmstream"), "vgmstream-cli.exe")
            })
                if (File.Exists(p)) return p;
            return null;
        }

        /// <summary>把 wem 转成 wav，返回 wav 路径（失败返回 null）。</summary>
        static string ConvertWemToWav(byte[] wem, string tag)
        {
            string exe = VgmstreamPath();
            if (exe == null || wem == null) return null;

            string dir = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "voices");
            try { Directory.CreateDirectory(dir); } catch { }
            string wemPath = Path.Combine(dir, "_tmp_" + Normalize(tag) + ".wem");
            string wavPath = Path.Combine(dir, Normalize(tag) + ".wav");
            try
            {
                File.WriteAllBytes(wemPath, wem);
                var psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = "-o \"" + wavPath + "\" \"" + wemPath + "\"";
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(20000);
                }
                try { File.Delete(wemPath); } catch { }
                return File.Exists(wavPath) ? wavPath : null;
            }
            catch { return null; }
        }

        static void VoiceTrace(string msg)
        {
            try
            {
                string dir = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "voices");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "_debug.log"),
                    DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
