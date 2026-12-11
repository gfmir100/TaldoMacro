using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace TinyTaskPro
{
    /// <summary>
    /// Fast "find this small picture on screen" matcher.
    /// Coarse pass: a handful of high-contrast sample pixels, stepped over the
    /// search image. Refine pass: full zero-mean normalized cross-correlation
    /// around the best candidates. Works on plain grayscale, no dependencies.
    /// </summary>
    internal static class ImageMatch
    {
        private const int SAMPLE_COLS = 6;
        private const int SAMPLE_ROWS = 4;
        private const int TOP_CANDIDATES = 5;

        public static Point? Find(Bitmap screen, Bitmap template, double minScore, out double bestScore)
        {
            bestScore = 0.0;
            if (screen == null || template == null) return null;
            int sw = screen.Width, sh = screen.Height, tw = template.Width, th = template.Height;
            if (tw < 4 || th < 4 || tw > sw || th > sh) return null;

            byte[] hay = ToGray(screen, out sw, out sh);
            byte[] tmp = ToGray(template, out tw, out th);
            if (hay == null || tmp == null) return null;

            int count;
            int[] sx, sy;
            BuildSamples(tmp, tw, th, out sx, out sy, out count);
            if (count == 0) return null;

            int step = 1;            // pixel-exact scan; early pruning keeps it fast
            int maxX = sw - tw;
            int maxY = sh - th;

            long[] bestSad = new long[TOP_CANDIDATES];
            int[] bestX = new int[TOP_CANDIDATES];
            int[] bestY = new int[TOP_CANDIDATES];
            for (int i = 0; i < TOP_CANDIDATES; i++) { bestSad[i] = long.MaxValue; bestX[i] = -1; bestY[i] = -1; }

            for (int y = 0; y <= maxY; y += step)
            {
                for (int x = 0; x <= maxX; x += step)
                {
                    long sad = 0;
                    int k;
                    for (k = 0; k < count; k++)
                    {
                        int ox = x + sx[k];
                        int oy = y + sy[k];
                        sad += Math.Abs(hay[oy * sw + ox] - tmp[sy[k] * tw + sx[k]]);
                        if (sad >= bestSad[TOP_CANDIDATES - 1]) break;
                    }
                    if (k < count) continue;
                    InsertCandidate(bestSad, bestX, bestY, sad, x, y);
                }
            }

            int radius = 2;
            int bx = -1, by = -1;
            double best = double.NegativeInfinity;

            for (int c = 0; c < TOP_CANDIDATES; c++)
            {
                if (bestX[c] < 0) continue;
                int x0 = Math.Max(0, bestX[c] - radius);
                int x1 = Math.Min(maxX, bestX[c] + radius);
                int y0 = Math.Max(0, bestY[c] - radius);
                int y1 = Math.Min(maxY, bestY[c] + radius);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        double score = Ncc(hay, sw, x, y, tmp, tw, th);
                        if (score > best) { best = score; bx = x; by = y; }
                    }
                }
            }

            bestScore = best;
            if (bx < 0 || best < minScore) return null;
            return new Point(bx, by);
        }

        private static void InsertCandidate(long[] sads, int[] xs, int[] ys, long sad, int x, int y)
        {
            int pos = -1;
            for (int i = 0; i < sads.Length; i++)
            {
                if (sad < sads[i]) { pos = i; break; }
            }
            if (pos < 0) return;
            for (int i = sads.Length - 1; i > pos; i--)
            {
                sads[i] = sads[i - 1];
                xs[i] = xs[i - 1];
                ys[i] = ys[i - 1];
            }
            sads[pos] = sad;
            xs[pos] = x;
            ys[pos] = y;
        }

        private static void BuildSamples(byte[] t, int tw, int th, out int[] sx, out int[] sy, out int count)
        {
            int cols = Math.Min(SAMPLE_COLS, Math.Max(2, tw - 2));
            int rows = Math.Min(SAMPLE_ROWS, Math.Max(2, th - 2));
            sx = new int[cols * rows];
            sy = new int[cols * rows];
            count = 0;
            for (int cy = 0; cy < rows; cy++)
            {
                for (int cx = 0; cx < cols; cx++)
                {
                    int x0 = 1 + cx * (tw - 2) / cols;
                    int x1 = 1 + (cx + 1) * (tw - 2) / cols;
                    int y0 = 1 + cy * (th - 2) / rows;
                    int y1 = 1 + (cy + 1) * (th - 2) / rows;
                    if (x1 <= x0) x1 = x0 + 1;
                    if (y1 <= y0) y1 = y0 + 1;
                    int bestGrad = -1;
                    int bx = (x0 + x1) / 2, by = (y0 + y1) / 2;
                    for (int y = y0; y < y1 && y < th; y++)
                    {
                        for (int x = x0; x < x1 && x < tw; x++)
                        {
                            int gx = Math.Abs(t[y * tw + Math.Min(tw - 1, x + 1)] - t[y * tw + Math.Max(0, x - 1)]);
                            int gy = Math.Abs(t[Math.Min(th - 1, y + 1) * tw + x] - t[Math.Max(0, y - 1) * tw + x]);
                            int grad = gx + gy;
                            if (grad > bestGrad) { bestGrad = grad; bx = x; by = y; }
                        }
                    }
                    sx[count] = bx;
                    sy[count] = by;
                    count++;
                }
            }
        }

        private static double Ncc(byte[] hay, int hw, int hx, int hy, byte[] tpl, int tw, int th)
        {
            long n = (long)tw * th;
            long sT = 0, sH = 0, sTT = 0, sHH = 0, sTH = 0;
            for (int y = 0; y < th; y++)
            {
                int ho = (hy + y) * hw + hx;
                int to = y * tw;
                for (int x = 0; x < tw; x++)
                {
                    int a = hay[ho + x];
                    int b = tpl[to + x];
                    sT += b;
                    sH += a;
                    sTT += (long)b * b;
                    sHH += (long)a * a;
                    sTH += (long)a * b;
                }
            }
            double num = (double)n * sTH - (double)sT * sH;
            double d1 = (double)n * sTT - (double)sT * sT;
            double d2 = (double)n * sHH - (double)sH * sH;
            if (d1 <= 0.0001 || d2 <= 0.0001) return -1.0;
            return num / Math.Sqrt(d1 * d2);
        }

        private static byte[] ToGray(Bitmap bmp, out int w, out int h)
        {
            w = bmp.Width;
            h = bmp.Height;
            byte[] result = new byte[w * h];
            try
            {
                using (Bitmap b32 = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(b32))
                    {
                        g.DrawImageUnscaled(bmp, 0, 0);
                    }
                    BitmapData data = b32.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        unsafe
                        {
                            byte* p = (byte*)data.Scan0;
                            int stride = data.Stride;
                            int i = 0;
                            for (int y = 0; y < h; y++)
                            {
                                byte* row = p + y * stride;
                                for (int x = 0; x < w; x++)
                                {
                                    int b = row[x * 4];
                                    int gg = row[x * 4 + 1];
                                    int r = row[x * 4 + 2];
                                    result[i++] = (byte)((r * 77 + gg * 150 + b * 29) >> 8);
                                }
                            }
                        }
                    }
                    finally { b32.UnlockBits(data); }
                }
            }
            catch { return null; }
            return result;
        }
    }
}
