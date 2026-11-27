using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace mage.Drawing;

// Rasteriser internals of Graphics (see the class documentation in Graphics.cs for the conventions).
public sealed unsafe partial class Graphics
{
    private Bitmap _bmp;
    private float _tx, _ty;
    private Rectangle? _clip;          // device coordinates

    // per outermost operation state (valid between Begin() and End())
    private int _depth;
    private GCHandle _pin;
    private byte* _base;
    private PixelFormat _fmt;
    private int _stride, _bpp, _w, _h;
    private Rectangle _cr;             // effective clip rectangle (bitmap bounds ∩ clip)
    private bool _over;                // SourceOver blending

    // scratch buffers, grown on demand
    private uint[] _buf = new uint[256];
    private uint[] _tmp = new uint[256];
    private int[] _xmap = new int[256];

    private Graphics(Bitmap bmp) { _bmp = bmp; }

    private int Tx => Round(_tx);
    private int Ty => Round(_ty);

    private static int Round(float v) => (int)MathF.Floor(v + 0.5f);
    /// <summary>Edge coordinate of a fill: pixel i is covered when its centre (i + 0.5) lies inside.</summary>
    private static int Edge(float v) => (int)MathF.Ceiling(v - 0.5f);

    private static uint Argb(Color c) => unchecked((uint)c.ToArgb());
    private static uint Argb(Brush b)
    {
        if (b == null) throw new ArgumentNullException(nameof(b));
        if (b is SolidBrush sb) return Argb(sb.Color);
        throw new NotSupportedException("Only SolidBrush is supported.");
    }

    private static Bitmap AsBitmap(Image image)
    {
        if (image == null) throw new ArgumentNullException(nameof(image));
        return image as Bitmap ?? throw new ArgumentException("Unsupported image type.", nameof(image));
    }

    private static void RequirePixel(GraphicsUnit unit)
    {
        if (unit != GraphicsUnit.Pixel) throw new NotSupportedException("Only GraphicsUnit.Pixel is supported.");
    }

    // ------------------------------------------------------------------ operation scope

    private readonly ref struct OpScope(Graphics g)
    {
        public void Dispose() => g.End();
    }

    private OpScope Begin()
    {
        if (_bmp == null) throw new ObjectDisposedException(nameof(Graphics));
        if (_depth++ == 0)
        {
            try
            {
                byte[] data = _bmp.Data;
                _fmt = _bmp.PixelFormat;
                if (Image.IsIndexed(_fmt))
                    throw new InvalidOperationException("A Graphics object cannot be created from an image that has an indexed pixel format.");
                _pin = GCHandle.Alloc(data, GCHandleType.Pinned);
                _base = (byte*)_pin.AddrOfPinnedObject();
                _stride = _bmp.Stride;
                _bpp = Image.GetPixelFormatSize(_fmt) / 8;
                _w = _bmp.Width; _h = _bmp.Height;
                var bounds = new Rectangle(0, 0, _w, _h);
                _cr = _clip.HasValue ? Rectangle.Intersect(bounds, _clip.Value) : bounds;
                if (_cr.Width < 0 || _cr.Height < 0) _cr = Rectangle.Empty;
                _over = CompositingMode == CompositingMode.SourceOver;
            }
            catch
            {
                _depth = 0;
                throw;
            }
        }
        return new OpScope(this);
    }

    private void End()
    {
        if (--_depth == 0)
        {
            if (_pin.IsAllocated) _pin.Free();
            _base = null;
            _bmp.Touch();
        }
    }

    // ------------------------------------------------------------------ primitives (device coordinates)

    private void Plot(int x, int y, uint c)
    {
        if (x < _cr.Left || x >= _cr.Right || y < _cr.Top || y >= _cr.Bottom) return;
        PixelRows.PutPixelAny(_fmt, _base + (long)y * _stride + (long)x * _bpp, c, _over);
    }

    /// <summary>Fill [x0,x1) x [y0,y1), clipped.</summary>
    private void FillDev(int x0, int y0, int x1, int y1, uint c, bool blend)
    {
        if (x0 < _cr.Left) x0 = _cr.Left;
        if (y0 < _cr.Top) y0 = _cr.Top;
        if (x1 > _cr.Right) x1 = _cr.Right;
        if (y1 > _cr.Bottom) y1 = _cr.Bottom;
        if (x1 <= x0 || y1 <= y0) return;
        byte* p = _base + (long)y0 * _stride + (long)x0 * _bpp;
        for (int y = y0; y < y1; y++, p += _stride)
            PixelRows.FillRowAny(_fmt, p, x1 - x0, c, blend);
    }

    private void FillSpanDev(int x0, int x1Inclusive, int y, uint c)
    {
        if (x1Inclusive >= x0) FillDev(x0, y, x1Inclusive + 1, y + 1, c, _over);
    }

    // ------------------------------------------------------------------ pen helpers

    private static int PenSize(Pen pen) => Math.Max(1, Round(pen.Width));

    private sealed class DashSpec
    {
        private readonly float[] _lens;
        private readonly float _cycle, _phase;

        private DashSpec(float[] lens, float cycle, float phase) { _lens = lens; _cycle = cycle; _phase = phase; }

        public static DashSpec From(Pen pen)
        {
            float[] pat;
            switch (pen.DashStyle)
            {
                case DashStyle.Solid: return null;
                case DashStyle.Dash: pat = [3f, 1f]; break;
                case DashStyle.Dot: pat = [1f, 1f]; break;
                case DashStyle.DashDot: pat = [3f, 1f, 1f, 1f]; break;
                case DashStyle.DashDotDot: pat = [3f, 1f, 1f, 1f, 1f, 1f]; break;
                default: pat = pen.RawDashPattern; break;
            }
            if (pat == null || pat.Length == 0) return null;
            if ((pat.Length & 1) != 0) { var d = new float[pat.Length * 2]; pat.CopyTo(d, 0); pat.CopyTo(d, pat.Length); pat = d; }
            float width = Math.Max(1f, pen.Width);
            var lens = new float[pat.Length];
            float cycle = 0;
            for (int i = 0; i < pat.Length; i++) { lens[i] = Math.Max(0f, pat[i]) * width; cycle += lens[i]; }
            if (cycle <= 0f) return null;
            // GDI+: DashOffset is the distance from the start of the line to the start of the pattern,
            // i.e. the pattern position of path pixel i is (i - offset). (RoomView relies on this: its white [2,3]
            // and black [3,2] +2 pens complement each other exactly.)
            return new DashSpec(lens, cycle, -pen.DashOffset * width);
        }

        /// <summary>Whether path pixel number <paramref name="i"/> (0 = first pixel of the path) lies in a dash.</summary>
        public bool On(int i)
        {
            float p = (i + 0.5f + _phase) % _cycle;
            if (p < 0) p += _cycle;
            for (int k = 0; k < _lens.Length; k++)
            {
                if (p < _lens[k]) return (k & 1) == 0;
                p -= _lens[k];
            }
            return true;
        }
    }

    /// <summary>Pixel coverage of a (dashed / wide) stroke, flushed once so alpha pens never blend twice.</summary>
    private sealed class Mask
    {
        private readonly int _x0, _y0, _w, _h;
        private readonly bool[] _bits;
        public Mask(int x0, int y0, int w, int h) { _x0 = x0; _y0 = y0; _w = w; _h = h; _bits = new bool[(long)w * h]; }

        public void Stamp(int cx, int cy, int lo, int hi)
        {
            int xa = Math.Max(cx - lo, _x0) - _x0, xb = Math.Min(cx + hi, _x0 + _w - 1) - _x0;
            int ya = Math.Max(cy - lo, _y0) - _y0, yb = Math.Min(cy + hi, _y0 + _h - 1) - _y0;
            for (int y = ya; y <= yb; y++)
                for (int x = xa; x <= xb; x++) _bits[(long)y * _w + x] = true;
        }

        public void Flush(Graphics g, uint c)
        {
            for (int y = 0; y < _h; y++)
            {
                int x = 0;
                while (x < _w)
                {
                    if (!_bits[(long)y * _w + x]) { x++; continue; }
                    int s = x;
                    while (x < _w && _bits[(long)y * _w + x]) x++;
                    g.FillSpanDev(_x0 + s, _x0 + x - 1, _y0 + y, c);
                }
            }
        }
    }

    // ------------------------------------------------------------------ lines

    private void StrokeLine(int x1, int y1, int x2, int y2, Pen pen)
    {
        uint c = Argb(pen.Color);
        int n = PenSize(pen);
        int lo = n / 2, hi = (n - 1) / 2;
        DashSpec dash = DashSpec.From(pen);

        if (dash == null && (x1 == x2 || y1 == y2))
        {
            FillDev(Math.Min(x1, x2) - lo, Math.Min(y1, y2) - lo, Math.Max(x1, x2) + hi + 1, Math.Max(y1, y2) + hi + 1, c, _over);
            return;
        }

        int dx = Math.Abs(x2 - x1), dy = -Math.Abs(y2 - y1);
        int sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
        int err = dx + dy;
        int x = x1, y = y1, i = 0;

        Mask mask = null;
        if (n > 1)
            mask = new Mask(Math.Min(x1, x2) - lo, Math.Min(y1, y2) - lo, dx + n, -dy + n);

        while (true)
        {
            if (dash == null || dash.On(i))
            {
                if (mask != null) mask.Stamp(x, y, lo, hi);
                else Plot(x, y, c);
            }
            i++;
            if (x == x2 && y == y2) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x += sx; }
            if (e2 <= dx) { err += dx; y += sy; }
        }
        mask?.Flush(this, c);
    }

    // ------------------------------------------------------------------ rectangles

    private void StrokeRect(Pen pen, int x, int y, int w, int h)
    {
        uint c = Argb(pen.Color);
        int n = PenSize(pen);
        int lo = n / 2, hi = (n - 1) / 2;
        DashSpec dash = DashSpec.From(pen);

        if (dash != null)
        {
            if (w == 0 || h == 0) { StrokeLine(x, y, x + w, y + h, pen); return; }
            int perimeter = 2 * (w + h);
            Mask mask = n > 1 ? new Mask(x - lo, y - lo, w + n + 0, h + n + 0) : null;
            for (int i = 0; i < perimeter; i++)
            {
                if (!dash.On(i)) continue;
                int px, py;
                if (i < w) { px = x + i; py = y; }
                else if (i < w + h) { px = x + w; py = y + (i - w); }
                else if (i < 2 * w + h) { px = x + w - (i - w - h); py = y + h; }
                else { px = x; py = y + h - (i - 2 * w - h); }
                if (mask != null) mask.Stamp(px, py, lo, hi);
                else Plot(px, py, c);
            }
            mask?.Flush(this, c);
            return;
        }

        int top = y - lo, bottom = y + h + hi;
        int left = x - lo, right = x + w + hi;
        int topBandEnd = y + hi, botBandStart = y + h - lo;
        int y0 = Math.Max(top, _cr.Top), y1 = Math.Min(bottom, _cr.Bottom - 1);
        // does the left band touch/overlap the right band? then the row is one span
        bool merged = x + hi + 1 >= x + w - lo;
        for (int yy = y0; yy <= y1; yy++)
        {
            if (yy <= topBandEnd || yy >= botBandStart || merged)
                FillSpanDev(left, right, yy, c);
            else
            {
                FillSpanDev(left, x + hi, yy, c);
                FillSpanDev(x + w - lo, right, yy, c);
            }
        }
    }

    // ------------------------------------------------------------------ ellipses

    /// <summary>Inclusive pixel span of row <paramref name="py"/> of an ellipse inscribed in the given box
    /// (a pixel belongs to it when its centre lies inside).</summary>
    private static bool EllipseSpan(int bx, int by, int bw, int bh, int py, out int l, out int r)
    {
        l = 0; r = -1;
        if (bw <= 0 || bh <= 0) return false;
        double ry = bh / 2.0, cy = by + ry;
        double t = (py + 0.5 - cy) / ry;
        if (t < -1 || t > 1) return false;
        double rx = bw / 2.0, cx = bx + rx;
        double hw = rx * Math.Sqrt(Math.Max(0, 1 - t * t));
        l = (int)Math.Ceiling(cx - hw - 0.5);
        r = (int)Math.Floor(cx + hw - 0.5);
        return r >= l;
    }

    private void FillEllipseDev(int x, int y, int w, int h, uint c)
    {
        int y0 = Math.Max(y, _cr.Top), y1 = Math.Min(y + h, _cr.Bottom);
        for (int py = y0; py < y1; py++)
            if (EllipseSpan(x, y, w, h, py, out int l, out int r)) FillSpanDevColor(l, r, py, c);
    }

    private void FillSpanDevColor(int x0, int x1Inclusive, int y, uint c) => FillSpanDev(x0, x1Inclusive, y, c);

    private void StrokeEllipse(Pen pen, int x, int y, int w, int h)
    {
        // PORT-NOTE: dash patterns are ignored for ellipses (MAGE never draws dashed ellipses).
        uint c = Argb(pen.Color);
        int n = PenSize(pen);
        int lo = n / 2, hi = (n - 1) / 2;
        int ox = x - lo, oy = y - lo, ow = w + 1 + lo + hi, oh = h + 1 + lo + hi;
        int ix = ox + n, iy = oy + n, iw = ow - 2 * n, ih = oh - 2 * n;
        int y0 = Math.Max(oy, _cr.Top), y1 = Math.Min(oy + oh, _cr.Bottom);
        for (int py = y0; py < y1; py++)
        {
            if (!EllipseSpan(ox, oy, ow, oh, py, out int l, out int r)) continue;
            if (iw > 0 && ih > 0 && py >= iy && py < iy + ih && EllipseSpan(ix, iy, iw, ih, py, out int il, out int ir))
            {
                FillSpanDev(l, il - 1, py, c);
                FillSpanDev(ir + 1, r, py, c);
            }
            else FillSpanDev(l, r, py, c);
        }
    }

    // ------------------------------------------------------------------ polygons

    private void FillPoly(PointF[] pts, uint c)
    {
        int n = pts.Length;
        if (n < 3) return;
        float tx = Tx, ty = Ty;
        float minY = float.MaxValue, maxY = float.MinValue;
        var px = new float[n]; var py = new float[n];
        for (int i = 0; i < n; i++)
        {
            px[i] = pts[i].X + tx; py[i] = pts[i].Y + ty;
            if (py[i] < minY) minY = py[i];
            if (py[i] > maxY) maxY = py[i];
        }
        int y0 = Math.Max(Edge(minY), _cr.Top), y1 = Math.Min(Edge(maxY), _cr.Bottom);
        var xs = new List<float>(8);
        for (int y = y0; y < y1; y++)
        {
            float yc = y + 0.5f;
            xs.Clear();
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ya = py[j], yb = py[i];
                if ((ya <= yc && yb > yc) || (yb <= yc && ya > yc))
                    xs.Add(px[j] + (yc - ya) * (px[i] - px[j]) / (yb - ya));
            }
            xs.Sort();
            for (int k = 0; k + 1 < xs.Count; k += 2)
            {
                int xa = Edge(xs[k]), xb = Edge(xs[k + 1]);   // [xa, xb)
                if (xb > xa) FillDev(xa, y, xb, y + 1, c, _over);
            }
        }
    }

    // ------------------------------------------------------------------ images

    private enum Fast { None, Copy, Masked16 }

    private void DrawImageCore(Bitmap src, int dx, int dy, int dw, int dh, int sx, int sy, int sw, int sh)
    {
        if (src == null) throw new ArgumentNullException(nameof(src));
        using var scope = Begin();
        if (dw == 0 || dh == 0 || sw <= 0 || sh <= 0) return;
        dx += Tx; dy += Ty;
        bool flipX = dw < 0, flipY = dh < 0;
        int W = Math.Abs(dw), H = Math.Abs(dh);
        int left = flipX ? dx + dw : dx, top = flipY ? dy + dh : dy;
        int cx0 = Math.Max(left, _cr.Left), cx1 = Math.Min(left + W, _cr.Right);
        int cy0 = Math.Max(top, _cr.Top), cy1 = Math.Min(top + H, _cr.Bottom);
        if (cx0 >= cx1 || cy0 >= cy1) return;
        if (ReferenceEquals(src, _bmp)) src = (Bitmap)src.Clone();

        int srcW = src.Width, srcH = src.Height;
        bool unscaled = W == sw && H == sh;
        bool direct = unscaled && !flipX;       // contiguous, same direction column mapping
        int xa = 0, count;                      // xmap start index / number of dest columns
        int minSx = 0, maxSx = 0;

        if (direct)
        {
            cx0 = Math.Max(cx0, left - sx);
            cx1 = Math.Min(cx1, left - sx + srcW);
            if (cx0 >= cx1) return;
            count = cx1 - cx0;
        }
        else
        {
            int total = cx1 - cx0;
            if (_xmap.Length < total) _xmap = new int[Math.Max(total, _xmap.Length * 2)];
            for (int i = 0; i < total; i++)
            {
                int di = cx0 + i - left;
                int u = unscaled ? di : (int)((2L * di + 1) * sw / (2L * W));
                if (flipX) u = sw - 1 - u;
                int s = sx + u;
                _xmap[i] = (uint)s < (uint)srcW ? s : -1;
            }
            int a = 0, b = total;
            while (a < b && _xmap[a] < 0) a++;
            while (b > a && _xmap[b - 1] < 0) b--;
            if (a >= b) return;
            xa = a; count = b - a; cx0 += a; cx1 = cx0 + count;
            int s0 = _xmap[xa], s1 = _xmap[xa + count - 1];
            minSx = Math.Min(s0, s1); maxSx = Math.Max(s0, s1);
        }

        PixelFormat sf = src.PixelFormat;
        bool blend = _over && !src.IsOpaqueFormat;
        Fast fast = Fast.None;
        uint andMask = 0xFFFF, orMask = 0; bool skipClear = false;
        if (direct)
        {
            if (sf == _fmt)
            {
                switch (sf)
                {
                    case PixelFormat.Format32bppArgb: if (!_over) fast = Fast.Copy; break;
                    case PixelFormat.Format16bppArgb1555:
                        if (!_over) fast = Fast.Copy; else { fast = Fast.Masked16; skipClear = true; }
                        break;
                    default: fast = Fast.Copy; break;
                }
            }
            else if (sf == PixelFormat.Format16bppArgb1555 && _fmt == PixelFormat.Format16bppRgb555)
            { fast = Fast.Masked16; andMask = 0x7FFF; skipClear = _over; }
            else if (sf == PixelFormat.Format16bppRgb555 && _fmt == PixelFormat.Format16bppArgb1555)
            { fast = Fast.Masked16; andMask = 0x7FFF; orMask = 0x8000; }
        }

        if (_buf.Length < count) _buf = new uint[Math.Max(count, _buf.Length * 2)];
        int tmpNeed = direct ? 0 : maxSx - minSx + 1;
        if (_tmp.Length < tmpNeed) _tmp = new uint[Math.Max(tmpNeed, _tmp.Length * 2)];

        int srcStride = src.Stride;
        int sbpp = Image.GetPixelFormatSize(sf) / 8;
        int lastSrcY = -1;
        fixed (byte* sdata = src.Data)
        fixed (uint* spal = src.PaletteArgb)
        fixed (uint* buf = _buf)
        fixed (uint* tmp = _tmp)
        {
            for (int py = cy0; py < cy1; py++)
            {
                int di = py - top;
                int v = unscaled ? di : (int)((2L * di + 1) * sh / (2L * H));
                if (flipY) v = sh - 1 - v;
                int srcY = sy + v;
                if ((uint)srcY >= (uint)srcH) continue;
                byte* drow = _base + (long)py * _stride + (long)cx0 * _bpp;
                byte* srow = sdata + (long)srcY * srcStride;

                if (direct)
                {
                    int startSrc = cx0 - left + sx;
                    if (fast == Fast.Copy)
                    {
                        long bytes = (long)count * sbpp;
                        Buffer.MemoryCopy(srow + (long)startSrc * sbpp, drow, bytes, bytes);
                        continue;
                    }
                    if (fast == Fast.Masked16)
                    {
                        ushort* s16 = (ushort*)(srow + (long)startSrc * 2), d16 = (ushort*)drow;
                        for (int i = 0; i < count; i++)
                        {
                            uint pv = s16[i];
                            if (skipClear && (pv & 0x8000) == 0) continue;
                            d16[i] = (ushort)((pv & andMask) | orMask);
                        }
                        continue;
                    }
                    PixelRows.ReadRow(sf, srow, startSrc, count, buf, spal);
                }
                else
                {
                    if (srcY != lastSrcY)
                    {
                        PixelRows.ReadRow(sf, srow, minSx, maxSx - minSx + 1, tmp, spal);
                        lastSrcY = srcY;
                    }
                    for (int i = 0; i < count; i++) buf[i] = tmp[_xmap[xa + i] - minSx];
                }
                PixelRows.StoreRowAny(_fmt, drow, buf, count, blend);
            }
        }
    }
}
