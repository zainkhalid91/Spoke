using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace Spoke.Daemon;

/// <summary>
/// The frosted-glass backdrop: what's on screen under the wheel, shrunk and blurred. Taken once as the wheel
/// opens (the wheel isn't on screen yet), at a quarter of the size, so the grab and the blur cost a few
/// milliseconds; the GPU scales it back up smoothly.
/// </summary>
internal static unsafe class Backdrop
{
    /// <summary>How much smaller than the screen the backdrop is kept.</summary>
    public const int Down = 4;
    /// <summary>Box-blur radius at the reduced size (three passes ≈ a Gaussian of ~18 screen px).</summary>
    private const int Radius = 4;

    /// <summary>Grabs a screen rectangle (physical px) at 1/<see cref="Down"/> size and blurs it. Null if the grab fails.</summary>
    public static Pixels? Grab(int x, int y, int w, int h)
    {
        int dw = Math.Max(1, w / Down), dh = Math.Max(1, h / Down);
        HDC screen = PInvoke.GetDC(HWND.Null);
        if (screen.IsNull) return null;
        HDC mem = PInvoke.CreateCompatibleDC(screen);
        var bi = new BITMAPINFO();
        bi.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        bi.bmiHeader.biWidth = dw;
        bi.bmiHeader.biHeight = -dh;   // top-down
        bi.bmiHeader.biPlanes = 1;
        bi.bmiHeader.biBitCount = 32;
        void* bits;
        var bmp = PInvoke.CreateDIBSection(mem, &bi, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        Pixels? result = null;
        if (!bmp.IsNull)
        {
            var old = PInvoke.SelectObject(mem, (HGDIOBJ)bmp.Value);
            PInvoke.SetStretchBltMode(mem, STRETCH_BLT_MODE.HALFTONE);   // averages pixels instead of dropping them
            PInvoke.SetBrushOrgEx(mem, 0, 0, null);
            if (PInvoke.StretchBlt(mem, 0, 0, dw, dh, screen, x, y, w, h, ROP_CODE.SRCCOPY))
            {
                var data = new byte[dw * dh * 4];
                new ReadOnlySpan<byte>(bits, data.Length).CopyTo(data);
                result = new Pixels { Width = dw, Height = dh, Data = data };
                Blur(result);
            }
            PInvoke.SelectObject(mem, old);
            PInvoke.DeleteObject((HGDIOBJ)bmp.Value);
        }
        PInvoke.DeleteDC(mem);
        PInvoke.ReleaseDC(HWND.Null, screen);
        return result;
    }

    /// <summary>An image standing in for the screen (for <c>--render --behind</c>): scaled to cover w×h, then shrunk and blurred.</summary>
    public static Pixels FromImage(Pixels src, int w, int h)
    {
        int dw = Math.Max(1, w / Down), dh = Math.Max(1, h / Down);
        float s = MathF.Max((float)src.Width / dw, (float)src.Height / dh);   // source px per backdrop px (cover, centred)
        float ox = (src.Width - dw * s) / 2, oy = (src.Height - dh * s) / 2;
        var data = new byte[dw * dh * 4];
        int step = Math.Max(1, (int)(s / 4));
        for (int y = 0; y < dh; y++)
            for (int x = 0; x < dw; x++)
            {
                // Average the source pixels this one covers (sampled on a grid).
                int x0 = (int)(ox + x * s), y0 = (int)(oy + y * s), x1 = (int)(ox + (x + 1) * s), y1 = (int)(oy + (y + 1) * s);
                int b = 0, g = 0, r = 0, n = 0;
                for (int sy = y0; sy < Math.Max(y1, y0 + 1); sy += step)
                    for (int sx = x0; sx < Math.Max(x1, x0 + 1); sx += step)
                    {
                        int i = (Math.Clamp(sy, 0, src.Height - 1) * src.Width + Math.Clamp(sx, 0, src.Width - 1)) * 4;
                        b += src.Data[i]; g += src.Data[i + 1]; r += src.Data[i + 2]; n++;
                    }
                int o = (y * dw + x) * 4;
                data[o] = (byte)(b / n); data[o + 1] = (byte)(g / n); data[o + 2] = (byte)(r / n); data[o + 3] = 255;
            }
        var p = new Pixels { Width = dw, Height = dh, Data = data };
        Blur(p);
        return p;
    }

    /// <summary>Three box-blur passes each way (close to a Gaussian). Alpha is set opaque.</summary>
    public static void Blur(Pixels p)
    {
        int w = p.Width, h = p.Height;
        var tmp = new byte[p.Data.Length];
        for (int pass = 0; pass < 3; pass++)
        {
            BoxPass(p.Data, tmp, w, h, horizontal: true);
            BoxPass(tmp, p.Data, w, h, horizontal: false);
        }
        for (int i = 3; i < p.Data.Length; i += 4) p.Data[i] = 255;
    }

    private static void BoxPass(byte[] src, byte[] dst, int w, int h, bool horizontal)
    {
        int lines = horizontal ? h : w, len = horizontal ? w : h;
        int stride = horizontal ? 4 : w * 4, lineStep = horizontal ? w * 4 : 4;
        int div = Radius * 2 + 1;
        for (int line = 0; line < lines; line++)
        {
            int start = line * lineStep;
            for (int c = 0; c < 3; c++)
            {
                // Running sum over a window clamped at the edges.
                int sum = 0;
                for (int k = -Radius; k <= Radius; k++) sum += src[start + Math.Clamp(k, 0, len - 1) * stride + c];
                for (int i = 0; i < len; i++)
                {
                    dst[start + i * stride + c] = (byte)(sum / div);
                    int add = Math.Min(i + Radius + 1, len - 1), sub = Math.Max(i - Radius, 0);
                    sum += src[start + add * stride + c] - src[start + sub * stride + c];
                }
            }
        }
    }
}
