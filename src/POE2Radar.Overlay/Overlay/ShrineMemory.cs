using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

public sealed record ShrinePin(Dot Entity, string? Second = null);

internal sealed class ShrineMemory
{
    private (nint,uint) _zone;
    private ShrinePin[] _pins = [];

    internal ShrinePin[] Update(nint area, uint hash, IReadOnlyList<Dot> entities)
    {
        if (_zone != (area,hash))
        {
            _pins = [];
            _zone = (area,hash);
        }
        foreach (var e in entities)
        {
            if (!e.Metadata.StartsWith("Metadata/Shrines/", StringComparison.OrdinalIgnoreCase) ||
                !float.IsFinite(e.Grid.X) || !float.IsFinite(e.Grid.Y)) continue;
            int i = Array.FindIndex(_pins, p => Vec.DistanceSquared(p.Entity.Grid,e.Grid) <= 9);
            var pin = e with { Address = 0 };
            if (i < 0)
            {
                if (_pins.Length < 128) _pins = [.._pins,new ShrinePin(pin)];
                continue;
            }
            var old = _pins[i];
            if (old.Entity.IconComplete) continue;
            ShrinePin next;
            if (e.IconComplete || (old.Entity.ShrineId == null && e.ShrineId != null)) next = new(pin);
            else if (e.ShrineId != null && e.ShrineId != old.Entity.ShrineId && old.Second == null)
                next = old with { Second = e.ShrineId };
            else continue;
            _pins = (ShrinePin[])_pins.Clone();
            _pins[i] = next;
        }
        return _pins;
    }
}
