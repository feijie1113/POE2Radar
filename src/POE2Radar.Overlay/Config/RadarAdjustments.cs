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

    // Runtime only. The saved preset is always a moving rainbow on the next launch.
    private const int Subtract = 0x6D; // VK_SUBTRACT
    private bool _subtractDown, _held;
    private long? _lastFrame;
    internal long OutlineTimeMs { get; private set; }

    internal static bool Reserved(int key) => key == Subtract || Array.Exists(Controls, c => c.Key == key);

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
        UpdateOutline(settings, focused, down(Subtract), now);
        return _saveAt <= now && Flush();
    }

    private void UpdateOutline(RadarSettings settings, bool focused, bool subtract, long now)
    {
        // Track key edges even outside the game, so Alt-Tab and long presses cannot toggle twice.
        bool pressed = subtract && !_subtractDown;
        _subtractDown = subtract;
        if (!settings.Terrain.RainbowOutline)
        {
            _held = false;
            _lastFrame = null;
            OutlineTimeMs = 0;
            return;
        }

        if (focused && settings.RadarMapVisible && _lastFrame is long previous)
        {
            // Poll runs before drawing. A toggle keeps the previous frame's exact blend,
            // including when the key arrives just across a color boundary.
            if (pressed) _held = !_held;
            else if (!_held) OutlineTimeMs += now - previous;
        }
        _lastFrame = now;
    }

    internal bool Flush()
    {
        var dirty = _saveAt.HasValue;
        _saveAt = null;
        return dirty;
    }
}
