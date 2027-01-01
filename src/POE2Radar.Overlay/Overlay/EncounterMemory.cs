using POE2Radar.Overlay.Web;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using System.Numerics;

namespace POE2Radar.Overlay;

// Only the map sees these pins. Keep raw entities intact for the API and navigation.
internal sealed class EncounterMemory
{
    private (nint Area, uint Hash) _zone;
    private readonly List<Dot> _done = [];
    private readonly List<(string Group, Dot Pin)> _frame = [];

    internal IReadOnlyList<Dot>? Update(nint area, uint hash, IReadOnlyList<Dot> entities, DisplayRules rules)
    {
        if (_zone != (area, hash))
        {
            _zone = (area, hash);
            _done.Clear();
        }
        _frame.Clear();
        foreach (var old in _done)
            if (rules.PositionGroup(old) is string group) _frame.Add((group, old));
        List<Dot>? map = null;
        for (int i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            if (rules.PositionGroup(e) is not string name)
            {
                map?.Add(e);
                continue;
            }
            if (map == null)
            {
                map = new(entities.Count);
                for (int j = 0; j < i; j++) map.Add(entities[j]);
            }
            int index = _frame.FindIndex(p => p.Group == name && Vector2.DistanceSquared(p.Pin.Grid, e.Grid) <= 9);
            if (index >= 0 && (_frame[index].Pin.IconComplete || !e.IconComplete)) continue;
            var pin = e with { Address = 0 };
            if (e.IconComplete && _done.Count < 256) _done.Add(pin);
            if (index < 0) _frame.Add((name, pin));
            else _frame[index] = (name, pin);
        }
        if (_frame.Count == 0) return null;
        map ??= new List<Dot>(entities);
        foreach (var p in _frame) map.Add(p.Pin);
        return map;
    }
}
