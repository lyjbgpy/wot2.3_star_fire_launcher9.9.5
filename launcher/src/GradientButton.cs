// GradientButton.cs - 每次启动随机双色渐变的按钮
//
// 用在「保存并启动游戏」上：每次启动器启动随机两个颜色，组成双色渐变。
// 不闪、不跑定时器，鼠标移上去只提亮。
//
// 只重写 OnPaint，其它行为（点击、Enabled、Anchor、快捷键）跟普通 Button 一样。

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public class GradientButton : Button
    {
        float _phase;
        bool _hover;

        public GradientButton()
        {
            SetStyle(ControlStyles.UserPaint
                   | ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;

            // 每次启动随机一个色相，双色渐变
            _phase = (float)(new Random(Guid.NewGuid().GetHashCode()).NextDouble() * 360.0);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));

            Color c1, c2;
            if (!Enabled)
            {
                c1 = Color.FromArgb(190, 194, 200);
                c2 = Color.FromArgb(160, 165, 172);
            }
            else
            {
                // 两个色相差 40 度，渐变才有层次
                c1 = Hsv(_phase, _hover ? 0.72f : 0.60f, 0.96f);
                c2 = Hsv(_phase + 40f, _hover ? 0.78f : 0.66f, 0.80f);
            }

            using (GraphicsPath path = RoundedRect(rect, 8))
            {
                using (var brush = new LinearGradientBrush(
                    new Rectangle(0, 0, Math.Max(2, Width), Math.Max(2, Height)),
                    c1, c2, 15f))
                {
                    g.FillPath(brush, path);
                }

                using (var pen = new Pen(Color.FromArgb(55, 0, 0, 0)))
                    g.DrawPath(pen, path);

                // 顶部高光，让它看起来有点凸起
                if (Enabled)
                {
                    using (var glow = new Pen(Color.FromArgb(90, 255, 255, 255)))
                    {
                        using (GraphicsPath inner = RoundedRect(
                            new Rectangle(1, 1, rect.Width - 2, rect.Height - 2), 7))
                            g.DrawPath(glow, inner);
                    }
                }
            }

            // 文字：先画一点阴影，再画白字
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                      | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            var shadow = new Rectangle(rect.X + 1, rect.Y + 1, rect.Width, rect.Height);
            TextRenderer.DrawText(g, Text, Font, shadow, Color.FromArgb(70, 0, 0, 0), flags);
            TextRenderer.DrawText(g, Text, Font, rect, Enabled ? Color.White : Color.FromArgb(245, 245, 245), flags);
        }

        /// <summary>HSV → RGB。h 是 0..360，s/v 是 0..1。</summary>
        static Color Hsv(float h, float s, float v)
        {
            h = h % 360f;
            if (h < 0f) h += 360f;

            float c = v * s;
            float x = c * (1f - Math.Abs((h / 60f) % 2f - 1f));
            float m = v - c;

            float r = 0f, gg = 0f, b = 0f;
            if (h < 60f) { r = c; gg = x; }
            else if (h < 120f) { r = x; gg = c; }
            else if (h < 180f) { gg = c; b = x; }
            else if (h < 240f) { gg = x; b = c; }
            else if (h < 300f) { r = x; b = c; }
            else { r = c; b = x; }

            return Color.FromArgb(
                (int)Math.Round((r + m) * 255f),
                (int)Math.Round((gg + m) * 255f),
                (int)Math.Round((b + m) * 255f));
        }

        /// <summary>圆角矩形路径。</summary>
        static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0 || r.Width <= d || r.Height <= d)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
