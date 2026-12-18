// MainForm.Language.cs - 多语言：系统语言检测 + 右上角语言菜单
//
// 语言文件放在 exe 旁边的 lang\xx.txt，每行 key=value，
// 第一行可以用 #name=Español 指定菜单里显示的名字。
// 缺的键自动回退到英文（内置表），不会变成空白。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        /// <summary>按系统界面语言猜一个代码；猜不到就中文。</summary>
        static string DetectSystemLanguage()
        {
            try
            {
                string two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();

                // 有对应语言文件就用
                foreach (var kv in Lang.Available)
                    if (string.Equals(kv.Key, two, StringComparison.OrdinalIgnoreCase))
                        return two;

                // 繁体中文没有单独文件时也用简体
                if (CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                    return "zh";

                return two == "en" ? "en" : (Lang.Available.Count > 0 ? two : "zh");
            }
            catch
            {
                return "zh";
            }
        }

        /// <summary>右上角按钮：弹出语言列表。</summary>
        void ShowLanguageMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Font = new Font(Font.FontFamily, 9f, FontStyle.Regular);
            menu.ShowImageMargin = false;

            var items = new List<KeyValuePair<string, string>>(Lang.Available);
            items.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b)
            {
                return string.Compare(a.Value, b.Value, StringComparison.CurrentCultureIgnoreCase);
            });

            foreach (var kv in items)
            {
                string code = kv.Key;
                var item = new ToolStripMenuItem(kv.Value);
                item.Checked = string.Equals(code, _lang.Code, StringComparison.OrdinalIgnoreCase);
                item.Click += delegate
                {
                    _lang.SetLanguage(code);
                    _settings.Language = code;
                    try { _settings.Save(); } catch { }
                    ApplyLanguage();
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());
            var auto = new ToolStripMenuItem(_lang.T("lang.auto"));
            auto.Click += delegate
            {
                string code = DetectSystemLanguage();
                _lang.SetLanguage(code);
                _settings.Language = "";
                try { _settings.Save(); } catch { }
                ApplyLanguage();
            };
            menu.Items.Add(auto);

            menu.Show(_btnLang, new Point(0, _btnLang.Height));
        }
    }
}
