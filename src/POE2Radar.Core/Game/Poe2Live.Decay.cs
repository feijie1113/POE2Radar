using System.Runtime.InteropServices;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // PoE2 1.0.1. Field definitions: Gordin/GameHelper2, revision 245f747b,
    // GameStats.cs and GameOffsets/Objects/Components/Stats.cs.
    // CurrentDecay lookup adapted from Daxtoni/DecayForDummies (revision 17cfca8, see LICENSE).
    internal const int CurrentDecayStat = 27467;
    private const int ItemStats = 0x160, DynamicStats = 0x1C8, StatVector = 0xF8;
    private readonly Dictionary<nint, (nint Stats, long Next, int? Value)> _decayCache = new();
    private uint _decayArea;
    private readonly int[] _statBuffer = new int[4096 * 2];

    // World thread only, before publishing the immutable entity snapshot. The Entities walk
    // evicts recycled addresses. Do not infer Decay from HP loss, hit count or buff icons.
    public void PopulateDecay(List<EntityDot> entities, uint area, long now)
    {
        if (_decayArea != area || _decayCache.Count > 8192)
        {
            _decayCache.Clear();
            _decayArea = area;
        }
        for (int i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            if (e.Category != EntityCategory.Monster || e.IsFriendly || !e.IsAlive || e.Address == 0) continue;
            var (stats, next, value) = _decayCache.GetValueOrDefault(e.Address);
            if (now >= next)
            {
                if (stats == 0) stats = ResolveComponent(e.Address, "Stats");
                value = stats == 0 ? null : ReadDecay(stats);
                _decayCache[e.Address] = (value.HasValue ? stats : 0, now + (value.HasValue ? 100 : 500), value);
            }
            if (value.HasValue) entities[i] = e with { CurrentDecay = value };
        }
    }

    private int? ReadDecay(nint stats)
    {
        // A stat may be absent when zero. Never add the same stat from two tables.
        var current = ReadTable(Ptr(stats + DynamicStats));
        if (current > 0) return current;
        return ReadTable(Ptr(stats + ItemStats)) ?? current;
    }

    private int? ReadTable(nint table) => FindDecay(ReadStatPairs(table));

    private ReadOnlySpan<int> ReadStatPairs(nint table)
    {
        if (table == 0 || !_reader.TryReadStruct<StdVector>(table + StatVector, out var v)) return default;
        long length = (long)v.Last - (long)v.First;
        if (v.First <= 0 || v.Last > v.End || length <= 0 || length > _statBuffer.Length * 4 || length % 8 != 0)
            return default;
        var pairs = _statBuffer.AsSpan(0, (int)length / 4);
        var bytes = MemoryMarshal.AsBytes(pairs);
        return _reader.TryReadBytes(v.First, bytes) == bytes.Length ? pairs : default;
    }

    internal static int? FindDecay(ReadOnlySpan<int> pairs)
    {
        if (pairs.IsEmpty || pairs.Length % 2 != 0) return null;
        for (int i = 0; i < pairs.Length; i += 2)
            if (pairs[i] == CurrentDecayStat) return pairs[i + 1] >= 0 ? pairs[i + 1] : null;
        return 0;
    }
}
