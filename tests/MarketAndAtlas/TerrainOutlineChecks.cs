using System.Runtime.InteropServices;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;

internal static class TerrainOutlineChecks
{
    public static void Run()
    {
        // Exercise the actual D2D draw path on a small offscreen bitmap, without a game or GPU.
        using var wic = new Vortice.WIC.IWICImagingFactory();
        using var surface = wic.CreateBitmap(5, 5, Vortice.WIC.PixelFormat.Format32bppPBGRA);
        using var factory = D2D1.D2D1CreateFactory<ID2D1Factory>(FactoryType.SingleThreaded);
        var props = new RenderTargetProperties(RenderTargetType.Software,
            new PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
            96, 96, RenderTargetUsage.None, FeatureLevel.Default);
        using var rt = factory.CreateWicBitmapRenderTarget(surface, props);
        using var terrain = new TerrainBitmap(rt);
        var walkable = Enumerable.Repeat((byte)1, 25).ToArray();
        walkable[24] = 0;
        var style = new TerrainBitmap.TerrainStyle(130, 100, 80, 30, 96, 255, 255, 180, true);

        var palette = RainbowPalette.Default;
        byte[] Frame(long ms)
        {
            terrain.EnsureBuiltRaw(walkable, 5, 5, 1, false, style);
            var aa = rt.AntialiasMode;
            rt.BeginDraw();
            rt.Clear(new Color4(0f, 0f, 0f, 0f));
            terrain.Draw(1f, ms, palette);
            rt.EndDraw();
            if (rt.AntialiasMode != aa) throw new Exception("Leaked antialias mode");
            var pixels = new byte[100];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try { surface.CopyPixels(new RectI(0, 0, 5, 5), 20, 100, handle.AddrOfPinnedObject()); }
            finally { handle.Free(); }
            return pixels;
        }

        var first = Frame(0);
        var cached = terrain.Bitmap;
        var mid = Frame(900);
        var next = Frame(1000);
        if (first[3] != 180 || next[3] != 180 || first[99] != 0 || first[51] != 30 ||
            !(first[1] > mid[1] && mid[1] > next[1]) || !first.SequenceEqual(Frame(6000)) ||
            !ReferenceEquals(cached, terrain.Bitmap))
            throw new Exception("Animated edge must blend, wrap, preserve alpha and reuse terrain");
        for (int ms = 0; ms < 6000; ms += 1000)
        {
            var stop = Frame(ms);
            var following = Frame(ms + 1000);
            if (!stop.SequenceEqual(Frame(ms + 800)) || stop.SequenceEqual(following) ||
                stop.SequenceEqual(Frame(ms + 900)) || following.SequenceEqual(Frame(ms + 900)))
                throw new Exception("Each rainbow color must hold for 800 ms then blend for 200 ms");
        }
        palette = RainbowPalette.From(["#ff0000", "#00ff00"]);
        var red = Frame(0);
        var green = Frame(1000);
        if (red[2] != 180 || red[1] != 0 || green[1] != 180 || green[2] != 0 ||
            !red.SequenceEqual(Frame(2000)) || !ReferenceEquals(cached, terrain.Bitmap))
            throw new Exception("Changing the palette must immediately recolor only the cached outline");
        palette = RainbowPalette.From(["#ff0000"]);
        if (!red.SequenceEqual(Frame(900))) throw new Exception("Single-color palette must stay fixed");
        style = style with { Rainbow = false };
        var yellow = Frame(0);
        if (yellow[1] != 180 || yellow[2] != 180 || !yellow.SequenceEqual(Frame(1000)) ||
            !first.AsSpan(48, 4).SequenceEqual(yellow.AsSpan(48, 4)))
            throw new Exception("Static yellow must preserve the interior and discard the animated mask");
    }
}
