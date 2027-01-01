using System.Runtime.InteropServices;
using POE2Radar.Overlay.Config;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace POE2Radar.Overlay;

/// <summary>
/// Direct2D bitmap of the walkable terrain mask, built once per area. One pixel per grid
/// cell — alpha = walkability. Two floors can share dimensions and area hash, so the
/// cache also checks the identity of the immutable walkable mask.
/// </summary>
public sealed class TerrainBitmap : IDisposable
{
    /// <summary>Resolved interior + edge colors (BGRA bytes) the bitmap was baked with. A value-equality
    /// record so a live color/opacity tweak invalidates the cached bitmap and forces a rebuild.</summary>
    public readonly record struct TerrainStyle(byte IB, byte IG, byte IR, byte IA, byte EB, byte EG, byte ER, byte EA, bool Rainbow = false, POE2Radar.Core.Game.Poe2Live.BossFloor? Boss = null, int Left = 0, int Top = 0, Color4 BossColor = default);

    private readonly ID2D1RenderTarget _renderTarget;
    private ID2D1Bitmap? _bitmap;

    private ID2D1Bitmap? _edgeMask;
    private ID2D1SolidColorBrush? _edgeBrush;
    private byte[]? _builtForMask;
    private int _builtForWidth;
    private int _builtForHeight;
    private uint _builtForAreaHash;
    private TerrainStyle _builtForStyle;

    public TerrainBitmap(ID2D1RenderTarget renderTarget)
    {
        _renderTarget = renderTarget;
    }

    public ID2D1Bitmap? Bitmap => _bitmap;
    public int Width  => _builtForWidth;
    public int Height => _builtForHeight;
    public uint AreaHash => _builtForAreaHash;

    /// <summary>
    /// Build (or rebuild) from a flat 0/1 walkable array. Cheap when dimensions +
    /// <paramref name="areaHash"/> match the cached bitmap. <paramref name="inTransition"/> forces
    /// an immediate drop (the area's hash may briefly persist while a zone is loading).
    /// </summary>
    public void EnsureBuiltRaw(byte[] walkable, int width, int height, uint areaHash, bool inTransition, TerrainStyle style)
    {
        if (_bitmap is not null && (inTransition || areaHash != _builtForAreaHash || !ReferenceEquals(walkable, _builtForMask) || !style.Equals(_builtForStyle)))
        {
            ClearBitmaps();
        }
        if (inTransition || width <= 0 || height <= 0) return;
        if (_bitmap is not null && width == _builtForWidth && height == _builtForHeight
            && areaHash == _builtForAreaHash && style.Equals(_builtForStyle)) return;
        BuildFrom(walkable, width, height, areaHash, style);
    }

    private void BuildFrom(byte[] walkable, int w, int h, uint areaHash, TerrainStyle style)
    {
        var pixels = new byte[w * h * 4]; // BGRA
        // Only the animated preset needs a separate alpha mask. Align A8 rows to 4 bytes.
        int stride = (w + 3) & ~3;

        var edges = style.Rainbow ? new byte[stride * h] : null;

        // Render style with per-pixel alpha (colors/alpha are config-driven; defaults preserve the old look):
        //   • Walkable interior → faint wash. Reads as "you can walk here" without occluding what's behind.
        //   • Wall edge (walkable cell adjacent to an unwalkable cell or grid boundary) → brighter outline.
        //   • Walls themselves stay alpha 0 so PoE's actual map shows through.

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var v = walkable[y * w + x];
                var idx = (y * w + x) * 4;
                if (v == 0) continue;

                var isEdge = false;
                for (var dy = -1; dy <= 1 && !isEdge; dy++)
                {
                    var ny = y + dy;
                    if (ny < 0 || ny >= h) { isEdge = true; break; }
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        var nx = x + dx;
                        if (nx < 0 || nx >= w) { isEdge = true; break; }
                        if (walkable[ny * w + nx] == 0) { isEdge = true; break; }
                    }
                }

                if (isEdge)
                {
                    if (edges != null)
                    {
                        edges[y * stride + x] = style.EA;
                        continue;
                    }
                    pixels[idx + 0] = style.EB;   // B
                    pixels[idx + 1] = style.EG;   // G
                    pixels[idx + 2] = style.ER;   // R
                    pixels[idx + 3] = style.EA;
                }
                else
                {
                    if (style.Boss != null && style.BossColor.A > 0 && style.Boss.Contains(x + style.Left, y + style.Top))
                    {
                        var c = style.BossColor;
                        pixels[idx] = (byte)(c.B * 255);
                        pixels[idx+1] = (byte)(c.G * 255);
                        pixels[idx+2] = (byte)(c.R * 255);
                        pixels[idx+3] = (byte)(c.A * 255);
                        continue;
                    }
                    pixels[idx + 0] = style.IB;   // B
                    pixels[idx + 1] = style.IG;   // G
                    pixels[idx + 2] = style.IR;   // R
                    pixels[idx + 3] = style.IA;
                }
            }
        }

        ClearBitmaps();
        // Premultiply alpha so D2D blends correctly.
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var a = pixels[i + 3];
            if (a == 255) continue;
            var af = a / 255f;
            pixels[i + 0] = (byte)(pixels[i + 0] * af);
            pixels[i + 1] = (byte)(pixels[i + 1] * af);
            pixels[i + 2] = (byte)(pixels[i + 2] * af);
        }

        var size = new SizeI(w, h);
        if (edges != null)
        {
            _edgeBrush ??= _renderTarget.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
            _edgeMask = Upload(edges, size, stride, Format.A8_UNorm);
        }
        _bitmap = Upload(pixels, size, w * 4, Format.B8G8R8A8_UNorm);
        _builtForMask      = walkable;
        _builtForWidth     = w;
        _builtForHeight    = h;
        _builtForAreaHash  = areaHash;
        _builtForStyle     = style;
    }

    private ID2D1Bitmap Upload(byte[] pixels, SizeI size, int stride, Format format)
    {
        var props = new BitmapProperties(new PixelFormat(format, Vortice.DCommon.AlphaMode.Premultiplied));
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try { return _renderTarget.CreateBitmap(size, pinned.AddrOfPinnedObject(), (uint)stride, props); }
        finally { pinned.Free(); }
    }

    private const int HoldMs = 800, BlendMs = 200, StepMs = HoldMs + BlendMs;

    internal static Color4 RainbowColor(long milliseconds, float opacity, RainbowPalette palette)
    {
        int phase = (int)(milliseconds % (palette.Count * StepMs));
        int i = phase / StepMs;
        var a = palette[i];
        var b = palette[(i + 1) % palette.Count];
        float t = Math.Max(0, phase % StepMs - HoldMs) / (float)BlendMs;
        t = t * t * (3 - 2 * t);
        return new Color4((a.R + (b.R - a.R) * t) / 255f, (a.G + (b.G - a.G) * t) / 255f,
            (a.B + (b.B - a.B) * t) / 255f, opacity);
    }

    internal void Draw(float opacity, long milliseconds, RainbowPalette palette)
    {
        if (_bitmap == null) return;
        var rt = _renderTarget;
        rt.DrawBitmap(_bitmap, opacity, BitmapInterpolationMode.Linear, new Rect(0, 0, Width, Height));
        if (_edgeBrush == null || _edgeMask == null) return;
        // Direct2D requires aliased geometry for FillOpacityMask. Restore it before drawing markers.
        var previous = rt.AntialiasMode;
        try
        {
            rt.AntialiasMode = AntialiasMode.Aliased;
            _edgeBrush.Color = RainbowColor(milliseconds, opacity, palette);
            rt.FillOpacityMask(_edgeMask, _edgeBrush, OpacityMaskContent.Graphics, null, null);
        }
        finally { rt.AntialiasMode = previous; }
    }

    private void ClearBitmaps()
    {
        _bitmap?.Dispose();
        _bitmap = null;

        _edgeMask?.Dispose();
        _edgeMask = null;
        _builtForMask = null;
        _builtForAreaHash = 0;
    }

    public void Dispose()
    {
        ClearBitmaps();
        _edgeBrush?.Dispose();
        _edgeBrush = null;
    }
}
