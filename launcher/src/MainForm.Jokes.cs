// MainForm.Jokes.cs - 笑话与胜率说明
//
// 两个文件，都放在 exe 旁边：
//
//   胜率说明.txt —— 战斗记录页显示。行首标签：
//        [高] 胜率 > 50%
//        [中] 胜率 = 50%
//        [低] 胜率 < 50%
//      颜色跟着标签走：高红、中橙、低绿。
//
//   一些笑话.txt —— 顶部标题右边显示，每次启动随机一条，颜色循环闪。
//      一行一条，以 // 或 # 开头的行忽略。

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
        readonly List<string> _rateHigh = new List<string>();
        readonly List<string> _rateMid = new List<string>();
        readonly List<string> _rateLow = new List<string>();

        readonly List<string> _headerJokes = new List<string>();
        readonly Random _rng = new Random();

        Label _lblJoke;

        // 循环闪烁用的颜色
        static readonly Color[] JokeColors = new Color[]
        {
            Color.FromArgb(220, 60, 50),     // 红
            Color.FromArgb(230, 130, 30),    // 橙
            Color.FromArgb(150, 160, 30),    // 黄绿
            Color.FromArgb(30, 150, 70),     // 绿
            Color.FromArgb(30, 140, 190),    // 蓝
            Color.FromArgb(120, 80, 190),    // 紫
        };

        string RateJokesPath
        {
            get
            {
                string dir = AppDir;
                return string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "胜率说明.txt");
            }
        }

        string HeaderJokesPath
        {
            get
            {
                string dir = AppDir;
                return string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "一些笑话.txt");
            }
        }

        void LoadJokes()
        {
            _rateHigh.Clear();
            _rateMid.Clear();
            _rateLow.Clear();
            _headerJokes.Clear();

            LoadRateJokes();
            LoadHeaderJokes();
            SetupHeaderJoke();
        }

        void LoadRateJokes()
        {
            try
            {
                string path = RateJokesPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw == null ? "" : raw.Trim();
                    if (line.Length == 0) continue;
                    if (line.StartsWith("//") || line.StartsWith("#")) continue;

                    List<string> target = null;
                    string body = line;

                    if (line.StartsWith("[高]")) { target = _rateHigh; body = line.Substring(3).Trim(); }
                    else if (line.StartsWith("[中]")) { target = _rateMid; body = line.Substring(3).Trim(); }
                    else if (line.StartsWith("[低]")) { target = _rateLow; body = line.Substring(3).Trim(); }

                    if (target != null && body.Length > 0) target.Add(body);
                }
            }
            catch { }
        }

        void LoadHeaderJokes()
        {
            try
            {
                string path = HeaderJokesPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw == null ? "" : raw.Trim();
                    if (line.Length == 0) continue;
                    if (line.StartsWith("//") || line.StartsWith("#")) continue;
                    _headerJokes.Add(line);
                }
            }
            catch { }
        }

        /// <summary>随机挑一条放到副标题下面，并随机一个固定颜色。</summary>
        void SetupHeaderJoke()
        {
            if (_lblJoke == null) return;

            if (_headerJokes.Count == 0)
            {
                _lblJoke.Text = "";
                return;
            }

            _lblJoke.Text = _headerJokes[_rng.Next(_headerJokes.Count)];

            // 每次启动随机一个颜色，固定不变（不闪烁）
            _lblJoke.ForeColor = JokeColors[_rng.Next(JokeColors.Length)];

            PlaceHeaderJoke();
        }

        /// <summary>放到副标题下面一行，宽度跟随窗口。</summary>
        void PlaceHeaderJoke()
        {
            if (_lblJoke == null || _lblJoke.Parent == null) return;

            // 放在副标题那一行的右侧，避开标题，避免被标题盖住
            int right = _lblJoke.Parent.ClientSize.Width - 16;
            if (_btnLang != null && _btnLang.Left > 0) right = Math.Min(right, _btnLang.Left - 12);
            int left = 18;      // 和副标题左对齐
            int width = Math.Max(200, right - left);

            _lblJoke.TextAlign = ContentAlignment.MiddleLeft;
            _lblJoke.Location = new Point(left, 58);   // 「整合配置工具」下一行
            _lblJoke.Size = new Size(width, 20);
            _lblJoke.BringToFront();
        }

        /// <summary>按胜率挑一条胜率说明。返回 null 表示没有可用文本。</summary>
        string PickRateJoke(double rate, out Color color)
        {
            List<string> pool;
            if (rate > 50.0)
            {
                pool = _rateHigh;
                color = Color.FromArgb(200, 60, 50);
            }
            else if (rate < 50.0)
            {
                pool = _rateLow;
                color = Color.FromArgb(20, 140, 60);
            }
            else
            {
                pool = _rateMid;
                color = Color.FromArgb(210, 130, 20);
            }

            if (pool.Count == 0) return null;
            return pool[_rng.Next(pool.Count)];
        }
    }
}
