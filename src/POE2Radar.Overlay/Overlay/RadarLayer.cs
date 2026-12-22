using System.Collections;
using System.Numerics;
using Terrain = POE2Radar.Core.Game.Poe2Live.TerrainData;

namespace POE2Radar.Overlay;

/// <summary>Immutable crop for rendering only. All gameplay, route and API data stay in world coordinates.</summary>
internal sealed class RadarLayer(Terrain source, Terrain crop, int left, int top)
{
    internal Terrain Source => source;
    internal Terrain Crop => crop;
    internal Vector2 Origin { get; } = new(left, top);

    internal bool Contains(int x, int y)
    {
        int u = x - left, v = y - top;
        return (uint)u < (uint)crop.Width && (uint)v < (uint)crop.Height &&
               crop.Walkable[v * crop.Width + u] != 0;
    }

    // Doors, tile centers and loot markers can sit on a wall. Associate them with nearby
    // walkable cells, but never include a marker known to belong to another component.
    internal bool Shows(float gx, float gy)
    {
        const int radius = 12;
        int x = (int)gx, y = (int)gy;
        if (x < left - radius || x >= left + crop.Width + radius ||
            y < top - radius || y >= top + crop.Height + radius) return false;
        if (Contains(x, y)) return true;
        if (Walkable(source, x, y)) return false;
        return Nearest(source, x, y, radius, out var point) && Contains(point.x, point.y);
    }

    internal static bool Walkable(Terrain t, int x, int y) =>
        (uint)x < (uint)t.Width && (uint)y < (uint)t.Height && t.Walkable[y * t.Width + x] != 0;

    internal static bool Nearest(Terrain t, int x, int y, int radius, out (int x, int y) point)
    {
        point = default;
        int best = radius * radius + 1;
        for (int dy = -radius; dy <= radius; dy++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            int d = dx * dx + dy * dy;
            if (d >= best || !Walkable(t, x + dx, y + dy)) continue;
            point = (x + dx, y + dy);
            best = d;
        }
        return best <= radius * radius;
    }

    // Flood horizontal runs on the world thread. Extending each scan by one cell on
    // either side gives the same eight-neighbour connectivity as the radar path grid.
    internal static RadarLayer Build(Terrain t, int seedX, int seedY)
    {
        var seen = new BitArray(t.Walkable.Length);
        var runs = new List<(int y, int first, int last)>();
        int minX = seedX, minY = seedY, maxX = seedX, maxY = seedY;
        void Scan(int y, int start, int end)
        {
            if ((uint)y >= (uint)t.Height) return;
            int row = y * t.Width;
            for (int x = Math.Max(0, start); x <= end && x < t.Width; x++)
            {
                if (t.Walkable[row + x] == 0 || seen[row + x]) continue;
                int first = x;
                while (first > 0 && t.Walkable[row + first - 1] != 0) first--;
                while (x + 1 < t.Width && t.Walkable[row + x + 1] != 0) x++;
                for (int i = first; i <= x; i++) seen[row + i] = true;
                runs.Add((y, first, x));
                minX = Math.Min(minX, first); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
        }

        Scan(seedY, seedX, seedX);
        for (int i = 0; i < runs.Count; i++)
        {
            var (y, first, last) = runs[i];
            Scan(y - 1, first - 1, last + 1);
            Scan(y + 1, first - 1, last + 1);
        }
        int width = maxX - minX + 1, height = maxY - minY + 1;
        var pixels = new byte[width * height];
        foreach (var (y, first, last) in runs)
            pixels.AsSpan((y - minY) * width + first - minX, last - first + 1).Fill(1);
        return new RadarLayer(t, new Terrain(pixels, width, height), minX, minY);
    }
}

/// <summary>Only the world thread mutates this cache. A stairway need not change the area hash.</summary>
internal sealed class RadarLayerCache
{
    private RadarLayer? _current;
    private RadarLayer? _previous;

    internal RadarLayer? Select(Terrain? t, Vector2 player, bool enabled)
    {
        if (!ReferenceEquals(_current?.Source, t)) _current = _previous = null;
        if (!enabled || t == null) return null;
        int x = (int)player.X, y = (int)player.Y;
        if (player == Vector2.Zero || (uint)x >= (uint)t.Width || (uint)y >= (uint)t.Height) return _current;
        if (!RadarLayer.Walkable(t, x, y))
        {
            if (!RadarLayer.Nearest(t, x, y, 8, out var nearest)) return _current;
            (x, y) = nearest;
        }
        if (_current?.Contains(x, y) == true) return _current;
        var next = _previous?.Contains(x, y) == true ? _previous : RadarLayer.Build(t, x, y);
        _previous = _current;
        return _current = next;
    }
}
