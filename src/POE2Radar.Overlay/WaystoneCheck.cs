using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Native;

namespace POE2Radar.Overlay;

internal sealed record WaystoneReport(string Title, string[] Block, string[] Warn, string[] Prefer, bool Unknown, (string Badge, string Color)? Score = null, bool YieldOnly = false);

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
        bool yieldOnly = ReferenceEquals(profile, WaystoneSettings.YieldProfile);
        if (unknown) return new(title, [], [], [], true, YieldOnly: yieldOnly);

        string[] Hits(string terms) => WaystoneProfile.Terms(terms)
            .Where(t => mods.Any(l => l.Contains(t, StringComparison.OrdinalIgnoreCase))).ToArray();
        StoneScore.Parse(profile.Rules, out var rules);
        var score = rules?.FromCopy(mods);
        if (yieldOnly) return new(title, [], [], [], score == null, score, true);
        return new(title, Hits(profile.Block), Hits(profile.Warn), Hits(profile.Prefer), false, score);
    }

    // InspectItem yields internal IDs and English lines. Secondary stats carry
    // rewards (pack size, rarity) even when the primary modifier is a curse.
    private static string? Alias(string stat) => stat switch
    {
        "map_monsters_ailment_threshold_+%" => "異常狀態門檻",
        "map_monsters_elemental_ailment_chance_+%" => "元素異常狀態施加",
        "map_monsters_life_+%" => "更多怪物生命",
        "map_monsters_%_all_damage_to_gain_as_fire" => "額外火焰傷害",
        "map_monsters_%_all_damage_to_gain_as_cold" => "額外冰冷傷害",
        "map_monsters_%_all_damage_to_gain_as_lightning" => "額外閃電傷害",
        "map_monsters_%_all_damage_to_gain_as_chaos" => "額外混沌傷害",
        "map_monster_attack_cast_and_movement_speed_+%" => "攻擊速度 施放速度 移動速度",
        "map_base_ground_fire_damage_to_deal_per_10_seconds" => "點燃地面 燃燒地面",
        "map_ground_ice_base_magnitude" => "冰緩地面",
        "map_ground_lightning" => "感電地面",
        "map_monsters_chance_to_inflict_bleeding_%" => "引起流血",
        "map_temporal_chains_curse_zones" => "時空鎖鏈",
        "map_monsters_additional_elemental_resistance" => "怪物元素抗性",
        "map_monsters_chance_to_poison_on_hit_%" => "造成中毒",
        "map_pack_size_+%" or "map_pack_size_+%_final_from_map" => "怪群大小",
        "map_item_drop_rarity_+%" or "map_item_drop_rarity_+%_final_from_map" => "物品稀有度",
        _ => null
    };

    internal static (string Badge, string Color) BatchMark(Poe2Live.ItemDetails item, WaystoneProfile profile,
        StoneScore? rules = null)
    {
        var lines = new List<string>();
        int[]? totals = rules == null ? null : new int[5];
        bool hasReward = false;
        bool incomplete = !item.Identified || item.Mods.Count == 0;
        foreach (var mod in item.Mods)
        {
            lines.AddRange(mod.TranslatedLines);
            var stats = ItemModTranslator.Shared.StatIdsFor(mod.ModId);
            if (stats == null) { incomplete = true; continue; }
            for (int i = 0; i < stats.Length; i++)
            {
                if (Alias(stats[i]) is { } text) lines.Add(text);
                if (totals == null) continue;
                int index = StoneScore.Stat(stats[i]);
                if (index < 0) continue;
                if (i >= mod.Values.Count || mod.Values[i] is < -1000 or > 1000)
                {
                    incomplete = true;
                    continue;
                }
                totals[index] += mod.Values[i];
                hasReward = true;
            }
        }
        if (rules != null)
            return incomplete || !hasReward ? ("?", "#D0D5DD") : rules.Rate(totals!, lines);
        bool Match(string terms) => WaystoneProfile.Terms(terms).Any(t =>
            lines.Any(l => l.Contains(t, StringComparison.OrdinalIgnoreCase)));
        if (Match(profile.Block)) return ("X", "#FF6262");
        if (Match(profile.Warn)) return ("!", "#FFD35C");
        if (incomplete) return ("?", "#D0D5DD");
        return Match(profile.Prefer) ? ("+", "#65ED9C") : (".", "#D0D5DD");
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
                _report = Analyze(text, settings.Selected);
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
