using System.Globalization;
using System.Text.RegularExpressions;

namespace POE2Radar.Overlay.Config;

internal sealed class StoneScore
{
    internal static readonly string[] Keys = ["怪群大小", "怪物效能", "物品稀有度", "怪物稀有度", "換界石掉落機率"];
    private static readonly string[] Simple = ["怪群大小", "怪物效能", "物品稀有度", "怪物稀有度", "换界石掉落机率"];
    private static readonly string[] English = ["Pack Size", "Monster Effectiveness", "Item Rarity", "Monster Rarity", "Waystone Drop Chance"];
    public decimal[] Weights { get; } = new decimal[5];
    public Dictionary<string, decimal> Adjust { get; } = new(StringComparer.OrdinalIgnoreCase);
    public SortedDictionary<int, string> Colors { get; } = new();

    // A blank profile keeps the original keyword badges. No expressions or scripts.
    internal static string? Parse(string? source, out StoneScore? result)
    {
        result = null;
        if (source == null || source.Length > 4000) return "評分文字最多 4000 字";
        if (string.IsNullOrWhiteSpace(source)) return null;
        var rules = new StoneScore();
        var seen = new HashSet<int>();
        int line = 0;
        foreach (var raw in source.Split('\n'))
        {
            line++;
            var s = raw.Trim();
            if (s.Length == 0 || s.StartsWith('#')) continue;
            var pair = s.Split(new[] { '=', '＝' }, 2, StringSplitOptions.TrimEntries);
            var error = $"第 {line} 行：";
            if (pair.Length != 2) return error + "請用 名稱=數值";
            string key = pair[0], value = pair[1];
            if (key.StartsWith("顏色 ") || key.StartsWith("颜色 "))
            {
                if (!int.TryParse(key.AsSpan(3).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int min)
                    || min > 999 || !Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$") || !rules.Colors.TryAdd(min, value))
                    return error + "顏色格式為 顏色 30=#55EE99，分數線不可重複";
                continue;
            }
            if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var n) || Math.Abs(n) > 100 || decimal.Round(n, 3) != n)
                return error + "數值範圍 -100 至 100，最多三位小數";
            if (key.StartsWith("詞綴 ") || key.StartsWith("词缀 "))
            {
                var term = key[3..].Trim();
                if (term.Length is 0 or > 64 || term.Any(char.IsControl) || !rules.Adjust.TryAdd(term, n))
                    return error + "詞綴需 1–64 字且不可重複";
                continue;
            }
            int index = Index(key);
            if (index < 0 || !seen.Add(index)) return error + "未知或重複的屬性 " + key;
            rules.Weights[index] = n;
        }
        if (seen.Count < 5) return "缺少 " + string.Join("、", Keys.Where((_, i) => !seen.Contains(i)));
        if (!rules.Colors.ContainsKey(0)) return "請設定最低分顏色，例如 顏色 0=#CBD5E1";
        result = rules;
        return null;
    }

    private static int Index(string name)
    {
        if (name is "换界石掉落几率" or "地图石掉落几率" or "地圖石掉落機率") return 4;
        for (int i = 0; i < Keys.Length; i++)
            if (name == Keys[i] || name == Simple[i] || name.Equals(English[i], StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    internal static int Stat(string id) => id switch
    {
        "map_pack_size_+%" or "map_pack_size_+%_final_from_map" => 0,
        "map_monster_potency_+%" or "map_monster_potency_+%_final_from_map" => 1,
        "map_item_drop_rarity_+%" or "map_item_drop_rarity_+%_final_from_map" => 2,
        "map_number_of_magic_and_rare_packs_+%_final_and_rare_monster_modifiers_chance_+%_final_from_map" => 3,
        "map_map_item_drop_chance_+%_final_from_map" => 4,
        _ => -1
    };

    internal (string Badge, string Color) Rate(int[] totals, IEnumerable<string> lines)
    {
        decimal sum = 0;
        for (int i = 0; i < totals.Length; i++) sum += totals[i] * Weights[i];
        foreach (var (term, delta) in Adjust)
            if (lines.Any(l => l.Contains(term, StringComparison.OrdinalIgnoreCase))) sum += delta;
        int score = (int)Math.Clamp(decimal.Round(sum, 0, MidpointRounding.AwayFromZero), 0, 999);
        return (score.ToString(CultureInfo.InvariantCulture), Colors.Last(c => c.Key <= score).Value);
    }

    internal (string Badge, string Color)? FromCopy(string[] lines)
    {
        int[] totals = new int[5];
        var seen = new HashSet<int>();
        foreach (var line in lines)
        {
            var m = Regex.Match(line, @"^[■\s]*([^:：]+)[:：]\s*([+-]?\d{1,4})%");
            if (!m.Success) continue;
            int i = Index(m.Groups[1].Value.Trim());
            if (i < 0) continue;
            if (!seen.Add(i)) return null;
            totals[i] = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        }
        return seen.Count == 0 ? null : Rate(totals, lines);
    }
}
