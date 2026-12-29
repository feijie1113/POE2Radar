using System.Runtime.InteropServices;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // Layout reference: Gordin/GameHelper2 245f747b, Buffs.cs and BuffDefinitionsOffset.cs.
    // No undocumented payloads. Effectiveness is a raw status field, NOT known ignite damage.
    public readonly record struct FireEffect(string Kind, uint SourceId, float? Duration, float? Remaining,
        uint Stage, short Charges, short Effectiveness, uint? SkillKey = null, int? Instance = null);
    public sealed record EffectSample(string State, int Count, int Named, List<FireEffect> Effects);

    [StructLayout(LayoutKind.Explicit, Size = 74)]
    private struct StatusEntry
    {
        [FieldOffset(8)] public nint Definition;
        [FieldOffset(24)] public float Duration;
        [FieldOffset(28)] public float Remaining;
        [FieldOffset(40)] public uint SourceId;
        [FieldOffset(44)] public uint Stage;
        [FieldOffset(64)] public short Charges;
        [FieldOffset(72)] public short Effectiveness;
    }

    public static bool FireEffectName(string id) =>
        id.Contains("ignit", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("burn", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("oil", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("flammab", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("ground_fire", StringComparison.OrdinalIgnoreCase);

    internal static int EffectCount(StdVector v)
    {
        long bytes = (long)v.Last - v.First;
        if (v.First == 0 && v.Last == 0 && v.End == 0) return 0;
        if (v.First < 65536 || v.Last > v.End || bytes < 0 || bytes % 8 != 0 || bytes > 128 * 8) return -1;
        return (int)(bytes / 8);
    }

    public EffectSample ReadFireEffects(EntityDot enemy, bool includeOtherStatuses = false,
        Func<nint, int>? instanceNumber = null)
    {
        static float? Timer(float t) => float.IsFinite(t) ? t : null;
        var buffs = ResolveComponent(enemy.Address, "Buffs");
        if (buffs == 0) return new("absent", 0, 0, []);
        if (!_reader.TryReadStruct<StdVector>(buffs + 0x160, out var v)) return new("unreadable", 0, 0, []);
        int count = EffectCount(v);
        if (count < 0) return new("invalid", 0, 0, []);
        if (count == 0) return new("empty", 0, 0, []);
        Span<nint> entries = stackalloc nint[count];
        var bytes = MemoryMarshal.AsBytes(entries);
        if (_reader.TryReadBytes(v.First, bytes) != bytes.Length) return new("partial", count, 0, []);
        var effects = new List<FireEffect>();
        int named = 0;
        foreach (var ptr in entries)
        {
            if (ptr < 65536 || !_reader.TryReadStruct<StatusEntry>(ptr, out var entry) || entry.Definition < 65536)
                continue;
            var name = Ptr(entry.Definition);
            if (name == 0) continue;
            var id = _reader.ReadStringUtf16(name, 96);
            if (string.IsNullOrEmpty(id) || !id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) continue;
            named++;
            if (!includeOtherStatuses && !FireEffectName(id)) continue;
            // Optional association only. Do not invalidate a readable status when the extra field fails.
            uint? key = instanceNumber != null && _reader.TryReadStruct<uint>(ptr + 0x4A, out var k) ? k : null;
            effects.Add(new(id, entry.SourceId, Timer(entry.Duration), Timer(entry.Remaining),
                entry.Stage, entry.Charges, entry.Effectiveness, key, instanceNumber?.Invoke(ptr)));
        }
        if (!_reader.TryReadStruct<StdVector>(buffs + 0x160, out var after) ||
            v.First != after.First || v.Last != after.Last) return new("changed", count, named, []);
        return new(named == count ? "ok" : "partial", count, named, effects);
    }
}
