using System.Numerics;
using Live = POE2Radar.Core.Game.Poe2Live;
using WorldPoint = POE2Radar.Core.Game.Vector3;

namespace POE2Radar.Overlay;

public readonly record struct HazardWarning(uint Id, WorldPoint World, bool Urgent, long ObservedAt);

internal sealed class HazardTracker
{
    // Grid proximity thresholds, not impact radii. Match individual effects only,
    // never parents, spawners, monster affixes or player skill name fragments.
    private const float Outer = 24;
    private const string Mods = "Metadata/Monsters/MonsterMods/";
    private static readonly Dictionary<string, float> Ranges = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Metadata/Monsters/Hags/DrowningOrbs/DrowningOrb"] = 18,
        ["Metadata/Monsters/MonsterMod/LivingCrystals"] = Outer,
        [Mods + "OnDeathColdExplosion_"] = Outer,
        [Mods + "OnDeathFireExplosion"] = Outer,
        [Mods + "OnDeathLightningExplosion"] = Outer,
        [Mods + "LeagueExpedition2/OnDeathPrismaticExplosion_"] = Outer,
        [Mods + "VolatilePlantsVolatile"] = Outer,
        [Mods + "VolatilePlantsVolatile2"] = Outer,
        [Mods + "VolatileRocksVolatile"] = Outer,
        [Mods + "VolatileRocksVolatile2"] = Outer,
        [Mods + "LeagueAbyss/VolatileRocksVolatile"] = Outer,
        ["Metadata/Monsters/LeagueRitual/Daemons/VolatilePlantsVolatile"] = Outer
    };

    private uint _area;
    private HazardWarning? _last;

    public HazardWarning? Pick(IReadOnlyList<Live.EntityDot> dots, Vector2 player, uint area, string mode)
    {
        var previous = area == _area ? _last : null;
        _area = area;
        _last = null;
        if (mode is not ("Nearby" or "Close")) return null;

        float best = float.PositiveInfinity;
        long now = Environment.TickCount64;
        for (int i = 0; i < dots.Count; i++)
        {
            var e = dots[i];
            float distance = Vector2.DistanceSquared(player, e.Grid);
            if (!(distance <= Outer * Outer) || e.IsFriendly || string.IsNullOrEmpty(e.Metadata) ||
                !Ranges.TryGetValue(e.Metadata, out float range) || distance > range * range ||
                !float.IsFinite(e.World.X) || !float.IsFinite(e.World.Y) || !float.IsFinite(e.World.Z)) continue;

            // Slightly favor the current source to prevent rapid swaps in a pack.
            bool same = previous is { } old && old.Id == e.Id && now - old.ObservedAt < 350;
            float ratio = distance / (range * range);
            bool urgent = ratio <= (same && previous?.Urgent == true ? .45f : .36f);
            if (!urgent && mode == "Close") continue;
            float score = (urgent ? 0f : 2f) + ratio * (same ? .81f : 1f);
            if (score > best || (score == best && _last is { } chosen && e.Id >= chosen.Id)) continue;
            best = score;
            _last = new HazardWarning(e.Id, e.World, urgent, now);
        }
        return _last;
    }
}
