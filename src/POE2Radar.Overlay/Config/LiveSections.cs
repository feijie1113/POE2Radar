using System.Text.Json;
using System.Text.Json.Serialization;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Web;

namespace POE2Radar.Overlay.Config;

public sealed record PinStyle(float Size, string ActiveColor, string UsedColor, bool KeepAfterUse, string Shape)
{
    internal bool Valid(bool circle) => Size is >= .5f and <= 40 &&
        (circle ? LiveSections.Hex(ActiveColor) : ActiveColor == "rule" || LiveSections.Hex(ActiveColor)) &&
        ((!circle && UsedColor == "contrast") || LiveSections.Hex(UsedColor)) &&
        (Shape == (circle ? "Triad" : "rule") || IconLibrary.Contains(Shape));
}

public sealed record ShrineLabel(string Text, string Color);
public sealed class ShrineStyle
{
    public float FontSize { get; init; } = 15;
    public Dictionary<string,ShrineLabel> Effects { get; init; } = new()
    {
        ["FireShrine"] = new("火伤", "#FF4040"),
        ["LightningShrine"] = new("电伤", "#66BFFF"),
        ["ColdShrine"] = new("冰伤", "#68F0FF"),
        ["GloomShrine"] = new("混爆", "#D996FF"),
        ["AccelerationShrine"] = new("加速", "#73FF98"),
        ["DivineShrine"] = new("无敌", "#73FF98"),
        ["MagicFindShrine"] = new("稀有", "#FFDB50"),
        ["MassiveShrine"] = new("防御", "#73FF98"),
        ["RegenerationShrine"] = new("回复", "#73FF98"),
        ["ExperienceShrine"] = new("经验", "#FFDB50"),
        ["GoldShrine"] = new("金币", "#FF6565"),
        ["ResistanceShrine"] = new("全抗", "#73FF98"),
        ["DiamondShrine"] = new("必暴", "#FFA447"),
        ["CorruptShrine"] = new("腐化", "#FF6565"),
        ["UniqueGuidingPalmFireShrine"] = new("火伤", "#FF4040"),
        ["UniqueGuidingPalmLightningShrine"] = new("电伤", "#66BFFF"),
        ["UniqueGuidingPalmColdShrine"] = new("冰伤", "#68F0FF"),
        ["UniqueClosedFistChaosShrine"] = new("混爆", "#D996FF"),
        ["NoEquipmentShrine"] = new("转化", "#FF6565"),
        ["VampireCorruptedBloodAuraShrine"] = new("腐血", "#FF96CF"),
        ["VampireBeyondShrine"] = new("血兽", "#FF96CF"),
        ["VampireBleedShrine"] = new("流血", "#FF96CF"),
        ["VampireCullingShrine"] = new("斩杀", "#FF96CF"),
        ["VampireLeechShrine"] = new("吸血", "#FF96CF"),
        ["VampireCorruptedBloodOpeningBlowShrine"] = new("初血", "#FF96CF"),
        ["VampireSouleaterShrine"] = new("噬魂", "#FF96CF"),
        ["VampireBatSwarmShrine"] = new("血蝠", "#FF96CF"),
        ["VampireReapingScytheShrine"] = new("镰刀", "#FF96CF"),
        ["Unknown"] = new("神殿","#BFC5CC")
    };
    internal bool Valid() => FontSize is >= 8 and <= 36 && Effects is { Count: <= 128 } &&
        Effects.All(x => x.Key.Length is > 0 and <= 64 && x.Value is { Text.Length: >= 2 and <= 3 } &&
            x.Value.Text.All(c => c is >= '一' and <= '鿿') && LiveSections.Hex(x.Value.Color));
    internal ShrineLabel Resolve(string? id) => Effects.GetValueOrDefault(id ?? "Unknown") ??
        Effects.GetValueOrDefault("Unknown") ?? new("神殿","#BFC5CC");
}

public sealed record MapEntryStyle(bool Enabled = true, float Radius = 5, string Color = "#40FFFF", string Text = "")
{
    internal bool Valid() => Radius is >= 1 and <= 40 && LiveSections.Hex(Color) && Text is { Length: <= 8 } && !Text.Any(char.IsControl);
}

public sealed class MarkerTheme
{
    public MapEntryStyle MapEntry { get; init; } = new();
    public PinStyle SummoningCircle { get; init; } = new(10, "#FFD54A", "#AD9BFF", true, "Triad");
    public PinStyle Checkpoint { get; init; } = new(7, "rule", "contrast", true, "rule");
    public ShrineStyle Shrines { get; init; } = new();
    public float CircleReactivateRadius { get; init; } = 40;
    internal bool Valid() => MapEntry.Valid() && Shrines.Valid() && CircleReactivateRadius is >= 0 and <= 150 && SummoningCircle?.Valid(true) == true && Checkpoint?.Valid(false) == true;
}

internal sealed class LiveSections(RadarSettings s, DisplayRules rules)
{
    internal static readonly string[] Names = ["markers", "waystones", "stone-score", "tablets", "terrain", "hotkeys", "display", "diagnostics"];
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private sealed record Display(float ScaleMul, float OffX, float OffY, float RadarMapOpacity,
        float MapFontSize, bool RadarCurrentLayerOnly, bool ShowTerrain, bool ShowDecay);
    private sealed record Keys(Dictionary<string, int> Bindings, string Expedition);
    private sealed record Markers(PinStyle SummoningCircle, PinStyle Checkpoint, List<DisplayRule> Rules, float CircleReactivateRadius = 40, ShrineStyle? Shrines = null, MapEntryStyle? MapEntry = null);

    internal object Preview(string name, string text)
    {
        // Validate without invoking the returned commit action.
        Prepare(name, text);
        T Section<T>(string key) => JsonSerializer.Deserialize<T>(name == key ? text : Export(key), Json)!;
        var markers = Section<Markers>("markers");
        var display = Section<Display>("display");
        var terrain = Section<TerrainSettings>("terrain");
        var matcher = new DisplayRules(markers.Rules);
        object Pin(string title, string path, string kind = "normal", bool used = false,
            Poe2Live.EntityCategory category = Poe2Live.EntityCategory.Object, Poe2Live.Rarity rarity = Poe2Live.Rarity.NonMonster)
        {
            var dot = new Poe2Live.EntityDot(1, 0, default, default, category, "Metadata/" + path,
                100, 100, category != Poe2Live.EntityCategory.Monster, 0, rarity, false, used);
            var rule = matcher.Resolve(dot);
            if (used && rule is { Hide: true, Name: "Hide completed encounters" })
                rule = matcher.Resolve(dot with { IconComplete = false });
            return new { title, kind, used, rule };
        }
        const string checkpoint = "MiscellaneousObjects/Checkpoints/Checkpoint_Endgame";
        const string circle = "Terrain/Gallows/Leagues/StoneCircle/Objects/RuneRock_Controller";
        object[] pins =
        [
            Pin("記錄點", checkpoint, "checkpoint"), Pin("已啟用", checkpoint, "checkpoint", true),
            Pin("召喚法陣", circle, "circle"), Pin("已使用", circle, "circle", true),
            Pin("裂痕", "MiscellaneousObjects/Brequel/BrequelInitiator", "breach"),
            Pin("已崩塌", "MiscellaneousObjects/Brequel/BrequelInitiator", "breach", true),
            Pin("祭祀", "Terrain/Leagues/Ritual/RitualRuneInteractable"),
            Pin("探險", "MiscellaneousObjects/Expedition2/Expedition2Encounter", category: Poe2Live.EntityCategory.Other),
            Pin("深淵", "MiscellaneousObjects/Abyss/AbyssCrack"),
            Pin("精髓", "MiscellaneousObjects/Essence/EssenceMonolith"),
            Pin("神殿", "Shrines/Shrine", "shrine"),
            Pin("保險箱", "Chests/StrongBoxes/BasicStrongboxLow", category: Poe2Live.EntityCategory.Chest),
            Pin("傳送點", "MiscellaneousObjects/Waypoint"),
            Pin("入口", "MiscellaneousObjects/AreaTransition", category: Poe2Live.EntityCategory.Transition),
            Pin("回城門", "MiscellaneousObjects/TownPortal"),
            Pin("稀有怪物", "Monsters/Sample", category: Poe2Live.EntityCategory.Monster, rarity: Poe2Live.Rarity.Rare),
            Pin("頭目", "Monsters/Boss", category: Poe2Live.EntityCategory.Monster, rarity: Poe2Live.Rarity.Unique)
        ];
        var stones = Section<WaystoneSettings>("waystones");
        StoneScore.Parse(stones.Selected.Rules, out var scoring);
        int[][] samples = [[8,13,14,0,40], [7,16,12,23,55], [15,30,28,38,100], [23,45,40,46,120]];
        var badges = scoring == null ? null : samples.Select(v => scoring.Rate(v, [])).Select(x => new { x.Badge, x.Color }).ToArray();
        return new { mapEntry = markers.MapEntry ?? new MapEntryStyle(), markers.Shrines, markers.SummoningCircle, markers.Checkpoint, pins, display, terrain, badges, s.ShowPlayerBlip };
    }

    internal string Export(string name)
    {
        object value = name switch
        {
            "diagnostics" => s.Diagnostics,
            "markers" => new Markers(s.Markers.SummoningCircle, s.Markers.Checkpoint, rules.All.ToList(), s.Markers.CircleReactivateRadius, s.Markers.Shrines, s.Markers.MapEntry),
            "terrain" => s.Terrain,
            "waystones" => s.Waystones,
            "stone-score" => s.StonePlan,
            "tablets" => s.TabletPlan,
            "hotkeys" => new Keys(RadarHotkeys.Export(s), s.Expedition.CalculateHotkey),
            "display" => new Display(s.ScaleMul, s.OffX, s.OffY, s.RadarMapOpacity, s.MapFontSize,
                s.RadarCurrentLayerOnly, s.ShowTerrain, s.ShowDecay),
            _ => throw new InvalidDataException("未知設定檔")
        };
        return JsonSerializer.Serialize(value, Json);
    }

    internal static bool Hex(string? color) => color is { Length: 7 } && color[0] == '#' && color.Skip(1).All(char.IsAsciiHexDigit);
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    // Parse into detached values. No active setting changes until the entire file validates.
    internal Action Prepare(string name, string text)
    {
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var root = doc.RootElement;
        Require(root.ValueKind == JsonValueKind.Object, "需要 JSON 物件");
        T Read<T>() where T : class => root.Deserialize<T>(Json) ?? throw new InvalidDataException("空白設定");
        switch (name)
        {
            case "diagnostics":
                var diagnostics = Read<DiagnosticSettings>();
                diagnostics.Validate();
                return () => s.Diagnostics = diagnostics;
            case "display":
                var d = Read<Display>();
                Require(d.ScaleMul is >= .05f and <= 5 && d.RadarMapOpacity is >= 0 and <= 1 &&
                    d.MapFontSize is >= 8 and <= 36 && Math.Abs(d.OffX) <= 32768 && Math.Abs(d.OffY) <= 32768,
                    "請檢查縮放、透明度、偏移與字號 (8–36)");
                return () =>
                {
                    s.ScaleMul = d.ScaleMul; s.OffX = d.OffX; s.OffY = d.OffY;
                    s.RadarMapOpacity = d.RadarMapOpacity; s.MapFontSize = d.MapFontSize;
                    s.RadarCurrentLayerOnly = d.RadarCurrentLayerOnly; s.ShowTerrain = d.ShowTerrain; s.ShowDecay = d.ShowDecay;
                };
            case "terrain":
                var terrain = Read<TerrainSettings>();
                Require(root.TryGetProperty("rainbowColors", out var colors) && colors.ValueKind == JsonValueKind.Array &&
                    colors.GetArrayLength() is > 0 and <= RainbowPalette.MaxColors &&
                    colors.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String && Hex(x.GetString())) &&
                    Hex(terrain.EdgeColor) && Hex(terrain.InteriorColor), "顏色請用 #RRGGBB，調色盤限 1–24 色");
                Require(Hex(terrain.BossRoomColor) && terrain.BossRoomOpacity is >= 0 and <= 1 &&
                    terrain.BossRoomInsideOpacity is >= 0 and <= 1 && terrain.BossRoomTiles is { Length: <= 64 } &&
                    terrain.BossRoomTiles.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 256),
                    "BOSS 房間顏色 #RRGGBB，透明度 0–1，最多 64 個地形關鍵字");
                Require(terrain.OutlinePreset is >= 0 and <= 3 && terrain.EdgeOpacity is >= 0 and <= 1 &&
                    terrain.InteriorOpacity is >= 0 and <= 1 && (!root.TryGetProperty("rainbowStepMs", out var step) ||
                    step.GetInt32() is >= 250 and <= 10000), "模式 0–3，透明度 0–1，每色 250–10000 毫秒");
                return () => s.Terrain = terrain;
            case "hotkeys":
                var keys = Read<Keys>();
                return RadarHotkeys.Prepare(s, keys.Bindings, keys.Expedition);
            case "stone-score":
            case "tablets":
                var plan = Read<ScorePlan>();
                plan.Validate();
                return () => { if(name=="tablets") s.TabletPlan=plan; else s.StonePlan=plan; };
            case "waystones":
                var stones = Read<WaystoneSettings>();
                Require(root.TryGetProperty("profiles", out _) && stones.Valid(), "請檢查方案、顏色、權重及選取索引。純收益規則不可含詞綴加減分");
                return () => s.Waystones = stones;
            case "markers":
                var m = Read<Markers>();
                var theme = new MarkerTheme { SummoningCircle = m.SummoningCircle, Checkpoint = m.Checkpoint, CircleReactivateRadius = m.CircleReactivateRadius, MapEntry = m.MapEntry ?? new(), Shrines = m.Shrines ?? new() };
                Require(theme.Valid() && m.Rules.Count <= 300, "請檢查圖示、顏色及大小 (0.5–40)，最多 300 條規則");
                foreach (var r in m.Rules)
                {
                    Require(r != null && r.Match.Count <= 32 && r.Match.All(x => !string.IsNullOrWhiteSpace(x)) &&
                        r.Mods.All(x => !string.IsNullOrWhiteSpace(x)) && r.Categories.All(x => x == "Tile" ||
                        Enum.TryParse<Poe2Live.EntityCategory>(x, true, out var cat) && Enum.IsDefined(cat)) &&
                        r.Size is >= .5f and <= 40 && r.Opacity is >= 0 and <= 1 && Hex(r.Color) &&
                        (r.Hide || IconLibrary.Contains(r.Shape)) && r.Name.Length <= 60 && (r.Label?.Length ?? 0) <= 60 &&
                        r.Encounter is null or "Active" or "Complete" && r.Life is null or "Alive" or "Dead" &&
                        r.Poi is null or "Yes" or "No" && r.Chest is null or "Opened" or "Unopened" &&
                        r.Reaction is null or "Friendly" or "Hostile" && r.Rarity is null or "Normal" or "Magic" or "Rare" or "Unique",
                        $"請檢查規則 {r?.Name} 的條件、圖示、顏色與大小");
                }
                return () => { rules.Replace(m.Rules); s.Markers = theme; };
            default: throw new InvalidDataException("未知設定檔");
        }
    }
}
