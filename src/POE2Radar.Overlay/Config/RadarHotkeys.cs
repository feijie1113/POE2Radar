namespace POE2Radar.Overlay.Config;

/// <summary>One binding list for persisted config repair and live dashboard edits.</summary>
internal static class RadarHotkeys
{
    private sealed record Binding(string Name, Func<RadarSettings, int> Get,
        Action<RadarSettings, int> Set, bool Flask = false);

    private static readonly Binding Layer = new("radarLayerKey", s => s.RadarLayerKey, (s, k) => s.RadarLayerKey = k);
    private static readonly Binding[] Bindings =
    [
        new("radarToggleKey", s => s.RadarToggleKey, (s, k) => s.RadarToggleKey = k),
        new("addNearestKey", s => s.AddNearestKey, (s, k) => s.AddNearestKey = k),
        new("clearPathsKey", s => s.ClearPathsKey, (s, k) => s.ClearPathsKey = k),
        new("autoFlaskToggleKey", s => s.AutoFlaskToggleKey, (s, k) => s.AutoFlaskToggleKey = k),
        new("quitKey", s => s.QuitKey, (s, k) => s.QuitKey = k),
        new("atlasInspectKey", s => s.AtlasInspectKey, (s, k) => s.AtlasInspectKey = k),
        new("dashboardKey", s => s.DashboardKey, (s, k) => s.DashboardKey = k),
        new("lifeKey", s => s.LifeKey, (s, k) => s.LifeKey = k, Flask: true),
        new("manaKey", s => s.ManaKey, (s, k) => s.ManaKey = k, Flask: true),
        Layer
    ];

    internal static Dictionary<string, int> Export(RadarSettings s) =>
        Bindings.ToDictionary(b => b.Name, b => b.Get(s));

    internal static Action Prepare(RadarSettings s, Dictionary<string, int> keys, string expedition)
    {
        int planner = ExpeditionSettings.CalculateHotkeyVk(expedition);
        if (keys.Count != Bindings.Length || Bindings.Any(b => !keys.ContainsKey(b.Name)) ||
            keys.Values.Any(k => !Valid(k)) || keys.Values.Distinct().Count() != keys.Count ||
            (!string.Equals(expedition, "None", StringComparison.OrdinalIgnoreCase) &&
             (planner == 0 || !Valid(planner) || keys.ContainsValue(planner))))
            throw new InvalidDataException("快捷鍵缺失、重複或已保留");
        return () =>
        {
            foreach (var b in Bindings) b.Set(s, keys[b.Name]);
            if (s.Expedition.CalculateHotkey != expedition)
                s.Expedition = s.Expedition with { CalculateHotkey = expedition };
        };
    }

    private static bool Valid(int key) => key is >= 1 and <= 255 && !RadarAdjustments.Reserved(key);

    internal static bool FreeForSample(RadarSettings s) =>
        ExpeditionKey(s) != 0x60 && Bindings.All(b => b.Get(s) != 0x60);

    private static int ExpeditionKey(RadarSettings s) =>
        ExpeditionSettings.CalculateHotkeyVk(s.Expedition.CalculateHotkey);

    internal static bool AvailableForExpedition(RadarSettings s, int key) =>
        Valid(key) && Bindings.All(b => b.Get(s) != key);

    internal static bool TryAssign(RadarSettings s, string name, int key)
    {
        var binding = Array.Find(Bindings, b => b.Name == name);
        if (binding is null || !Valid(key) || ExpeditionKey(s) == key ||
            Bindings.Any(b => b != binding && b.Get(s) == key)) return false;
        binding.Set(s, key);
        return true;
    }

    internal static bool Normalize(RadarSettings s)
    {
        var defaults = new RadarSettings();
        var changed = s.HotkeyLayoutVersion < 1;
        if (changed)
        {
            // Only migrate an untouched trio once. Never displace another action or a custom planner key.
            if ((s.RadarToggleKey, s.AddNearestKey, s.ClearPathsKey) == (0x74, 0x75, 0x76) &&
                Bindings.All(b => b.Get(s) is < 0x71 or > 0x73) && ExpeditionKey(s) is < 0x71 or > 0x73)
            {
                s.RadarToggleKey = defaults.RadarToggleKey;
                s.AddNearestKey = defaults.AddNearestKey;
                s.ClearPathsKey = defaults.ClearPathsKey;
            }
            s.HotkeyLayoutVersion = 1;
        }

        // Reserve all valid user choices before repairing anything. A fallback must not steal
        // a later binding, especially a flask key.
        var used = new HashSet<int>();
        var repair = Bindings.Where(b => b != Layer && (!Valid(b.Get(s)) || !used.Add(b.Get(s)))).ToList();
        var planner = ExpeditionKey(s);
        if (!string.Equals(s.Expedition.CalculateHotkey, "None", StringComparison.OrdinalIgnoreCase)
            && (!Valid(planner) || !used.Add(planner)))
        {
            s.Expedition.CalculateHotkey = used.Add(0x65) ? "Numpad5" : "None";
            changed = true;
        }
        // Preserve existing F5 bindings (including Expedition) when adding the layer shortcut.
        if (!Valid(s.RadarLayerKey) || !used.Add(s.RadarLayerKey)) repair.Add(Layer);
        foreach (var b in repair)
        {
            var candidates = b.Flask ? Enumerable.Range(0x31, 9) : Enumerable.Range(0x70, 12);
            b.Set(s, candidates.Concat(Enumerable.Range(0x41, 26)).Prepend(b.Get(defaults)).First(used.Add));
        }
        return changed || repair.Count != 0;
    }
}
