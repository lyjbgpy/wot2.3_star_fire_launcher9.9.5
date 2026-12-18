// MainForm.HistoryExtra.cs - 战斗记录增强
//
// 三个东西：
//   1. 双击一行 → 弹出这一局的全部字段
//   2. 趋势图 → 最近 20 局的胜率曲线（自绘）
//   3. 按车辆统计 → 每辆车的场次 / 胜负 / 胜率 / 平均伤害

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        Panel _trendPanel;
        ListView _lstVehicleStats;
        CheckBox _chkTrendByVehicle;
        CheckBox _chkTrendDamage;

        /// <summary>最近一次读到的战斗记录（新的在前的原始顺序）。</summary>
        List<IDictionary<string, object>> _battleEntries = new List<IDictionary<string, object>>();

        // ---------------- 每局明细 ----------------

        void ShowBattleDetail(IDictionary<string, object> entry)
        {
            if (entry == null) return;

            Func<string, string> Get = delegate(string k)
            {
                string v = Str(entry, k);
                return v == null ? "-" : v;
            };

            string result = Get("result");
            string resultText = result == "win" ? _lang.T("history.win")
                             : result == "loss" ? _lang.T("history.loss")
                             : _lang.T("history.draw");

            string reason = reasonTextFor(Get("reason"));
            if (!string.IsNullOrEmpty(reason)) resultText += "（" + reason + "）";

            string body =
                _lang.T("history.detailTime") + "：" + Get("time") + "\r\n" +
                _lang.T("history.detailVehicle") + "：" + Get("vehicle") + "\r\n" +
                _lang.T("history.detailResult") + "：" + resultText + "\r\n" +
                "\r\n" +
                _lang.T("history.detailKills") + "：" + Get("kills") + "\r\n" +
                _lang.T("history.detailDamage") + "：" + Get("damage") + "\r\n" +
                _lang.T("history.detailBlocked") + "：" + Get("blocked") + "\r\n" +
                _lang.T("history.detailAssisted") + "：" + Get("assisted") + "\r\n" +
                _lang.T("history.detailDestroyed") + "：" +
                    (Get("destroyed") == "true" ? _lang.T("history.yes") : _lang.T("history.no"));

            MessageBox.Show(this, body, _lang.T("history.detailTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>战斗记录页的 ELO 玩笑：胜率 > 50% 红字，< 50% 绿字，正好 50% 不显示。</summary>
        void UpdateEloJoke(int wins, int losses)
        {
            if (_lblEloJoke == null) return;

            int decided = wins + losses;
            if (decided <= 0)
            {
                _lblEloJoke.Visible = false;
                return;
            }

            double rate = wins * 100.0 / decided;
            Color color;
            string joke = PickRateJoke(rate, out color);
            if (string.IsNullOrEmpty(joke))
            {
                _lblEloJoke.Visible = false;
                return;
            }

            _lblEloJoke.ForeColor = color;
            _lblEloJoke.Text = joke;
            _lblEloJoke.Height = 22;
            _lblEloJoke.Visible = true;
        }

        // ---------------- 趋势图 ----------------

        /// <summary>画最近 N 局的胜率折线。</summary>
        void PaintTrendChart(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var panel = _trendPanel;
            if (panel == null) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            int w = panel.ClientSize.Width;
            int h = panel.ClientSize.Height;

            bool byVeh = _chkTrendByVehicle != null && _chkTrendByVehicle.Checked;
            bool showDmg = _chkTrendDamage != null && _chkTrendDamage.Checked;

            int padL = 44, padR = showDmg ? 56 : 12, padT = 16, padB = 26;
            int plotW = w - padL - padR;
            int plotH = h - padT - padB;

            using (var axisPen = new Pen(Color.FromArgb(210, 215, 222), 1))
            using (var gridPen = new Pen(Color.FromArgb(238, 240, 243), 1))
            using (var linePen = new Pen(Color.FromArgb(40, 130, 220), 2))
            using (var dotBrush = new SolidBrush(Color.FromArgb(40, 130, 220)))
            using (var textBrush = new SolidBrush(Color.FromArgb(120, 126, 136)))
            {
                // 横向刻度：0/50/100 用粗线，25/75 用中粗线，其余 5% 一条细线
                for (int i = 0; i <= 4; i++)
                {
                    int y = padT + plotH * i / 4;
                    bool thick = (i == 0 || i == 2 || i == 4);
                    using (var hp = new Pen(thick ? Color.FromArgb(196, 202, 210) : Color.FromArgb(224, 228, 234),
                                            thick ? 2f : 1.4f))
                        g.DrawLine(hp, padL, y, padL + plotW, y);
                    string label = (100 - i * 25).ToString() + "%";
                    var sz = g.MeasureString(label, this.Font);
                    g.DrawString(label, this.Font, textBrush, padL - sz.Width - 6, y - sz.Height / 2);
                }
                g.DrawLine(axisPen, padL, padT, padL, padT + plotH);

                // 每 5% 一条更细的辅助横线，只做参考、不加文字
                using (var minorPen = new Pen(Color.FromArgb(243, 245, 248), 1))
                {
                    for (int pct = 5; pct < 100; pct += 5)
                    {
                        if (pct % 25 == 0) continue;
                        int yMinor = padT + plotH - (int)Math.Round(plotH * pct / 100.0);
                        g.DrawLine(minorPen, padL, yMinor, padL + plotW, yMinor);
                    }
                }
                g.DrawLine(axisPen, padL, padT + plotH, padL + plotW, padT + plotH);

                // 取最近 20 局，按时间从旧到新
                int take = Math.Min(_trendLimit, _battleEntries.Count);

                // 竖线：每 5 局一条，10 的倍数加粗
                if (take > 1)
                {
                    using (var vThin = new Pen(Color.FromArgb(240, 242, 246), 1))
                    using (var vBold = new Pen(Color.FromArgb(214, 220, 228), 1.8f))
                    {
                        for (int i = 0; i < take; i += 5)
                        {
                            int vx = padL + (int)Math.Round((double)plotW * i / (take - 1));
                            bool bold = (i % 10 == 0);
                            g.DrawLine(bold ? vBold : vThin, vx, padT, vx, padT + plotH);
                        }
                    }

                    // 底部局数标注：5 / 10 / 15 / 20
                    for (int i = 5; i < take; i += 5)
                    {
                        int vx = padL + (int)Math.Round((double)plotW * i / (take - 1));
                        string lbl = i.ToString();
                        var lsz = g.MeasureString(lbl, this.Font);
                        g.DrawString(lbl, this.Font, textBrush, vx - lsz.Width / 2, padT + plotH + 4);
                    }
                }
                if (take < 1)
                {
                    string empty = _lang.T("history.trendEmpty");
                    var esz = g.MeasureString(empty, this.Font);
                    g.DrawString(empty, this.Font, textBrush,
                        padL + (plotW - esz.Width) / 2, padT + (plotH - esz.Height) / 2);
                    return;
                }

                var slice = new List<IDictionary<string, object>>();
                for (int i = take - 1; i >= 0; i--) slice.Add(_battleEntries[i]);

                // 累计胜率
                int wins = 0, decided = 0;
                var points = new List<PointF>();
                var pointLabels = new List<string>();
                for (int i = 0; i < slice.Count; i++)
                {
                    string r = Str(slice[i], "result");
                    if (r == "win") { wins++; decided++; }
                    else if (r == "loss") decided++;
                    double rate = decided > 0 ? wins * 100.0 / decided : 0;
                    float x = padL + (slice.Count == 1 ? plotW / 2f : plotW * i / (float)(slice.Count - 1));
                    float y = padT + plotH - (float)(rate / 100.0 * plotH);
                    points.Add(new PointF(x, y));
                    pointLabels.Add(decided > 0 ? ((int)Math.Round(rate)).ToString() + "%" : "");
                }

                if (!byVeh)
                {
                    if (points.Count >= 2)
                    {
                        g.DrawLines(linePen, points.ToArray());
                    }
                    foreach (var p in points)
                    {
                        g.FillEllipse(dotBrush, p.X - 2.5f, p.Y - 2.5f, 5, 5);
                    }
                }

                // 每个点上都要有一个百分比：点挨得近就上下错开，不叠在一起
                if (!byVeh)
                using (var tinyFont = new Font(Font.FontFamily, 7f, FontStyle.Regular))
                {
                    var tinyBrush = new SolidBrush(Color.FromArgb(96, 104, 118));
                    bool lastWasAbove = false;
                    float lastLabelX = -10000f;

                    for (int i = 0; i < points.Count && i < pointLabels.Count; i++)
                    {
                        string text = pointLabels[i];
                        if (string.IsNullOrEmpty(text)) continue;

                        var size = g.MeasureString(text, tinyFont);
                        bool above = true;

                        // 和上一个标签的横向距离不够，就换到另一边，保证每个点都有字
                        if (i > 0 && Math.Abs(points[i].X - lastLabelX) < size.Width + 4f)
                            above = !lastWasAbove;

                        float tx = points[i].X - size.Width / 2f;
                        float ty = above ? points[i].Y - size.Height - 2f : points[i].Y + 4f;

                        // 上面顶到画布就翻到下面，下面超出就翻回上面
                        if (ty < padT)
                        {
                            above = false;
                            ty = points[i].Y + 4f;
                        }
                        if (ty + size.Height > padT + plotH)
                        {
                            above = true;
                            ty = points[i].Y - size.Height - 2f;
                        }

                        g.DrawString(text, tinyFont, tinyBrush, tx, ty);
                        lastWasAbove = above;
                        lastLabelX = points[i].X;
                    }
                    tinyBrush.Dispose();
                }

                if (byVeh)
                {
                    var colors = new Color[]
                    {
                        Color.FromArgb(40, 130, 220), Color.FromArgb(220, 90, 70),
                        Color.FromArgb(60, 170, 100), Color.FromArgb(200, 130, 40),
                        Color.FromArgb(160, 90, 200)
                    };
                    var byVehicle = new Dictionary<string, List<int>>();
                    for (int i = 0; i < slice.Count; i++)
                    {
                        string v = Str(slice[i], "vehicle");
                        if (string.IsNullOrEmpty(v)) v = "-";
                        if (!byVehicle.ContainsKey(v)) byVehicle[v] = new List<int>();
                        byVehicle[v].Add(i);
                    }
                    var top = new List<KeyValuePair<string, List<int>>>(byVehicle);
                    top.Sort(delegate(KeyValuePair<string, List<int>> a, KeyValuePair<string, List<int>> b)
                    { return b.Value.Count.CompareTo(a.Value.Count); });

                    using (var legendFont = new Font(Font.FontFamily, 7.5f))
                    {
                        int legendY = padT + 2;
                        for (int ci = 0; ci < top.Count && ci < 5; ci++)
                        {
                            var kv = top[ci];
                            int vw = 0, vd = 0;
                            var pts = new List<PointF>();
                            foreach (int gi in kv.Value)
                            {
                                string r = Str(slice[gi], "result");
                                if (r == "win") { vw++; vd++; }
                                else if (r == "loss") vd++;
                                double rate = vd > 0 ? vw * 100.0 / vd : 0;
                                float x = padL + (slice.Count == 1 ? plotW / 2f : plotW * gi / (float)(slice.Count - 1));
                                float y = padT + plotH - (float)(rate / 100.0 * plotH);
                                pts.Add(new PointF(x, y));
                            }
                            Color col = colors[ci % colors.Length];
                            using (var pen = new Pen(col, 2))
                            using (var dot = new SolidBrush(col))
                            {
                                if (pts.Count >= 2) g.DrawLines(pen, pts.ToArray());
                                foreach (var p in pts) g.FillEllipse(dot, p.X - 2, p.Y - 2, 4, 4);
                            }
                            using (var b = new SolidBrush(col))
                                g.FillRectangle(b, padL + 4, legendY + 1, 9, 9);
                            string rateText = vd > 0 ? ((int)Math.Round(vw * 100.0 / vd)).ToString() + "%" : "-";
                            g.DrawString(kv.Key + "  " + rateText, legendFont, textBrush, padL + 18, legendY - 1);
                            legendY += 16;
                        }
                    }
                }

                if (showDmg)
                {
                    double maxD = 1.0, running = 0.0;
                    var avgs = new List<double>();
                    for (int i = 0; i < slice.Count; i++)
                    {
                        double d;
                        double.TryParse(Str(slice[i], "damage"), out d);
                        if (d < 0) d = 0;
                        running += d;
                        double avg = running / (i + 1);
                        avgs.Add(avg);
                        if (avg > maxD) maxD = avg;
                    }
                    maxD = Math.Max(100.0, Math.Ceiling(maxD / 100.0) * 100.0);

                    var dpts = new List<PointF>();
                    for (int i = 0; i < avgs.Count; i++)
                    {
                        float x = padL + (slice.Count == 1 ? plotW / 2f : plotW * i / (float)(slice.Count - 1));
                        float y = padT + plotH - (float)(avgs[i] / maxD * plotH);
                        dpts.Add(new PointF(x, y));
                    }
                    using (var dmgPen = new Pen(Color.FromArgb(230, 140, 40), 2))
                    using (var dmgDot = new SolidBrush(Color.FromArgb(230, 140, 40)))
                    {
                        if (dpts.Count >= 2) g.DrawLines(dmgPen, dpts.ToArray());
                        foreach (var p in dpts) g.FillEllipse(dmgDot, p.X - 2, p.Y - 2, 4, 4);
                    }

                    // 右侧刻度：0 / 一半 / 最大
                    for (int i = 0; i <= 2; i++)
                    {
                        double val = maxD * i / 2.0;
                        string s = ((int)Math.Round(val)).ToString();
                        var sz = g.MeasureString(s, this.Font);
                        g.DrawString(s, this.Font, textBrush, padL + plotW + 4,
                            padT + plotH - (plotH * i / 2) - sz.Height / 2);
                    }

                    // 每个点的场均伤害数值
                    using (var dmgFont = new Font(Font.FontFamily, 6.5f))
                    using (var dmgBrush = new SolidBrush(Color.FromArgb(190, 110, 30)))
                    {
                        for (int i = 0; i < dpts.Count && i < avgs.Count; i++)
                        {
                            string s = ((int)Math.Round(avgs[i])).ToString();
                            var sz = g.MeasureString(s, dmgFont);
                            float tx = dpts[i].X - sz.Width / 2;
                            float ty = dpts[i].Y - sz.Height - 2;
                            if (ty < padT) ty = dpts[i].Y + 3;
                            g.DrawString(s, dmgFont, dmgBrush, tx, ty);
                        }
                    }
                }

                // 最后一个点的数值
                double last = decided > 0 ? wins * 100.0 / decided : 0;
                // 每个点都标了百分比，左上角这条汇总就不画了，免得和点上的数字挤在一起

                // 横轴说明
                string cap = _lang.T("history.trendCaption", take);
                g.DrawString(cap, this.Font, textBrush, padL + plotW - g.MeasureString(cap, this.Font).Width, padT + plotH + 4);

            }
        }

        // ---------------- 按车辆统计 ----------------

        // ---------------- 列排序 ----------------

        int _vehicleSortColumn = -1;
        bool _vehicleSortAscending = false;

        void OnVehicleStatsColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (_lstVehicleStats == null) return;

            if (_vehicleSortColumn == e.Column)
            {
                _vehicleSortAscending = !_vehicleSortAscending;
            }
            else
            {
                _vehicleSortColumn = e.Column;
                // 数值列默认从大到小，车辆名列默认升序
                _vehicleSortAscending = e.Column == 0;
            }

            _lstVehicleStats.ListViewItemSorter = new VehicleStatsComparer(e.Column, _vehicleSortAscending);
            _lstVehicleStats.Sort();
        }

        /// <summary>数据刷新后，如果用户选过排序，保持那个排序。</summary>
        void ReapplyVehicleSort()
        {
            if (_lstVehicleStats == null || _vehicleSortColumn < 0) return;
            _lstVehicleStats.ListViewItemSorter = new VehicleStatsComparer(_vehicleSortColumn, _vehicleSortAscending);
            _lstVehicleStats.Sort();
        }

        /// <summary>把胜率趋势图导出成 PNG。</summary>
        void ExportTrendImage()
        {
            if (_trendPanel == null)
            {
                MessageBox.Show(this, _lang.T("history.noData"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var dlg = new SaveFileDialog();
            dlg.Title = _lang.T("history.exportImage");
            dlg.Filter = "PNG|*.png";
            dlg.FileName = "胜率趋势_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".png";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                _trendPanel.Refresh();
                using (var bmp = new Bitmap(_trendPanel.Width, _trendPanel.Height))
                {
                    _trendPanel.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                }
                MessageBox.Show(this, dlg.FileName, _lang.T("history.exportImage"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void RefreshVehicleStats()
        {
            if (_lstVehicleStats == null) return;
            _lstVehicleStats.Items.Clear();

            var agg = new Dictionary<string, int[]>();
            // [0]=总场 [1]=胜 [2]=负 [3]=平 [4]=总伤害 [5]=总击杀
            foreach (var e in _battleEntries)
            {
                string veh = Str(e, "vehicle");
                if (string.IsNullOrEmpty(veh)) continue;
                string r = Str(e, "result");

                int[] a;
                if (!agg.TryGetValue(veh, out a))
                {
                    a = new int[6];
                    agg[veh] = a;
                }
                a[0]++;
                if (r == "win") a[1]++;
                else if (r == "loss") a[2]++;
                else a[3]++;

                int v;
                if (int.TryParse(Str(e, "damage"), out v)) a[4] += v;
                if (int.TryParse(Str(e, "kills"), out v)) a[5] += v;
            }

            var rows = new List<KeyValuePair<string, int[]>>(agg);
            rows.Sort(delegate(KeyValuePair<string, int[]> x, KeyValuePair<string, int[]> y)
            {
                double rx = (x.Value[1] + x.Value[2]) > 0 ? x.Value[1] * 1.0 / (x.Value[1] + x.Value[2]) : -1;
                double ry = (y.Value[1] + y.Value[2]) > 0 ? y.Value[1] * 1.0 / (y.Value[1] + y.Value[2]) : -1;
                if (ry != rx) return ry.CompareTo(rx);
                return y.Value[0].CompareTo(x.Value[0]);
            });

            foreach (var kv in rows)
            {
                int[] a = kv.Value;
                int decided = a[1] + a[2];
                string rate = decided > 0 ? (a[1] * 100.0 / decided).ToString("0.0") + "%" : "-";
                string avgDmg = a[0] > 0 ? (a[4] / a[0]).ToString() : "0";

                var item = new ListViewItem(kv.Key);
                item.SubItems.Add(a[0].ToString());
                item.SubItems.Add(a[1].ToString());
                item.SubItems.Add(a[2].ToString());
                item.SubItems.Add(a[3].ToString());
                item.SubItems.Add(rate);
                item.SubItems.Add(avgDmg);
                item.SubItems.Add(a[5].ToString());
                // 排序用：下标就是列号
                item.Tag = new double[] { 0, a[0], a[1], a[2], a[3], decided > 0 ? a[1] * 100.0 / decided : -1, a[4], a[5] };
                if (decided > 0 && a[1] * 100.0 / decided >= 50) item.ForeColor = Color.FromArgb(20, 120, 40);
                else if (decided > 0) item.ForeColor = Color.FromArgb(180, 50, 50);
                _lstVehicleStats.Items.Add(item);
            }
        }
        /// <summary>把当前战斗记录导出成 CSV（Excel 可直接打开）。</summary>
        void ExportBattleCsv()
        {
            if (_battleEntries == null || _battleEntries.Count == 0)
            {
                MessageBox.Show(this, "还没有战斗记录。", _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var dlg = new SaveFileDialog();
            dlg.Filter = "CSV (*.csv)|*.csv";
            dlg.FileName = "战斗记录_" + DateTime.Now.ToString("yyyyMMdd") + ".csv";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("时间,车辆,击杀,伤害,抵挡,协助,结果,是否被击毁");
                foreach (var d in _battleEntries)
                {
                    sb.AppendLine(string.Join(",", new string[]
                    {
                        Csv(Str(d, "time")), Csv(Str(d, "vehicle")), Csv(Str(d, "kills")),
                        Csv(Str(d, "damage")), Csv(Str(d, "blocked")), Csv(Str(d, "assisted")),
                        Csv(Str(d, "result")), Csv(Str(d, "destroyed")),
                    }));
                }
                File.WriteAllText(dlg.FileName, sb.ToString(), new System.Text.UTF8Encoding(true));
                if (_statusLabel != null) _statusLabel.Text = "已导出：" + dlg.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        static string Csv(string s)
        {
            s = s ?? "";
            if (s.IndexOf(',') >= 0 || s.IndexOf('"') >= 0 || s.IndexOf('\n') >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }
    }
}

namespace Oh2Launcher
{
    /// <summary>车辆统计的列排序器：Tag 里存了按列号索引的数值。</summary>
    class VehicleStatsComparer : System.Collections.IComparer
    {
        readonly int _column;
        readonly bool _ascending;

        public VehicleStatsComparer(int column, bool ascending)
        {
            _column = column;
            _ascending = ascending;
        }

        public int Compare(object x, object y)
        {
            var a = x as ListViewItem;
            var b = y as ListViewItem;
            if (a == null || b == null) return 0;

            int result;
            if (_column <= 0)
            {
                result = string.Compare(a.Text, b.Text, StringComparison.CurrentCulture);
            }
            else
            {
                result = Value(a).CompareTo(Value(b));
            }
            return _ascending ? result : -result;
        }

        double Value(ListViewItem item)
        {
            var values = item.Tag as double[];
            if (values == null || _column >= values.Length) return 0;
            return values[_column];
        }





    }
}
