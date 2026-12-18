// MainForm.Model3D.Dds.cs - DDS(DXT1/DXT5) 解码，供 3D 预览贴图使用
using System;
using System.IO;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        class Tex
        {
            public int W, H;
            public int[] P;   // ARGB

            /// <summary>双线性采样（减少贴图色块感）。</summary>
            public int SampleBilinear(float u, float v)
            {
                // UV 在 0..1 之外时要重复平铺，不能直接夹住
                float fx = u * (W - 1);
                float fy = v * (H - 1);
                if (float.IsNaN(fx)) fx = 0;
                if (float.IsNaN(fy)) fy = 0;
                fx = fx - (float)Math.Floor(fx / W) * W;
                fy = fy - (float)Math.Floor(fy / H) * H;
                if (fx < 0) fx += W; if (fx >= W) fx -= W;
                if (fy < 0) fy += H; if (fy >= H) fy -= H;

                int x0 = (int)fx, y0 = (int)fy;
                int x1 = x0 + 1 < W ? x0 + 1 : x0;
                int y1 = y0 + 1 < H ? y0 + 1 : y0;
                float dx = fx - x0, dy = fy - y0;

                int c00 = P[y0 * W + x0], c10 = P[y0 * W + x1];
                int c01 = P[y1 * W + x0], c11 = P[y1 * W + x1];

                int r = (int)(((c00 >> 16 & 0xFF) * (1 - dx) + (c10 >> 16 & 0xFF) * dx) * (1 - dy) +
                              ((c01 >> 16 & 0xFF) * (1 - dx) + (c11 >> 16 & 0xFF) * dx) * dy);
                int g = (int)(((c00 >> 8 & 0xFF) * (1 - dx) + (c10 >> 8 & 0xFF) * dx) * (1 - dy) +
                              ((c01 >> 8 & 0xFF) * (1 - dx) + (c11 >> 8 & 0xFF) * dx) * dy);
                int b = (int)(((c00 & 0xFF) * (1 - dx) + (c10 & 0xFF) * dx) * (1 - dy) +
                              ((c01 & 0xFF) * (1 - dx) + (c11 & 0xFF) * dx) * dy);
                int a = (int)(((c00 >> 24) * (1 - dx) + (c10 >> 24) * dx) * (1 - dy) +
                              ((c01 >> 24) * (1 - dx) + (c11 >> 24) * dx) * dy);
                return (a << 24) | (r << 16) | (g << 8) | b;
            }

            public int Sample(float u, float v)
            {
                int x = (int)(u * (W - 1));
                int y = (int)(v * (H - 1));
                if (x < 0) x = 0;
                if (x >= W) x = W - 1;
                if (y < 0) y = 0;
                if (y >= H) y = H - 1;
                return P[y * W + x];
            }
        }

        static void Rgb565(int c, out int r, out int g, out int b)
        {
            r = ((c >> 11) & 0x1F) * 255 / 31;
            g = ((c >> 5) & 0x3F) * 255 / 63;
            b = (c & 0x1F) * 255 / 31;
        }

        /// <summary>解 DDS（DXT1 / DXT3 / DXT5 / 32 位），返回 ARGB 像素。</summary>
        static Tex LoadDds(byte[] d)
        {
            if (d == null || d.Length < 128) return null;
            if (d[0] != (byte)'D' || d[1] != (byte)'D' || d[2] != (byte)'S' || d[3] != (byte)' ')
                return null;

            int h = BitConverter.ToInt32(d, 12);
            int w = BitConverter.ToInt32(d, 16);
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096) return null;

            uint pfFlags = BitConverter.ToUInt32(d, 80);
            string fourcc = System.Text.Encoding.ASCII.GetString(d, 84, 4);

            var t = new Tex();
            t.W = w; t.H = h;
            t.P = new int[w * h];

            if ((pfFlags & 0x4) == 0 || fourcc.Trim('\0').Length == 0)
            {
                int off = 128;
                for (int i = 0; i < w * h; i++)
                {
                    if (off + 3 >= d.Length) break;
                    int b0 = d[off], g0 = d[off + 1], r0 = d[off + 2], a0 = d[off + 3];
                    t.P[i] = (a0 << 24) | (r0 << 16) | (g0 << 8) | b0;
                    off += 4;
                }
                return t;
            }

            int blockSize = (fourcc == "DXT1") ? 8 : 16;
            int off2 = 128;
            int bw = (w + 3) / 4, bh = (h + 3) / 4;

            for (int by = 0; by < bh; by++)
            {
                for (int bx = 0; bx < bw; bx++)
                {
                    if (off2 + blockSize > d.Length) return t;

                    int c0 = BitConverter.ToUInt16(d, off2);
                    int c1 = BitConverter.ToUInt16(d, off2 + 2);
                    int r0, g0, b0, r1, g1, b1;
                    Rgb565(c0, out r0, out g0, out b0);
                    Rgb565(c1, out r1, out g1, out b1);

                    int idxOff = off2 + 4;
                    if (blockSize == 16) idxOff = off2 + 8;
                    uint bits = BitConverter.ToUInt32(d, idxOff);

                    int a0 = 255, a1 = 255;
                    long abits = 0;
                    if (blockSize == 16)
                    {
                        a0 = d[off2];
                        a1 = d[off2 + 1];
                        for (int k = 0; k < 6; k++) abits |= (long)d[off2 + 2 + k] << (8 * k);
                    }

                    for (int py = 0; py < 4; py++)
                    {
                        for (int px = 0; px < 4; px++)
                        {
                            int code = (int)((bits >> (2 * (py * 4 + px))) & 3);
                            int rr, gg, bb, aa = 255;

                            if (code == 0) { rr = r0; gg = g0; bb = b0; }
                            else if (code == 1) { rr = r1; gg = g1; bb = b1; }
                            else if (code == 2)
                            {
                                rr = (2 * r0 + r1) / 3;
                                gg = (2 * g0 + g1) / 3;
                                bb = (2 * b0 + b1) / 3;
                            }
                            else
                            {
                                if (c0 > c1 || blockSize == 16)
                                {
                                    rr = (r0 + 2 * r1) / 3;
                                    gg = (g0 + 2 * g1) / 3;
                                    bb = (b0 + 2 * b1) / 3;
                                }
                                else { rr = 0; gg = 0; bb = 0; aa = 0; }
                            }

                            if (blockSize == 16 && code < 3)
                            {
                                int acode = (int)((abits >> (3 * (py * 4 + px))) & 7);
                                if (acode == 0) aa = a0;
                                else if (acode == 1) aa = a1;
                                else if (a0 > a1) aa = ((8 - acode) * a0 + (acode - 1) * a1) / 7;
                                else if (acode == 6) aa = 0;
                                else if (acode == 7) aa = 255;
                                else aa = ((6 - acode) * a0 + (acode - 1) * a1) / 5;
                            }

                            int x = bx * 4 + px, y = by * 4 + py;
                            if (x >= w || y >= h) continue;
                            t.P[y * w + x] = (aa << 24) | (rr << 16) | (gg << 8) | bb;
                        }
                    }
                    off2 += blockSize;
                }
            }
            return t;
        }
    }
}
