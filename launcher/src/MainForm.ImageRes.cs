// MainForm.ImageRes.cs - 游戏内图片资源浏览
//
// 图片都在 res\packages\gui*.pkg 里：车辆图标、UI 元素、载入画面、壁纸等。
// 这里按路径关键字分类，列出文件名，预览 PNG/JPG（DDS 只列出、可下载）。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        class ImageEntry
        {
            public string Display;
            public string Path;      // pkg 内路径
            public string Pkg;
            public long Size;
            public string Category;

            public override string ToString()
            {
                return Display + "   (" + Math.Max(1, Size / 1024) + " KB)";
            }
        }

        List<ImageEntry> _imageIndex;
        ListBox _imgList;
        ComboBox _imgCat;
        PictureBox _imgPreview;
        Label _imgInfo, _imgStatus;
        ImageEntry _imgCurrent;

        static readonly string[] ImageCategories = new string[]
        {
            "车辆图标", "车辆大图", "UI 界面", "载入画面", "壁纸 / 登录", "其他图片",
        };

        static bool IsImageExt(string n)
        {
            string e = Path.GetExtension(n).ToLowerInvariant();
            return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".dds" || e == ".tga";
        }

        static string ImageCategoryOf(string path)
        {
            string p = path.ToLowerInvariant();
            if (p.Contains("icons/vehicle") || p.Contains("icons\\vehicle")) return "车辆图标";
            if (p.Contains("vehicles/") && (p.EndsWith(".png") || p.EndsWith(".jpg"))) return "车辆大图";
            if (p.Contains("login") || p.Contains("wallpaper") || p.Contains("splash")) return "壁纸 / 登录";
            if (p.Contains("load") || p.Contains("loading")) return "载入画面";
            if (p.Contains("gui/maps/") || p.Contains("/ui/") || p.Contains("gui/")) return "UI 界面";
            return "其他图片";
        }

        void EnsureImageIndex()
        {
            if (_imageIndex != null) return;
            var list = new List<ImageEntry>();
            try
            {
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) { _imageIndex = list; return; }
                string dir = Path.Combine(Path.Combine(root, "res"), "packages");
                if (!Directory.Exists(dir)) { _imageIndex = list; return; }

                foreach (string pkg in Directory.GetFiles(dir, "gui*.pkg"))
                {
                    try
                    {
                        using (var fs = new FileStream(pkg, FileMode.Open, FileAccess.Read,
                                                       FileShare.ReadWrite | FileShare.Delete))
                        using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                        {
                            foreach (var e in zip.Entries)
                            {
                                if (!IsImageExt(e.FullName)) continue;
                                if (e.Length <= 0) continue;
                                var item = new ImageEntry();
                                item.Path = e.FullName;
                                item.Pkg = pkg;
                                item.Size = e.Length;
                                item.Category = ImageCategoryOf(e.FullName);
                                item.Display = e.FullName.Substring(e.FullName.LastIndexOf('/') + 1);
                                list.Add(item);
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }

            list.Sort(delegate(ImageEntry a, ImageEntry b)
            {
                int c = string.Compare(a.Category, b.Category, StringComparison.CurrentCulture);
                if (c != 0) return c;
                return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
            });
            _imageIndex = list;
        }

        void FillImageList()
        {
            if (_imgList == null) return;
            EnsureImageIndex();

            string cat = _imgCat == null ? ImageCategories[0] : Convert.ToString(_imgCat.SelectedItem);
            _imgList.BeginUpdate();
            _imgList.Items.Clear();
            foreach (var e in _imageIndex)
                if (e.Category == cat) _imgList.Items.Add(e);
            _imgList.EndUpdate();

            if (_imgList.Items.Count > 0) _imgList.SelectedIndex = 0;
            else
            {
                _imgCurrent = null;
                if (_imgPreview != null) _imgPreview.Image = null;
                if (_imgStatus != null) _imgStatus.Text = "这个分类下没有图片。";
            }
        }

        void ShowImagePreview()
        {
            _imgCurrent = _imgList == null ? null : _imgList.SelectedItem as ImageEntry;
            if (_imgPreview != null) _imgPreview.Image = null;
            if (_imgCurrent == null) { if (_imgInfo != null) _imgInfo.Text = ""; return; }

            string ext = Path.GetExtension(_imgCurrent.Path).ToLowerInvariant();
            if (_imgInfo != null)
                _imgInfo.Text = _imgCurrent.Path + "    " + Math.Max(1, _imgCurrent.Size / 1024) + " KB";

            if (ext == ".dds" || ext == ".tga")
            {
                if (_imgStatus != null) _imgStatus.Text = "DDS/TGA 格式无法直接预览，可以下载后用工具打开。";
                return;
            }

            try
            {
                using (var fs = new FileStream(_imgCurrent.Pkg, FileMode.Open, FileAccess.Read,
                                               FileShare.ReadWrite | FileShare.Delete))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    var e = zip.GetEntry(_imgCurrent.Path);
                    if (e == null) return;
                    using (var s = e.Open())
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        ms.Position = 0;
                        var img = Image.FromStream(ms);
                        if (_imgPreview != null) _imgPreview.Image = img;
                        if (_imgStatus != null) _imgStatus.Text = "尺寸 " + img.Width + " × " + img.Height;
                    }
                }
            }
            catch (Exception ex)
            {
                if (_imgStatus != null) _imgStatus.Text = "预览失败：" + ex.Message;
            }
        }

        void DownloadImage()
        {
            var e = _imgCurrent ?? (_imgList == null ? null : _imgList.SelectedItem as ImageEntry);
            if (e == null) return;

            var dlg = new SaveFileDialog();
            dlg.FileName = e.Display;
            string ext = Path.GetExtension(e.Display).ToLowerInvariant();
            dlg.Filter = ext == ".png" ? "PNG (*.png)|*.png"
                : ext == ".jpg" ? "JPEG (*.jpg)|*.jpg"
                : ext == ".dds" ? "DDS (*.dds)|*.dds"
                : "所有文件 (*.*)|*.*";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                using (var fs = new FileStream(e.Pkg, FileMode.Open, FileAccess.Read,
                                               FileShare.ReadWrite | FileShare.Delete))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    var entry = zip.GetEntry(e.Path);
                    if (entry == null) return;
                    using (var s = entry.Open())
                    using (var outFs = File.Create(dlg.FileName))
                        s.CopyTo(outFs);
                }
                if (_imgStatus != null) _imgStatus.Text = "已保存：" + dlg.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ExportImageCategory()
        {
            if (_imgList == null || _imgList.Items.Count == 0) return;

            var dlg = new FolderBrowserDialog();
            dlg.Description = "选择导出到哪个文件夹";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            int ok = 0;
            Cursor = Cursors.WaitCursor;
            try
            {
                foreach (var obj in _imgList.Items)
                {
                    var e = obj as ImageEntry;
                    if (e == null) continue;
                    try
                    {
                        string dst = Path.Combine(dlg.SelectedPath, e.Display);
                        int n = 1;
                        while (File.Exists(dst))
                        {
                            string baseName = Path.GetFileNameWithoutExtension(e.Display);
                            dst = Path.Combine(dlg.SelectedPath, baseName + "_" + n + Path.GetExtension(e.Display));
                            n++;
                        }

                        using (var fs = new FileStream(e.Pkg, FileMode.Open, FileAccess.Read,
                                                       FileShare.ReadWrite | FileShare.Delete))
                        using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                        {
                            var entry = zip.GetEntry(e.Path);
                            if (entry == null) continue;
                            using (var s = entry.Open())
                            using (var outFs = File.Create(dst))
                                s.CopyTo(outFs);
                        }
                        ok++;
                    }
                    catch { }
                    if (_imgStatus != null) _imgStatus.Text = "正在导出 " + ok + " 张…";
                }
            }
            finally { Cursor = Cursors.Default; }

            if (_imgStatus != null) _imgStatus.Text = "已导出 " + ok + " 张到：" + dlg.SelectedPath;
            MessageBox.Show(this, "已导出 " + ok + " 张图片到：\n" + dlg.SelectedPath,
                _lang.T("dialog.info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

    }
}
