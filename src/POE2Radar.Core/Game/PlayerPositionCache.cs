namespace POE2Radar.Core.Game;

/// <summary>One per reader. Cache only the component address, never the coordinates.</summary>
internal sealed class PlayerPositionCache(Func<nint, nint> resolve, Func<nint, Vector3?> read)
{
    private (nint Area, uint Sequence, nint Player) _key;
    private nint _render;
    private long _retryAt;

    internal void Reset()
    {
        _render = 0;
        _retryAt = 0;
    }

    internal Vector3? Read(nint area, uint sequence, nint player, long now)
    {
        var key = (area, sequence, player);
        if (_key != key)
        {
            _key = key;
            Reset();
        }
        if (player == 0 || now < _retryAt) return null;
        if (_render != 0 && ValidPosition(_render) is { } position) return position;

        // A stale address may still be readable but contain zeros. Retry once immediately,
        // then limit failed lookups while the next area is loading.
        _render = resolve(player);
        if (_render != 0 && ValidPosition(_render) is { } fresh) return fresh;
        _render = 0;
        _retryAt = now + 100;
        return null;
    }

    private Vector3? ValidPosition(nint address)
    {
        if (read(address) is not { } p || !float.IsFinite(p.X) || !float.IsFinite(p.Y) ||
            !float.IsFinite(p.Z) || (p.X == 0 && p.Y == 0)) return null;
        return p;
    }
}
