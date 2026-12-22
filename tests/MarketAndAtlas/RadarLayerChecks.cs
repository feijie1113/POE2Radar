using System.Numerics;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using Terrain = POE2Radar.Core.Game.Poe2Live.TerrainData;

internal static class RadarLayerChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var settings = new RadarSettings { RadarMapVisible = true, OffX = 130, OffY = -90, ScaleMul = 0.73f };
        Check(settings.RadarCurrentLayerOnly && settings.RadarLayerKey == 0x74, "Current layer and F5 default");
        Check(!RadarHotkeys.TryAssign(settings, "radarLayerKey", 0x71), "F2 reserved for radar");
        settings.Expedition.CalculateHotkey = "F5";
        RadarHotkeys.Normalize(settings);
        Check(settings.Expedition.CalculateHotkey == "F5" && settings.RadarLayerKey != 0x74, "Preserve Expedition F5");

        // Two equal-size islands in a single terrain. Different origins, same relative position.
        var mask = new byte[80 * 50];
        for (int y = 1; y <= 5; y++)
        {
            mask.AsSpan(y * 80 + 2, 6).Fill(1);
            mask.AsSpan((y + 31) * 80 + 64, 6).Fill(1);
        }
        var map = new Terrain(mask, 80, 50);
        var cache = new RadarLayerCache();
        var p = new Vector2(4.5f, 3.5f);
        var q = p + new Vector2(62, 31);
        var a = cache.Select(map, p, true)!;
        Check(a.Crop.Width == 6 && a.Crop.Height == 5 && a.Shows(1, 1) && !a.Shows(q.X, q.Y), "Filter and keep edge doors");
        Check(cache.Select(map, p + Vector2.One, true) == a && cache.Select(map, Vector2.Zero, true) == a, "Movement and missing position");
        var b = cache.Select(map, q, true)!;
        Check(!ReferenceEquals(a.Crop.Walkable, b.Crop.Walkable) && !b.Shows(p.X, p.Y), "Same-size floor transition");
        var radar = RadarProjection.From(settings, 1920, 1080);
        var first = radar with { Layer = a };
        var second = radar with { Layer = b };
        IReadOnlyList<(int x, int y)> roomRoute = [(3, 2), (5, 4)];
        Check(first.ShowsRoute(roomRoute) && !second.ShowsRoute(roomRoute) && radar.ShowsRoute(roomRoute),
              "Trial route follows current layer and returns on F5");
        Check(!first.ShowsRoute([(3, 2), (66, 34)]) && !first.ShowsRoute([]), "Reject stale or empty routes");
        Check(first.TerrainPlayer(p) == second.TerrainPlayer(q) && first.Center == new Vector2(1090, 450) &&
              first.Center == second.Center && first.Scale == second.Scale, "Shared calibrated anchor");
        Check(cache.Select(map, q, false) == null && radar.Shows(p.X, p.Y) && radar.Shows(q.X, q.Y) &&
              radar.TerrainPlayer(q) == q && mask.Sum(x => x) == 60, "Full map uses original mask");
        Check(cache.Select(map, q, true) == b && cache.Select(map, p, true) == a, "Toggle and return");
        Check(cache.Select(new Terrain(mask, 80, 50), p, true) != a, "New area identity");
        var diagonal = new Terrain([1,0,0,0,1,0,0,0,1], 3, 3);
        Check(cache.Select(diagonal, Vector2.One, true)!.Contains(0,0), "Diagonal passage");

        // Cross-check the scanline implementation against a simple eight-neighbour flood.
        var random = new Random(74);
        for (int i = 0; i < 60; i++)
        {
            var cells = Enumerable.Range(0, 29 * 17).Select(_ => (byte)(random.Next(100) < 42 ? 1 : 0)).ToArray();
            int seed = random.Next(cells.Length);
            cells[seed] = 1;
            var layer = RadarLayer.Build(new Terrain(cells, 29, 17), seed % 29, seed / 29);
            var connected = new HashSet<int> { seed };
            var queue = new Queue<int>();
            queue.Enqueue(seed);
            while (queue.TryDequeue(out int cell))
            {
                for (int y = cell / 29 - 1; y <= cell / 29 + 1; y++)
                for (int x = cell % 29 - 1; x <= cell % 29 + 1; x++)
                    if ((uint)x < 29 && (uint)y < 17 && cells[y * 29 + x] != 0 && connected.Add(y * 29 + x))
                        queue.Enqueue(y * 29 + x);
            }
            for (int j = 0; j < cells.Length; j++)
                Check(layer.Contains(j % 29, j / 29) == connected.Contains(j), "Region mask mismatch");
        }
        Console.WriteLine("Radar layer, projection and F5 checks passed.");
    }
}
