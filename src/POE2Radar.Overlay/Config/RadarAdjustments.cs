namespace POE2Radar.Overlay.Config;

/// <summary>Render-thread NumPad state. All times are monotonic milliseconds.</summary>
internal sealed class RadarAdjustments
{
    private const int InitialDelay = 350, RepeatInterval = 100, SaveDelay = 300;

    private sealed record Adjustment(int Key, Action<RadarSettings> Apply, bool Repeat = true);
    private static readonly Adjustment[] Controls =
    [
        new(0x68, s => s.OffY -= 20),
        new(0x64, s => s.OffX -= 20),
        new(0x66, s => s.OffX += 20),
        new(0x62, s => s.OffY += 20),
        new(0x67, s => s.RadarMapOpacity -= 0.05f),
        new(0x69, s => s.RadarMapOpacity += 0.05f),
        new(0x61, s => s.ScaleMul -= 0.05f),
        new(0x63, s => s.ScaleMul += 0.05f),
        new(0x6B, s => s.Terrain.CycleOutline(), Repeat: false) // VK_ADD
    ];

    private readonly long?[] _next = new long?[Controls.Length];
    private long? _saveAt;

    internal static bool Reserved(int key) => Array.Exists(Controls, c => c.Key == key);

    internal bool Poll(RadarSettings settings, bool focused, Func<int, bool> down, long now)
    {
        for (int i = 0; i < Controls.Length; i++)
        {
            var control = Controls[i];
            if (!down(control.Key)) { _next[i] = null; continue; }
            // A key held across Alt-Tab must be released before it can fire again.
            if (!focused) { _next[i] = long.MaxValue; continue; }
            if (_next[i] > now) continue;
            _next[i] = control.Repeat
                ? now + (_next[i] is null ? InitialDelay : RepeatInterval)
                : long.MaxValue;
            control.Apply(settings);
            _saveAt = now + SaveDelay;
        }
        return _saveAt <= now && Flush();
    }

    internal bool Flush()
    {
        var dirty = _saveAt.HasValue;
        _saveAt = null;
        return dirty;
    }
}
