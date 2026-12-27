using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Native;

namespace POE2Radar.Overlay;

internal sealed record WaystoneReport(string Title, string[] Block, string[] Warn, string[] Prefer, bool Unknown);

internal sealed class WaystoneCheck
{
    private static readonly Regex Header = new(
        @"^(?:Item Class|物品種類|物品类别|物品种类|物品類別)\s*[:：]\s*(?:Waystones?|換界石|换界石|引路石|地图石|地圖石)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Tier = new(@"(?:Tier|階級|阶级|等阶|等階|阶层|階層)\s*[:：]?\s*([0-9]{1,2})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static WaystoneReport? Analyze(string text, WaystoneProfile profile)
    {
        var lines = text.Split(new[] { '\r','\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 3) return null;
        var header = lines.TakeWhile(l => !l.StartsWith("--------")).Take(6).ToArray();
        var tier = Tier.Match(string.Join(" ", header));
        if (!Header.IsMatch(lines[0]) && !(tier.Success && header.Any(l =>
            Regex.IsMatch(l, @"^(Waystone|換界石|换界石|引路石|地图石|地圖石)\s*[(（]", RegexOptions.IgnoreCase)))) return null;

        var title = (tier.Success ? "T" + tier.Groups[1].Value : "MAP") + " · " + profile.Name;
        var mods = lines.Skip(header.Length).Where(l => !l.StartsWith("--------") &&
            !l.StartsWith('{') && !l.StartsWith("Can be used", StringComparison.OrdinalIgnoreCase) &&
            !l.StartsWith("可用於") && !l.StartsWith("可用于")).ToArray();
        bool unknown = !lines.Any(l => l.StartsWith("--------")) || mods.Length == 0 || mods.Any(l => l.Equals("Unidentified", StringComparison.OrdinalIgnoreCase)
            || l is "未鑑定" or "未鑒定" or "未鉴定" or "未辨識");
        if (unknown) return new(title, [], [], [], true);

        string[] Hits(string terms) => WaystoneProfile.Terms(terms)
            .Where(t => mods.Any(l => l.Contains(t, StringComparison.OrdinalIgnoreCase))).ToArray();
        return new(title, Hits(profile.Block), Hits(profile.Warn), Hits(profile.Prefer), false);
    }

    private uint _sequence = GetClipboardSequenceNumber();
    private bool _pressed;
    private long _pending, _expires;
    private WaystoneReport? _report;

    // Some game copies have no owner HWND. Never accept a known foreign window
    // or a failed PID lookup for a non-null window.
    internal static bool AcceptOwner(nint window, uint owner, int pid) =>
        window == 0 || (pid > 0 && owner == pid);

    // Only inspect a new copy after a manual Ctrl+C in the foreground game.
    internal WaystoneReport? Poll(bool focused, bool copy, int pid, WaystoneSettings settings, long now)
    {
        bool trigger = copy && !_pressed;
        _pressed = copy;
        if (!focused || !settings.Enabled)
        {
            _pending = 0;
            _report = null;
            return null;
        }
        uint seq = GetClipboardSequenceNumber();
        if (trigger)
        {
            _pending = now + 650;
            _report = null;
        }
        if (now < _pending && seq != _sequence)
        {
            if (ReadText(pid) is { } text)
            {
                _pending = 0;
                _report = Analyze(text, settings.Profiles[settings.Active]);
                _expires = now + 7000;
            }
        }
        if (now >= _pending) _sequence = seq;
        return now < _expires ? _report : null;
    }

    private static string? ReadText(int pid)
    {
        if (!OpenClipboard(0)) return null;
        try
        {
            // Verify ownership while the clipboard is locked against replacement.
            var window = GetClipboardOwner();
            uint owner = 0;
            if (window != 0) OverlayNative.GetWindowThreadProcessId(window, out owner);
            if (!AcceptOwner(window, owner, pid)) return null;
            var handle = GetClipboardData(13); // CF_UNICODETEXT
            if (handle == 0) return null;
            long size = (long)GlobalSize(handle);
            if (size is < 2 or > 65536) return null;
            var ptr = GlobalLock(handle);
            if (ptr == 0) return null;
            try { return Marshal.PtrToStringUni(ptr, (int)(size / 2)).Split('\0')[0]; }
            finally { GlobalUnlock(handle); }
        }
        finally { CloseClipboard(); }
    }

    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern nint GetClipboardOwner();
    [DllImport("user32.dll")] private static extern bool OpenClipboard(nint window);
    [DllImport("user32.dll")] private static extern nint GetClipboardData(uint format);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(nint handle);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint handle);
}
