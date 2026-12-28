namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // Gordin/GameHelper2 GameStats.cs 245f747b (same revision as CurrentDecay).
    // Record candidates separately. A missing value is not a measured zero.
    public readonly record struct FireStats(bool Read, int? Decay, int? Ignited, int? Burning,
        int? BaseFire, int? Chaos, int? Combined, int? Dot, int? ExtraDot, int? Bleed, int? Poison,
        int? FromOil, int? OilMin, int? OilMax, int? GroundBase, int? GroundFinal, int? GroundIntermediate)
    {
        public bool HasFire => Ignited > 0 || Burning > 0 || FromOil > 0 || BaseFire > 0 ||
            Chaos > 0 || Combined > 0 || Dot > 0 || ExtraDot > 0;
    }

    internal static FireStats FindFireStats(ReadOnlySpan<int> pairs)
    {
        if (pairs.IsEmpty || pairs.Length % 2 != 0) return default;
        int? decay = null, ignited = null, burning = null, fire = null, chaos = null, combined = null,
            dot = null, extra = null, bleed = null, poison = null;
        int? oil = null, min = null, max = null, ground = null, final = null, intermediate = null;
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
                case 26592: oil = value; break; // ignite_is_from_oil_ground
                case 24506: min = value; break;
                case 24507: max = value; break;
                case 3349: ground = value; break; // projectile skill ground fire (candidate only)
                case 3351: final = value; break;
                case 7474: intermediate = value; break;
            }
        }
        return new(true, decay, ignited, burning, fire, chaos, combined, dot, extra, bleed, poison,
            oil, min, max, ground, final, intermediate);
    }

    // Same two validated vectors used by Decay. Copy only numeric stat pairs on change,
    // never the backing component or unrelated process memory.
    public sealed class FireTables
    {
        public int[] Dynamic { get; private set; } = [];
        public int[] Item { get; private set; } = [];
        public bool Changed { get; private set; }
        public bool Present { get; private set; }
        public uint Revision { get; private set; }

        internal void Update(bool present, ReadOnlySpan<int> dynamic, ReadOnlySpan<int> item)
        {
            Changed = Revision == 0 || Present != present;
            Present = present;
            if (!dynamic.SequenceEqual(Dynamic))
            {
                Dynamic = dynamic.ToArray();
                Changed = true;
            }
            if (!item.SequenceEqual(Item))
            {
                Item = item.SequenceEqual(Dynamic) ? Dynamic : item.ToArray();
                Changed = true;
            }
            if (Changed) Revision++;
        }
    }

    // World thread only. The two existing readers normally share a scratch buffer.
    private int[]? _fireBuffer;
    public (FireStats Dynamic, FireStats Item) SampleFire(EntityDot enemy, FireTables tables)
    {
        var stats = _decayCache.GetValueOrDefault(enemy.Address).Stats;
        if (stats == 0) stats = ResolveComponent(enemy.Address, "Stats");
        if (stats == 0)
        {
            tables.Update(false, default, default);
            return default;
        }
        var primary = ReadStatPairs(Ptr(stats + DynamicStats));
        var saved = (_fireBuffer ??= new int[_statBuffer.Length]).AsSpan(0, primary.Length);
        primary.CopyTo(saved);
        var item = ReadStatPairs(Ptr(stats + ItemStats));
        tables.Update(true, saved, item);
        return (FindFireStats(saved), FindFireStats(item));
    }
}
