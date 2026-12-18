// AutoScale.cs - 让绝对坐标的页面跟着窗口大小走
//
// 背景：所有页面的控件位置和大小都是写死的（卡片宽 780 之类），窗口最大化
// 之后内容还堆在左上角，右边一大片空白。改用 TableLayoutPanel 重写九个页面
// 风险太大，所以这里做一件事：记住每个控件建立时的位置/大小/字号，窗口一
// 变就按同样的比例重新摆一遍。
//
// 几个取舍：
//   * 宽高各自独立缩放。窗口拉宽而高度不变时，卡片变宽但控件不纵向拉伸，
//     这符合表单类界面的直觉。
//   * 字号跟着缩放，但夹在 MIN_FONT / MAX_FONT 之间，免得最大化到 4K 时字
//    大得离谱、或者缩到最小后看不清。
//   * 只在缩放比例真的变了（超过 EPS）才动控件，避免拖拽窗口时反复重建字体。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    /// <summary>一页的自适应缩放器。</summary>
    class PageScaler
    {
        struct Item
        {
            public Control Control;
            public Rectangle Bounds;
            public float FontSize;   // 0 表示这个控件本来就没设字体
        }

        const float EPS = 0.005f;
        const float MIN_FONT = 7.0f;
        const float MAX_FONT = 20.0f;

        readonly Panel _panel;
        readonly List<Item> _items = new List<Item>();
        Size _design;
        float _lastSx = -1f;
        float _lastSy = -1f;

        public PageScaler(Panel panel)
        {
            _panel = panel;
            _panel.Resize += delegate { Apply(); };
        }

        /// <summary>记下当前布局当作基准。必须在控件都建好之后调用一次。</summary>
        public void Capture()
        {
            _items.Clear();
            Rectangle bounds = Rectangle.Empty;
            foreach (Control child in _panel.Controls)
            {
                if (child.Bounds.Width <= 0 || child.Bounds.Height <= 0) continue;
                bounds = bounds.IsEmpty
                    ? child.Bounds
                    : Rectangle.Union(bounds, child.Bounds);
            }
            if (bounds.IsEmpty) bounds = new Rectangle(0, 0, 780, 600);

            // 基准尺寸要含右侧留白，否则内容正好贴边时算出来的比例偏大
            _design = new Size(Math.Max(1, bounds.Right + 8), Math.Max(1, bounds.Bottom + 8));

            Collect(_panel);
            _lastSx = -1f;
            _lastSy = -1f;
        }

        void Collect(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                var item = new Item();
                item.Control = child;
                item.Bounds = child.Bounds;
                item.FontSize = child.Font == null ? 0f : child.Font.Size;
                _items.Add(item);
                Collect(child);
            }
        }

        void Apply()
        {
            if (_items.Count == 0 || _design.Width <= 0) return;

            float sx = _panel.ClientSize.Width / (float)_design.Width;
            float sy = _panel.ClientSize.Height / (float)_design.Height;

            // 高度不跟着放大：窗口最大化时高度也变，但把整页纵向拉伸会让
            // 行距大得难看。只允许竖向压缩（内容超出时），不允许拉伸。
            if (sy > 1f) sy = 1f;
            if (sx <= 0f) sx = 1f;
            if (sy <= 0f) sy = 1f;

            if (Math.Abs(sx - _lastSx) < EPS && Math.Abs(sy - _lastSy) < EPS) return;
            _lastSx = sx;
            _lastSy = sy;

            float fontScale = Math.Min(sx, 1.35f);

            _panel.SuspendLayout();
            try
            {
                foreach (var item in _items)
                {
                    Control c = item.Control;
                    if (c == null || c.IsDisposed) continue;

                    Rectangle r = item.Bounds;
                    int x = (int)Math.Round(r.X * sx);
                    int y = (int)Math.Round(r.Y * sy);
                    int w = (int)Math.Round(r.Width * sx);
                    int h = (int)Math.Round(r.Height * sy);
                    if (w < 1) w = 1;
                    if (h < 1) h = 1;
                    c.Bounds = new Rectangle(x, y, w, h);

                    if (item.FontSize > 0f)
                    {
                        float size = item.FontSize * fontScale;
                        if (size < MIN_FONT) size = MIN_FONT;
                        if (size > MAX_FONT) size = MAX_FONT;
                        if (Math.Abs(c.Font.Size - size) > 0.15f)
                        {
                            c.Font = new Font(c.Font.FontFamily, size,
                                              c.Font.Style, c.Font.Unit);
                        }
                    }
                }
            }
            finally
            {
                _panel.ResumeLayout();
            }
        }
    }
}
