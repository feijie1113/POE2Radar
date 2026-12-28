namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // Gordin/GameHelper2 GameStats.cs 245f747b (same revision as CurrentDecay).
    // Record candidates separately. A missing value is not a measured zero.
    public readonly record struct FireStats(bool Read, int? Decay, int? Ignited, int? Burning,
        int? BaseFire, int? Chaos, int? Combined, int? Dot, int? ExtraDot, int? Bleed, int? Poison);

    internal static FireStats FindFireStats(ReadOnlySpan<int> pairs)
    {
        if (pairs.IsEmpty || pairs.Length % 2 != 0) return default;
        int? decay = null, ignited = null, burning = null, fire = null, chaos = null, combined = null,
            dot = null, extra = null, bleed = null, poison = null;
        for (int i = 0; i < pairs.Length; i += 2)
        {
            int value = pairs[i + 1];
            switch (pairs[i])
            {
                case CurrentDecayStat: decay = value; break;
                case 1787: ignited = value; break;
                case 3413: burning = value; break;
                case 7494: fire = value; break;
                case 22646: chaos = value; break;
                case 26158: combined = value; break;
                case 3159: dot = value; break;
                case 18890: extra = value; break;
                case 2007: bleed = value; break;
                case 3499: poison = value; break;
            }
        }
        return new(true, decay, ignited, burning, fire, chaos, combined, dot, extra, bleed, poison);
    }

    // World thread only. Consume each table before reusing the normal Decay buffer.
    public (FireStats Dynamic, FireStats Item) SampleFire(EntityDot enemy)
    {
        var stats = _decayCache.GetValueOrDefault(enemy.Address).Stats;
        if (stats == 0) stats = ResolveComponent(enemy.Address, "Stats");
        if (stats == 0) return default;
        return (FindFireStats(ReadStatPairs(Ptr(stats + DynamicStats))),
                FindFireStats(ReadStatPairs(Ptr(stats + ItemStats))));
    }
}
