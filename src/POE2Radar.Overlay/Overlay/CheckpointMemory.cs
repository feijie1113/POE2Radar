using POE2Radar.Core.Game;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;

namespace POE2Radar.Overlay;

// World-thread only. Retain completed pins for drawing, never reinsert them into navigation.
internal sealed class CheckpointMemory
{
    private (nint Area, uint Hash) _zone;
    private Dot[] _pins = [];

    internal Dot[] Update(nint area, uint hash, IReadOnlyList<Dot> entities)
    {
        if (_zone != (area, hash))
        {
            _zone = (area, hash);
            _pins = [];
        }
        foreach (var e in entities)
        {
            if (!e.IconComplete || !RadarPoint.Checkpoint(e.Metadata) ||
                !float.IsFinite(e.Grid.X) || !float.IsFinite(e.Grid.Y) || Contains(_pins, e.Grid)) continue;
            _pins = [.. _pins, e with { Address = 0 }];
        }
        return _pins;
    }

    internal static bool Contains(IReadOnlyList<Dot>? pins, System.Numerics.Vector2 at, float radius = 3)
    {
        if (pins != null)
            for (int i = 0; i < pins.Count; i++)
                if (System.Numerics.Vector2.DistanceSquared(pins[i].Grid, at) <= radius * radius) return true;
        return false;
    }
}
