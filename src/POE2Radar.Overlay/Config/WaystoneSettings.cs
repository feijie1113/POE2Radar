namespace POE2Radar.Overlay.Config;

public sealed record WaystoneProfile(string Name, string Block, string Warn, string Prefer)
{
    internal bool IsYield { get; init; }
    public string Rules { get; init; } = "";
    internal static string[] Terms(string? input) => (input ?? "").Split('\n',
        StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    internal bool Valid() => !string.IsNullOrWhiteSpace(Name) && Name.Length <= 32 &&
        StoneScore.Parse(Rules, out _) == null &&
        new[] { Block, Warn, Prefer }.All(s => s != null && s.Length <= 2000 &&
            Terms(s).All(t => t.Length <= 64 && !t.Any(char.IsControl)));
}

public sealed class WaystoneSettings
{
    // Opt out to use existing personal scoring profiles. Never rewrite user text.
    public bool YieldOnly { get; set; } = true;
    // See README for the five strategy votes, typical rolls and rounding.
    internal const string YieldTemplate = """
        怪群大小=0.313
        怪物效能=0.714
        物品稀有度=0.577
        怪物稀有度=0.526
        換界石掉落機率=0
        顏色 0=#C9D1DD
        顏色 20=#67C8FF
        顏色 40=#56E69B
        顏色 50=#D594FF
        顏色 60=#FFD454
        """;
    internal static readonly WaystoneProfile YieldProfile = new("刷寶收益", "", "", "") { Rules = YieldTemplate, IsYield = true };
    public string YieldRules { get; init; } = YieldTemplate;
    internal WaystoneProfile Selected => YieldOnly ? YieldProfile with { Rules = YieldRules } : Profiles[Active];

    public bool Batch { get; set; } = true;
    public bool Enabled { get; set; } = true;
    public int Active { get; set; }
    public WaystoneProfile[] Profiles { get; set; } =
    [
        new("黑武僧 · 點燃", "異常狀態門檻", "元素異常狀態施加\n更多怪物生命\n額外閃電傷害", "怪群大小"),
        new("高收益刷圖", "", "額外閃電傷害\n額外火焰傷害", "物品稀有度\n怪群大小"),
        new("安全升級", "額外閃電傷害\n額外火焰傷害\n額外冰冷傷害", "點燃地面\n攻擊速度", "怪群大小"),
        new("首領", "更多怪物生命", "額外閃電傷害\n額外火焰傷害", "物品稀有度")
    ];

    internal bool Valid() => StoneScore.Parse(YieldRules, out var score) == null &&
        score is not null && score.Adjust.Count == 0 && Profiles is { Length: > 0 and <= 24 } && Active >= 0 && Active < Profiles.Length &&
        Profiles.All(profile => profile?.Valid() == true);
}
