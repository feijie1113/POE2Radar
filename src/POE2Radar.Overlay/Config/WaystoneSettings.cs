namespace POE2Radar.Overlay.Config;

public sealed record WaystoneProfile(string Name, string Block, string Warn, string Prefer)
{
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

    internal bool Valid() => Profiles is { Length: > 0 and <= 24 } && Active >= 0 && Active < Profiles.Length &&
        Profiles.All(profile => profile?.Valid() == true);
}
