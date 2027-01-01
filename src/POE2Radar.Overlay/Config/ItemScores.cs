using System.Text.Json;
using System.Text.RegularExpressions;
using POE2Radar.Core.Game;
using static POE2Radar.Core.Game.Poe2Live;

namespace POE2Radar.Overlay.Config;

internal record Roll(string Id, int Min, int Max);
internal record Definition(string Domain, string Side, Roll[] Stats, string Text);
internal record Interval(decimal? Min = null, decimal? Max = null);
internal record Step(Dictionary<string,Interval> When, decimal Points, bool Block = false);
internal record Bonus(string Id, Step[] Steps, bool Enabled = true, bool Personal = false, bool Cumulative = false);
internal class Layer
{
    public string Name { get; init; } = "";
    public int MinCount { get; init; }
    public Dictionary<string,decimal> Weights { get; init; } = new();
    public SortedDictionary<int,string> Colors { get; init; } = new();
    public Bonus[] Rules { get; init; } = [];
}

internal sealed class ScorePlan : Layer
{
    public bool Enabled { get; init; } = true;
    public string UnknownColor { get; init; } = "#D1D5DB";
    public string BlockedColor { get; init; } = "#FF5050";
    public Dictionary<string,Layer> Types { get; init; } = new();
    public Layer[] Stages { get; init; } = [];
    public int FinalMinCount { get; init; }
    public Layer Corrupted { get; init; } = new();
    public Dictionary<string,Definition> Overrides { get; init; } = new();

    internal static T Load<T>(string file)
    {
        using var stream = typeof(ScorePlan).Assembly.GetManifestResourceStream(file)!;
        return JsonSerializer.Deserialize<T>(stream, LiveSections.Json)!;
    }

    internal void Validate()
    {
        static bool Color(string? s) => s != null && Regex.IsMatch(s, "^#[0-9A-Fa-f]{6}$");
        void Check(bool ok,string error) { if (!ok) throw new InvalidDataException(error); }
        Check(FinalMinCount is >=0 and <=32,"finalMinCount 应为 0–32");
        Check(Color(UnknownColor) && Color(BlockedColor),"颜色应为 #RRGGBB");
        Check(Stages.All(x=>x!=null) && Stages.Length <= 33 && Stages.Select(x=>x.MinCount).Distinct().Count()==Stages.Length,"阶段 minCount 重复");
        foreach(var (id,d) in Overrides)
            Check(d != null && d.Side is "prefix" or "suffix" or "other" && d.Stats.Length<=8 &&
                d.Stats.All(x=>x!=null && x.Min<=x.Max && !string.IsNullOrWhiteSpace(x.Id)), "词缀定义错误 "+id);
        Check(!string.IsNullOrWhiteSpace(Name) || Weights.Count>0 || Rules.Length>0,"需要方案名称或规则");
        Check(Types.Count<=128 && !Types.Keys.Any(string.IsNullOrWhiteSpace),"类型名为空或过多");
        var keys = ItemScores.Keys.Concat(Overrides.SelectMany(x=>x.Value.Stats.Select(y=>"stat:"+y.Id)))
            .Concat(Overrides.Keys.Select(x=>"mod:"+x)).ToHashSet();
        foreach(var l in Types.Values.Concat(Stages).Append(this).Append(Corrupted))
        {
            Check(l!=null && !l.Rules.Any(r=>r==null || r.Steps.Any(b=>b==null)), "规则不能为 null");
            Check(l!.MinCount is >=0 and <=32 && l.Colors.Values.All(Color) && (l.Colors.Count==0 || l.Colors.ContainsKey(0)), "阶段数量或颜色错误，需要 0 分颜色");
            foreach(var (k,w) in l.Weights) Check(keys.Contains(k) && w is >=-10000 and <=10000,"未知属性或权重超限 "+k);
            var ids = new HashSet<string>();
            Check(l.Rules.Length<=256,"每层最多 256 条规则");
            foreach(var r in l.Rules)
            {
                Check(!string.IsNullOrWhiteSpace(r.Id) && ids.Add(r.Id) && r.Steps.Length is >0 and <=32,"规则名称重复或 steps 无效 "+r.Id);
                foreach(var b in r.Steps)
                {
                    Check(b.Points is >=-100000 and <=100000 && b.When.Count is >0 and <=32,"条件或奖励超限 "+r.Id);
                    foreach(var (k,v) in b.When) Check(keys.Contains(k) && v!=null && (v.Min!=null || v.Max!=null) && !(v.Min>v.Max),"未知条件或范围错误 "+r.Id+" "+k);
                }
            }
        }
    }
}

internal static class ItemScores
{
    internal static readonly Dictionary<string,Definition> Catalog = ScorePlan.Load<Dictionary<string,Definition>>("score-catalog.json");
    internal static readonly string[] Rewards = ["pack","effect","rarity","monsters","drops"];
    internal static readonly string[] Keys = Catalog.SelectMany(m=>m.Value.Stats.Select(s=>"stat:"+s.Id))
        .Concat(Catalog.Keys.Select(m=>"mod:"+m)).Concat(Rewards).Append("count").Distinct().Order().ToArray();
    internal record Part(string Id,decimal Value,decimal Factor,decimal Points,bool Personal);
    internal record Result(string Badge,string Color,decimal? Score,decimal Yield,decimal Preference,string Plan,string Stage,
        int Count,int Prefixes,int Suffixes,Dictionary<string,int> Totals,List<object> Mods,List<Part> Breakdown,List<string> Errors,bool Blocked);

    internal static Result Rate(ItemDetails item, ScorePlan plan, WaystoneProfile? profile=null, StoneScore? legacy=null)
    {
        var totals=new Dictionary<string,int>();
        var errors=new List<string>();
        var mods=new List<object>();
        var lines=new List<string>();
        var parts=new List<Part>();
        int count=0,pre=0,suf=0;
        if (!item.Identified) errors.Add("未鉴定");
        if (!item.Complete || item.Rarity is Rarity.NonMonster) errors.Add("读取不完整");
        foreach(var m in item.Mods)
        {
            bool active=m.Kind==AffixKind.Explicit;
            if(active) count++;
            var def=plan.Overrides.GetValueOrDefault(m.ModId) ?? Catalog.GetValueOrDefault(m.ModId);
            var rolls=def?.Stats;
            if (active && def?.Side=="prefix") pre++;
            if (active && def?.Side=="suffix") suf++;
            if (rolls==null)
            {
                var ids=ItemModTranslator.Shared.StatIdsFor(m.ModId);
                if (ids!=null) rolls=ids.Select(id=>new Roll(id,int.MinValue,int.MaxValue)).ToArray();
                if (active || ids==null) errors.Add("缺少定义 "+m.ModId);
            }
            var local=new Dictionary<string,int>();
            var stats=new List<object>();
            totals["mod:"+m.ModId]=1;
            lines.AddRange(m.TranslatedLines);
            if (rolls!=null)
            {
                if(m.Values.Count!=rolls.Length) errors.Add("Roll 数量不符 "+m.ModId);
                for(int i=0;i<rolls.Length;i++)
                {
                    var r=rolls[i];
                    int? value=i<m.Values.Count?m.Values[i]:null;
                    stats.Add(new {r.Id,value,min=r.Min==int.MinValue?(int?)null:r.Min,max=r.Max==int.MaxValue?(int?)null:r.Max});
                    if(value==null) continue;
                    if(value is <-1000000 or >1000000 || value<r.Min || value>r.Max)
                    { errors.Add("Roll 越界 "+m.ModId+" "+r.Id); continue; }
                    if(WaystoneCheck.Alias(r.Id) is {} alias) lines.Add(alias);
                    string key="stat:"+r.Id;
                    totals[key]=totals.GetValueOrDefault(key)+value.Value;
                    if (def?.Domain=="tablet" && active) local[key]=local.GetValueOrDefault(key)+value.Value;
                    int j=StoneScore.Stat(r.Id);
                    if(j>=0) {
                        key=Rewards[j];
                        totals[key]=totals.GetValueOrDefault(key)+value.Value;
                        local[key]=local.GetValueOrDefault(key)+value.Value;
                    }
                }
            }
            mods.Add(new {m.ModId,kind=m.Kind.ToString(),def?.Side,m.Values,m.TranslatedLines,def?.Text,stats,rewards=local});
        }
        if(count==0 && item.Rarity is Rarity.Magic or Rarity.Rare) errors.Add("缺少显性词缀");
        totals["count"]=count;
        var type=item.Metadata.Split('/').Last().Split('@')[0];
        // An unknown corruption status cannot be taken as evidence of craftability.
        var stageCount=item.Corrupted==false ? count : Math.Max(plan.FinalMinCount,count);
        var stage=plan.Stages.Where(x=>x.MinCount<=stageCount).MaxBy(x=>x.MinCount);
        var layers=new Layer?[]{plan,plan.Types.GetValueOrDefault(type),stage,item.Corrupted==true?plan.Corrupted:null};
        var weights=new Dictionary<string,decimal>();
        var rules=new Dictionary<string,Bonus>();
        var colors=legacy?.Colors ?? new SortedDictionary<int,string>{{0,plan.UnknownColor}};
        if(legacy!=null)
        {
            for(int i=0;i<Rewards.Length;i++) weights[Rewards[i]]=legacy.Weights[i];
            foreach(var (term,add) in legacy.Adjust)
                if(lines.Any(x=>x.Contains(term,StringComparison.OrdinalIgnoreCase))) parts.Add(new(term,1,add,add,true));
        }
        foreach(var layer in layers)
        {
            if(layer==null) continue;
            foreach(var (k,w) in layer.Weights) weights[k]=w;
            foreach(var b in layer.Rules) rules[b.Id]=b;
            if(layer.Colors.Count>0) colors=layer.Colors;
        }
        foreach(var (key,w) in weights)
            if(totals.TryGetValue(key,out int v)) parts.Add(new(key,v,w,w*v,false));
        bool blocked=false;
        foreach(var r in rules.Values)
        {
            if(!r.Enabled) continue;
            for(int i=r.Steps.Length-1;i>=0;i--)
            {
                var b=r.Steps[i];
                if(!b.When.All(p=>totals.TryGetValue(p.Key,out int v) && !(v<p.Value.Min || v>p.Value.Max))) continue;
                blocked|=b.Block;
                parts.Add(new(r.Id+"#"+(i+1),1,b.Points,b.Points,r.Personal));
                if(!r.Cumulative) break;
            }
        }
        decimal yieldScore=parts.Where(x=>!x.Personal).Sum(x=>x.Points), bd=parts.Where(x=>x.Personal).Sum(x=>x.Points);
        var total=decimal.Round(yieldScore+bd,0,MidpointRounding.AwayFromZero);
        string color=colors.Last(c=>c.Key<=Math.Max(0,total)).Value;
        string badge=total.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if(profile!=null && legacy==null && errors.Count==0) (badge,color)=WaystoneCheck.BatchMark(item,profile,null);
        return new(errors.Count>0?"?":blocked?"!":badge, errors.Count>0?plan.UnknownColor:blocked?plan.BlockedColor:color,
            errors.Count>0 || (profile!=null && legacy==null)?null:total,yieldScore,bd,profile?.Name??plan.Name,
            item.Corrupted==true?plan.Corrupted.Name+(stage==null?"":" · "+stage.Name):stage?.Name??plan.Name,count,pre,suf,totals,mods,parts,errors,blocked);
    }
}
