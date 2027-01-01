using POE2Radar.Core.Game;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;

namespace POE2Radar.Overlay;

// The centre controller owns the state. The three monoliths and the remote
// reactivation runes must never become additional circles. Publish immutable snapshots.
internal sealed class SummoningCircleMemory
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
            if (!RadarPoint.SummoningCircle(e.Metadata) || !float.IsFinite(e.Grid.X) ||
                !float.IsFinite(e.Grid.Y)) continue;
            int i = Array.FindIndex(_pins, p => System.Numerics.Vector2.DistanceSquared(p.Grid, e.Grid) <= 9);
            // The generic completion flag can be true even on an untouched, active circle.
            bool? used = e.MinimapIconId switch
            {
                "RuneMarkersActive" => false,
                "RuneMarkersInactive" => true,
                _ => null
            };
            if (used is null || (i >= 0 && _pins[i].IconComplete == used.Value)) continue;
            var pin = e with { Address = 0, IconComplete = used.Value };
            if (i < 0) _pins = [.. _pins, pin];
            else
            {
                _pins = (Dot[])_pins.Clone();
                _pins[i] = pin;
            }
        }
        return _pins;
    }
}
