namespace POE2Radar.Overlay.Config;

// Published as a single snapshot. No configurable addresses, paths or executable expressions.
internal sealed record DiagnosticSettings
{
    public bool ShowFireEstimate { get; init; } = true;
    public bool FireRelative { get; init; } = true;
    public int FireHoldSeconds { get; init; } = 12;
    public int[] FireDecayIds { get; init; } = [27467];
    public int[] FireIgnitedIds { get; init; } = [1787];
    public int FireConsumeMs { get; init; } = 200;
    public bool FireLogChanges { get; init; } = true;
    public int IntervalMs { get; init; } = 25;
    public int DetailMs { get; init; } = 100;
    public int DurationSeconds { get; init; } = 90;
    public int MaxMiB { get; init; } = 64;
    public int Radius { get; init; } = 200;
    public int MonsterLimit { get; init; } = 40;
    public int GroundLimit { get; init; } = 32;
    public int EffectLimit { get; init; } = 16;
    public int TerminalLimit { get; init; } = 32;
    public bool PlayerStats { get; init; } = true;
    public bool SkillStats { get; init; } = true;
    public bool AreaStats { get; init; } = true;
    public bool DeployedEntities { get; init; } = true;
    public bool CaptureVitals { get; init; } = true;
    public bool CaptureEffects { get; init; } = true;
    public bool FireGround { get; init; } = true;
    public int[] StatIds { get; init; } = [];
    public string[] SkillNames { get; init; } = [];
    public string[] EffectNames { get; init; } = [];
    public string[] MonsterPaths { get; init; } = [];
    public string[] ExtraEntityPaths { get; init; } = [];

    internal static bool Match(string value, string[] terms) =>
        terms.Length == 0 || terms.Any(t => value.Contains(t, StringComparison.OrdinalIgnoreCase));

    internal void Validate()
    {
        static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new InvalidDataException($"{name} 需為 {min}–{max}");
        }
        Range(FireHoldSeconds, 1, 30, "fireHoldSeconds");
        Range(FireConsumeMs, 50, 500, "fireConsumeMs");
        foreach (var ids in new[] { FireDecayIds, FireIgnitedIds })
            if (ids is not { Length: > 0 and <= 16 } || ids.Any(x => x <= 0) || ids.Distinct().Count() != ids.Length)
                throw new InvalidDataException("Fire IDs: 1–16 unique positive integers");
        Range(IntervalMs, 25, 2000, "intervalMs");
        Range(DetailMs, 50, 5000, "detailMs");
        Range(DurationSeconds, 5, 600, "durationSeconds");
        Range(MaxMiB, 1, 128, "maxMiB");
        Range(Radius, 1, 500, "radius");
        Range(MonsterLimit, 0, 100, "monsterLimit");
        Range(GroundLimit, 0, 96, "groundLimit");
        Range(EffectLimit, 0, 64, "effectLimit");
        Range(TerminalLimit, 0, 100, "terminalLimit");
        if (StatIds.Length > 1024 || StatIds.Any(id => id <= 0) || StatIds.Distinct().Count() != StatIds.Length)
            throw new InvalidDataException("statIds 最多 1024 個不重複正整數");
        foreach (var list in new[] { SkillNames, EffectNames, MonsterPaths, ExtraEntityPaths })
            if (list.Length > 64 || list.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 128 || t.Any(char.IsControl)))
                throw new InvalidDataException("每組最多 64 個非空關鍵字，長度上限 128");
    }
}
