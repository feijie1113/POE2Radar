using System.Runtime.InteropServices;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    // Candidate layouts: Gordin/GameHelper2 b49bf9b6 Actor, Buffs and AreaInstanceOffsets.
    // Fixed layouts only. Null indicates an unavailable sample, [] a valid empty vector.
    public sealed record DiagnosticSkill(int Slot, string Name, uint Key, int Stage, int CastType,
        int Uses, int[]? Pairs);
    public readonly record struct Deployment(uint EntityId, int SkillRow, int Kind, int Counter);

    [StructLayout(LayoutKind.Explicit, Size = 0x110)]
    private struct SkillSnapshot
    {
        [FieldOffset(8)] public int Stage;
        [FieldOffset(12)] public int CastType;
        [FieldOffset(0x40)] public uint Key;
        [FieldOffset(0x48)] public nint Effect;
        [FieldOffset(0xE4)] public int Uses;
        [FieldOffset(0x108)] public nint Stats;
    }

    internal static int DiagnosticCount(StdVector v, int stride, int limit)
    {
        if (stride <= 0 || limit <= 0) return -1;
        if (v.First == 0 && v.Last == 0 && v.End == 0) return 0;
        if (v.First < 65536 || v.Last < v.First || v.End < v.Last) return -1;
        long size = (long)v.Last - v.First;
        return size % stride == 0 && size / stride <= limit ? (int)(size / stride) : -1;
    }

    private T[]? DiagnosticVector<T>(nint address, int stride, int limit) where T : unmanaged
    {
        if (address < 65536 || !_reader.TryReadStruct<StdVector>(address, out var v)) return null;
        int count = DiagnosticCount(v, stride, limit);
        if (count < 0) return null;
        if (count == 0) return [];
        var data = new T[count * stride / System.Runtime.CompilerServices.Unsafe.SizeOf<T>()];
        var bytes = MemoryMarshal.AsBytes(data.AsSpan());
        if (_reader.TryReadBytes(v.First, bytes) != bytes.Length ||
            !_reader.TryReadStruct<StdVector>(address, out var after) ||
            v.First != after.First || v.Last != after.Last) return null;
        return data;
    }

    public (int[]? Area, int[]? Map) DiagnosticArea(nint area) =>
        (DiagnosticVector<int>(area + 0x148, 8, 4096), DiagnosticVector<int>(area + 0x168, 8, 4096));

    public (int? Current, int? Max) DiagnosticShield(nint entity)
    {
        if (_esOffKnown && _lifeAddr.TryGetValue(entity, out var life) && life != 0 &&
            _reader.TryReadStruct<VitalStruct>(life + _esOff, out var v) &&
            v.Max >= 0 && v.Current >= 0 && v.Current <= v.Max) return (v.Current, v.Max);
        return (null, null);
    }

    public (List<DiagnosticSkill>? Skills, List<Deployment>? Deployed, int Invalid) DiagnosticActor(
        nint player, bool skills, bool deployed, Func<string, bool> include)
    {
        nint actor = ResolveComponent(player, "Actor");
        if (actor == 0) return (null, null, 0);
        List<DiagnosticSkill>? list = null;
        List<Deployment>? objects = null;
        int invalid = 0;
        if (deployed && DiagnosticVector<int>(actor + 0xC48, 24, 256) is { } units)
        {
            objects = [];
            for (int i = 0; i < units.Length; i += 6)
                objects.Add(new((uint)units[i], units[i+1], units[i+2], units[i+4]));
        }
        if (skills && DiagnosticVector<nint>(actor + 0xB28, 16, 128) is { } slots)
        {
            list = [];
            for (int i = 0; i < slots.Length; i += 2)
            {
                if (slots[i] < 65536 || !_reader.TryReadStruct<SkillSnapshot>(slots[i], out var s))
                { invalid++; continue; }
                var namePtr = s.Effect >= 65536 ? Ptr(s.Effect) : 0;
                var name = namePtr == 0 ? "" : _reader.ReadStringUtf16(namePtr, 96);
                if (string.IsNullOrEmpty(name) || !name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
                    name = "";
                if (!include(name)) continue;
                var pairs = s.Stats < 65536 ? null : DiagnosticVector<int>(s.Stats + StatVector, 8, 4096);
                list.Add(new(i / 2, name, s.Key, s.Stage, s.CastType, s.Uses, pairs));
            }
        }
        return (list, objects, invalid);
    }
}
