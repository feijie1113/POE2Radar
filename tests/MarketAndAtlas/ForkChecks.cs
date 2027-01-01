using AtlasReader = POE2Radar.Core.Game.Poe2Atlas;
using System.Numerics;
using Live = POE2Radar.Core.Game.Poe2Live;
using WorldPoint = POE2Radar.Core.Game.Vector3;
using System.Text.Json;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Web;

internal static class ForkChecks
{
    private static void CheckOutline(RadarSettings settings)
    {
        var keys = new RadarAdjustments();
        var terrain = settings.Terrain;
        var fill = (terrain.InteriorColor, terrain.InteriorOpacity, terrain.EdgeOpacity);
        bool Press(long time, bool focused = true) => keys.Poll(settings, focused, key => key == 0x6A, time);
        void Release(long time) => keys.Poll(settings, true, _ => false, time);

        Check(RadarAdjustments.Reserved(0x6A) && terrain.OutlineColor == "#3CDCFF", "Default cyan and VK_MULTIPLY");
        keys.Poll(settings, true, key => key == 0x6B || key == 0x6D, 0);
        Check(!RadarAdjustments.Reserved(0x6B) && !RadarAdjustments.Reserved(0x6D) &&
              terrain.OutlinePreset == 0 && !keys.Flush(), "Leave NumPad +/- to game zoom");
        Press(0, false); Press(100);
        Check(terrain.OutlinePreset == 0, "Ignore held key across focus change");
        Release(110); Press(120);
        Check(Press(800) && terrain.OutlineColor == "#100B24", "Hold switches once and schedules save");
        settings.Save();
        Check(RadarSettings.Load().Terrain.OutlineColor == "#100B24", "Remember outline across restart");
        Release(810); Press(820);
        Check(terrain.OutlineColor == "#FFFF60", "Bright outline");
        Release(830); Press(840);
        Check(terrain.RainbowOutline, "Fourth press mode is animated");
        terrain.RainbowColors = ["#12ab56", "#010203"];
        settings.Save();
        var restored = RadarSettings.Load().Terrain;
        Check(restored.RainbowOutline && restored.RainbowColors.SequenceEqual(new[] { "#12AB56", "#010203" }),
              "Remember custom rainbow across restart");
        Check(RainbowPalette.From([]) == RainbowPalette.Default &&
              RainbowPalette.From(["#00X000"]) == RainbowPalette.Default &&
              RainbowPalette.From(Enumerable.Repeat("#FFFFFF", 25).ToArray()) == RainbowPalette.Default,
              "Use defaults for invalid palettes");
        Release(850); Press(860);
        Check(!terrain.RainbowOutline && terrain.OutlineColor == "#3CDCFF" &&
              fill == (terrain.InteriorColor, terrain.InteriorOpacity, terrain.EdgeOpacity), "Wrap without changing fill or opacity");
        terrain.EdgeColor = "#123456";
        for (var i = 0; i < 4; i++) terrain.CycleOutline();
        Check(terrain.OutlineColor == "#123456", "Return to custom outline");
    }

    private static void CheckFireConsensus()
    {
        Check(FireEstimate.Profile([20421,75800,20426,1485,18735,30,27662,121,17538,150,17453,163],
            [12181,1,9358,97,201,-67,17453,119]).Legacy && !FireEstimate.Profile([], []).Legacy, "Legacy rate model only");
        var fresh = FireEstimate.Profile([20421,87500,20426,1485,27662,121,17453,129],[9358,109,17453,85]);
        Check(!fresh.Legacy && fresh.GainOffset == 44, "Gear changes retain dynamic gain");
        Check(FireEstimate.Consumed(24334,0,31,200) && FireEstimate.Consumed(30634,0,32,200) &&
            !FireEstimate.Consumed(113884,115234,31,200) && !FireEstimate.Consumed(900,null,10,200) &&
            !FireEstimate.Consumed(200,0,225,200), "Ignite alone or missing stats cannot confirm consumption");
        Check(FireEstimate.Decay([456,200,123,0],[123,456]) == 0, "First present stat wins");
        var fire = new Live.EffectSample("ok",1,1,[new("ignited",1591,.7425f,null,0,0,0)]);
        Check(FireEstimate.OwnIgnite(fire,1591) && !FireEstimate.OwnIgnite(fire,902), "Short ignite source");
        var relative = new FireEstimate.RelativeFire();
        Check(relative.Observe(9516,107960,214,1,.825f) == null &&
            relative.Observe(19344,4623246,214,1,.7425f) == null &&
            relative.Observe(25016,183202368,146,1,.7425f) == null &&
            relative.Observe(25016,170116512,146,1,.7425f) == null &&
            relative.Observe(25391,73302192,112,1,1.485f) == null &&
            relative.Observe(25969,220279072,146,1,.7425f) == 132577 &&
            relative.Observe(26094,85058256,146,1,1.485f) == 132577 &&
            relative.Observe(33000,85058256,146,1,1.485f) == null, "Relative fire without a visible stack reset");
        var spread = new FireEstimate.Spread();
        spread.Reset(24334,39515);
        Check(!spread.Match(43093,37637340,129,1,.7425f) && spread.Match(43140,34283520,129,1,.7425f) &&
            spread.Match(44453,40431316,146,1,.7425f) && !spread.Match(44500,176166,146,1,.825f),
            "Propagation across changing gains, reject unrelated fire");
        Check(FireEstimate.Rate([1787,1,3157,100,18890,100]) == 100 &&
              FireEstimate.Rate([1787,1,3157,100,18890,100,302,-60]) == null &&
              FireEstimate.Rate([1787,1,3157,100,18890,120]) == null &&
              FireEstimate.Rate([1787,1,3157,100,18890,100,3499,1]) == null, "Reject mixed damage");
        var fit = new FireConsensus();
        void Replay(int expected, (long Time,int Rate,int Gain,int Full)[] hits)
        {
            fit.Clear();
            uint id = 0;
            foreach (var hit in hits)
            {
                ++id;
                Check(fit.Observe(hit.Time,id,hit.Rate,hit.Gain,hit.Full) &&
                    !fit.Observe(hit.Time,id,hit.Rate,hit.Gain,hit.Full), "One vote per target");
                Check(id < 2 ? fit.Estimate == null : fit.Estimate == expected, "Streaming fire estimate");
                if (id == 1) Check(fit.Label().Contains('–') && fit.Label(expected).EndsWith('?') &&
                    fit.Label(1).Contains('–'), "Provisional label must match a damage candidate");
            }
        }
        Replay(21634, [
            (10094,22843324,163,0),(10094,21194832,163,0),(15204,24570582,180,0),
            (15204,23066230,180,0),(15204,22815524,180,0),(15204,23066230,180,0),
            (16375,21901344,163,0),(16375,20488320,163,0),(16454,20959362,163,0),
            (16547,23314264,163,0),(17610,18864950,129,0),(22844,13619448,95,0),
            (23625,13619448,95,0),(23860,16895016,112,0),(27172,20045076,146,0),
            (28422,23785304,163,0),(28422,20488320,163,0),(29907,15994116,129,0),
            (30000,18044668,129,0),(31360,17585672,129,1),(34469,17585672,129,1),
            (34969,19389324,129,1),(35922,20663250,112,1),(35922,18367344,112,1),
            (35985,16280140,112,1),(37735,14974606,95,1)]);
        fit.Observe(38000,99,40211440,214,0);
        Check(fit.Estimate == null, "Incompatible fire clears the old result");
        Replay(30634, [
            (12125,40211440,214,0),(36813,31227876,180,1),(36813,30447228,180,1),
            (39109,37031520,163,1),(42953,32237188,146,1),(44984,31605734,129,1),
            (48672,35131396,180,1),(48672,32008620,180,1),(48797,33570008,180,1),
            (49813,39034816,180,1),(49813,34740968,180,1),(60609,38920528,197,1)]);
        fit.Observe(92000,99,40211440,214,0);
        Check(fit.Estimate == null, "Expired samples cannot confirm a fire");
        fit.Observe(93000,100,40211440,214,0);
        fit.Observe(94000,101,40211440,214,0);
        Check(fit.Estimate == null, "Repeated ambiguous rates stay pending");
        Replay(65855, [(1656,57665628,146,0),(2469,52301420,146,0),(2609,50559644,129,0)]);
    }

    private static void CheckIgnite(string root)
    {
        var first = Live.FindFireStats([27467, 900, 1787, 0, 3159, 980]);
        var second = Live.FindFireStats([1787, 1, 7494, 100, 22646, 300, 26158, 400, 18890, 99]);
        Check(first.Read && first.Decay == 900 && first.Ignited == 0 && first.Combined == null &&
            first.Dot == 980 && second.BaseFire == 100 && second.Chaos == 300 && second.Combined == 400 &&
            second.ExtraDot == 99 && !Live.FindFireStats([1787]).Read, "Separate fire fields and absent values");
        var oil = Live.FindFireStats([26592, 1, 24506, 43, 24507, 65, 3349, 123, 3351, 234, 7474, 170]);
        Check(oil.HasFire && oil.FromOil == 1 && oil.OilMin == 43 && oil.OilMax == 65 &&
            oil.GroundBase == 123 && oil.GroundFinal == 234 && oil.GroundIntermediate == 170, "Oil candidate fields");
        Check(Live.EffectCount(new POE2Radar.Core.Game.StdVector { First = 65536, Last = 65552, End = 65552 }) == 2 &&
            Live.EffectCount(new POE2Radar.Core.Game.StdVector { First = 65536, Last = 65545, End = 65552 }) < 0 &&
            Live.EffectCount(new POE2Radar.Core.Game.StdVector { First = 65536, Last = 69000, End = 69000 }) < 0, "Bounded effects");
        Check(Live.FireEffectName("ignited") && !Live.FireEffectName("chilled") &&
            IgniteSample.GroundCandidate("Metadata/Effects/OilGrenade") &&
            !IgniteSample.GroundCandidate("Metadata/Chests/Box"), "Fire diagnostics filter");
        var dir = Path.Combine(root, "ignite");
        using var capture = new IgniteSample(dir);
        Check(!capture.Update(1, 100) && !Directory.Exists(dir), "Off by default");
        Check(Live.DiagnosticCount(new() { First = 65536, Last = 65568, End = 65568 }, 16, 2) == 2 &&
            Live.DiagnosticCount(new() { First = 65536, Last = 65568, End = 65568 }, 16, 1) < 0 &&
            Live.DiagnosticCount(new() { First = 65536, Last = 65551, End = 65568 }, 16, 2) < 0,
            "Reject truncated or oversized skill vectors");
        capture.Configure(new DiagnosticSettings { StatIds = [3157, 27467] }, 110);
        Check(capture.SelectPairs([300, 4, 3157, 0, 27467, 123])!.SequenceEqual(new[] { 3157, 0, 27467, 123 }) &&
            capture.SelectPairs(null) == null && DiagnosticSettings.Match("HeraldOfChayula", ["chayula"]),
            "Filter pairs without dropping measured zero or fabricating missing data");
        capture.Configure(new DiagnosticSettings(), 120);
        capture.Toggle();
        Check(capture.Update(1, 200), "Manual start");
        capture.Record(200, 1, default, (first, default));
        capture.Record(255, 1, default, (first, default));
        capture.Record(300, 1, default, (second, first));
        capture.Record(300, 2, default, (second, default));
        capture.Record(350, 2, default, (second, default),
            new Live.EffectSample("ok", 1, 1, [new("ignited", 3, 4, 3, 1, 0, 11)]));
        capture.RecordGround(350, 3, default, "Metadata/Effects/OilGrenade", (oil, default), true);
        var tables = new Live.FireTables();
        int[] pairs = [1787, 1, 300, 0, 26001, 98765];
        tables.Update(true, pairs, pairs);
        capture.RecordTables(350, 2, "monster", tables);
        tables.Update(true, pairs, pairs);
        Check(!tables.Changed, "Reuse unchanged numeric snapshots");
        capture.RecordTables(360, 2, "monster", tables);
        pairs[5]++;
        Check(tables.Dynamic[5] == 98765, "Retain values independently of scratch buffers");
        tables.Update(true, pairs, [1787, 1]);
        capture.RecordTables(370, 2, "monster", tables);
        tables.Update(false, [], []);
        capture.RecordTables(380, 2, "monster", tables);
        capture.Toggle();
        Check(!capture.Update(1, 400), "Manual stop");
        var rows = File.ReadAllLines(Directory.GetFiles(dir).Single());
        using var firstTable = JsonDocument.Parse(rows[6]);
        using var nextTable = JsonDocument.Parse(rows[7]);
        Check(firstTable.RootElement.GetProperty("same").GetBoolean() &&
            firstTable.RootElement.GetProperty("dynamicPairs")[5].GetInt32() == 98765 &&
            nextTable.RootElement.GetProperty("itemPairs").GetArrayLength() == 2 &&
            rows[8].Contains("\"Present\":false") && rows[9].Contains("manual"),
            "Replay deduplicated, divergent and missing stat tables");
        Check(rows.Length == 10 && rows[4].Contains("ignited") && rows[5].Contains("OilGrenade") &&
            rows[2].Contains("\"Combined\":400") &&
            rows[3].Contains("\"id\":2"), "Record transitions per monster without duplicate samples");
    }

    private static void CheckIcons(string root)
    {
        var dir = Path.Combine(root, "icons-test");
        var catalog = new IconLibrary.Catalog(dir);
        var original = catalog.Current;
        Check(original.Map.ContainsKey("Bomb") && original.Map.Values.All(icon =>
            icon.Paths.All(path => SvgPath.Parse(path).Count > 0)), "Built-in radar icons parse");
        catalog.Refresh();
        Check(ReferenceEquals(original, catalog.Current), "Idle icons reuse snapshot");
        var custom = Path.Combine(dir, "Custom.svg");
        var bomb = Path.Combine(dir, "Bomb.svg");
        const string triangle = "<svg viewBox='0 0 10 10'><path d='M0 0 L10 0 L5 10 Z'/></svg>";
        File.WriteAllText(custom, triangle);
        File.WriteAllText(bomb, triangle);
        catalog.Refresh();
        Check(catalog.Current.Map["custom"].VbW == 10 && catalog.Current.Map["bomb"].VbW == 10,
            "New icons and overrides are live");
        File.WriteAllText(custom, "<svg><path d='M0 0 L3 5 Z 9'/></svg>");
        catalog.Refresh();
        Check(catalog.Current.Map["custom"].VbW == 10, "Broken path keeps last icon");
        File.WriteAllText(custom, triangle.Replace("10", "200"));
        catalog.Refresh();
        Check(catalog.Current.Map["custom"].VbW == 200, "Replacement refreshes geometry");
        File.Delete(custom);
        File.Delete(bomb);
        catalog.Refresh();
        Check(!catalog.Current.Map.ContainsKey("custom") && catalog.Current.Map["Bomb"].VbW == 32,
            "Removing icons restores built-ins");
    }

    private static void CheckScores()
    {
        var plan=ScorePlan.Load<ScorePlan>("stone-score.json");
        var tab=ScorePlan.Load<ScorePlan>("tablets.json");
        plan.Validate(); tab.Validate();
        var poison=new Live.ItemModInfo("MapMonsterPoisoning1",[17,10,7],[]);
        var fire=new Live.ItemModInfo("MapMonsterDamageAsFire1",[8,15,16],[]);
        var item=new Live.ItemDetails(1,Live.Rarity.Rare,true,"Maps","Test",0,[poison,fire,
            fire with {Kind=Live.AffixKind.Implicit},fire with {Kind=Live.AffixKind.Enchant}]);
        var p=new WaystoneProfile("免中毒流血","","",""){ Rules="怪群大小=1\n怪物效能=1\n物品稀有度=0\n怪物稀有度=0\n換界石掉落機率=0\n詞綴 中毒=4\n顏色 0=#CCCCCC" };
        StoneScore.Parse(p.Rules,out var legacy);
        var v=ItemScores.Rate(item,plan,p,legacy);
        Check(v.Count==2 && v.Prefixes+v.Suffixes==2 && v.Score==59 && v.Preference==4,"compound, implicit and legacy");
        Check(ItemScores.Rate(item with {Identified=false},plan).Badge=="?" &&
            ItemScores.Rate(item with {Mods=[fire with {Values=[1]}]},plan).Badge=="?" &&
            ItemScores.Rate(item with {Mods=[new("missing",[],[])]},plan).Badge=="?","incomplete or unknown data");
        var liveFour=item with {Corrupted=true,Mods=[
            new("MapMonsterAccuracy3",[35,10,7],[]),new("MapMonsterCritIncrease3",[231,24,15,9],[]),
            new("MapMonsterDamageAsFire3",[19,15,16],[]),new("MapMonsterArmourBreak3",[27,10,19],[])]};
        var personal=p with {Rules="怪群大小=1.45\n怪物效能=1\n物品稀有度=0.95\n怪物稀有度=0.72\n換界石掉落機率=0\n詞綴 中毒=4\n詞綴 流血=4\n顏色 0=#C9D1DD"};
        StoneScore.Parse(personal.Rules,out var bd);
        Check(ItemScores.Rate(liveFour,plan,personal,bd) is {Count:4,Score:53,Color:"#C9D1DD"} &&
            ItemScores.Rate(liveFour with {Corrupted=false},plan,personal,bd) is {Count:4,Score:53,Color:"#D594FF"},"Live 4 affixes, 5 lines, finished bands");
        var sample=item with {Metadata="Metadata/Items/TowerAugment/BreachAugment",Mods=[new("TowerPackSizeIncrease1",[7],[])]};
        Check(Live.IsTablet(sample.Metadata) && ItemScores.Rate(sample,tab).Score==20,"tablet roll");
        var four=item with {Corrupted=false,Mods=[fire,fire,fire,poison]};
        var six=item with {Mods=[fire,fire,fire,poison,poison,poison]};
        plan.Weights["mod:MapMonsterPoisoning1"]=55;
        Check(ItemScores.Rate(four,plan).Color=="#FFD454" && ItemScores.Rate(six,plan).Color=="#C9D1DD","count color and single mod bonus");
        Step[] steps=[new(new(){{"effect",new(30)}},10),new(new(){{"effect",new(40,50)},{"pack",new(7)}},70)];
        var bonus=new Bonus("combo",steps);
        var custom=new ScorePlan {Rules=[bonus],Weights=plan.Weights,Corrupted=new(){Name="locked",Rules=[bonus with {Cumulative=true}]}};
        custom.Validate();
        Check(ItemScores.Rate(four,custom).Score==125 && ItemScores.Rate(four with {Corrupted=true},custom) is {Score:135,Stage:"locked"},"thresholds and corruption");
        try { new ScorePlan{Rules=[bonus,bonus]}.Validate(); throw new Exception("Duplicate rule accepted"); }
        catch(InvalidDataException) {}
    }

    private static void CheckLiveConfig(string root)
    {
        var dir = Path.Combine(root, "sections");
        var archive = Path.Combine(root, "archive");
        var s = new RadarSettings { OffX = 45, HotkeyLayoutVersion = 1 };
        var rules = new DisplayRules(Path.Combine(root, "rules.json"));
        rules.Replace(DisplayRules.BuildDefault(s.Styles, true, []));
        void Reject(Action run)
        {
            try { run(); }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or InvalidOperationException) { return; }
            throw new Exception("Bad live config accepted");
        }
        using (var live = new LiveConfig(s, rules, dir, watch: false, archive: archive))
        {
            foreach (string file in LiveSections.Names)
            {
                var current = live.Editor(file);
                Check(current.Error == null && current.Text.Length > 0, "Generated " + file + " " + current.Error);
                live.Editor(file, "validate", current.Revision, current.Text);
            }
            Reject(() => live.Editor("../settings"));
            var diag = live.Editor("diagnostics");
            Reject(() => live.Editor("diagnostics", "save", diag.Revision, """{"intervalMs":1}"""));
            Reject(() => live.Editor("diagnostics", "save", diag.Revision, """{"effectNames":[null]}"""));
            Reject(() => live.Editor("diagnostics", "save", diag.Revision, """{"address":123}"""));
            Check(s.Diagnostics.IntervalMs == 25, "Invalid diagnostics do not apply");
            live.Editor("diagnostics", "save", diag.Revision, """{"intervalMs":150,"statIds":[27467]}""");
            Check(s.Diagnostics.IntervalMs == 150 && s.Diagnostics.StatIds.Single() == 27467,
                "Hot apply diagnostics from the dashboard");
            using (var api = new ApiServer(() => RadarState.Empty, s, () => [], _ => { }, () => { },
                new HiddenEntities(Path.Combine(root, "hide.json")), rules, new LandmarkStore(Path.Combine(root, "landmarks.json")),
                () => [], () => []) { Config = live })
            {
                api.Start();
                using var client = new HttpClient { BaseAddress = new Uri(api.DashboardUrl!), Timeout = TimeSpan.FromSeconds(6) };
                using var icons = JsonDocument.Parse(client.GetStringAsync("/api/icons?since=-1").GetAwaiter().GetResult());
                var version = icons.RootElement.GetProperty("version").GetInt64();
                Check(icons.RootElement.GetProperty("icons").GetArrayLength() > 0 &&
                    client.GetStringAsync("/api/icons?since=" + version).GetAwaiter().GetResult() == "null", "Icon changes API");
                var page = client.GetStringAsync("/").GetAwaiter().GetResult();
                Check(page.Contains("cfgFile") && page.Contains("配置編輯") && page.Contains("保险箱、宝箱"), "Editor served in dashboard");
                JsonElement Post(object arg)
                {
                    using var data = new StringContent(JsonSerializer.Serialize(arg), System.Text.Encoding.UTF8, "application/json");
                    using var reply = client.PostAsync("api/live-config", data).GetAwaiter().GetResult();
                    var result = JsonSerializer.Deserialize<JsonElement>(reply.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                    Check(reply.IsSuccessStatusCode, "Editor HTTP failure " + result);
                    return result;
                }
                client.DefaultRequestHeaders.Add("X-Radar-Editor", "1");
                var view = Post(new { file = "display", action = "read" });
                var revision = view.GetProperty("revision").GetInt64();
                var text = view.GetProperty("text").GetString()!.Replace("\"mapFontSize\": 12", "\"mapFontSize\": 16");
                var preview = Post(new { file = "display", action = "preview", text });
                Check(s.MapFontSize == 12 && preview.GetProperty("display").GetProperty("mapFontSize").GetSingle() == 16
                    && preview.GetProperty("pins").GetArrayLength() == 17
                    && preview.GetProperty("pins")[5].GetProperty("used").GetBoolean() && page.Contains("const mapPreview="),
                    "Preview renders the draft without applying it");
                Post(new { file = "display", action = "save", revision, text });
                Check(s.MapFontSize == 16 && File.ReadAllText(Path.Combine(dir, "display.json")) == text, "Editor HTTP save applied");
            }
            var display = live.Editor("display");
            var update = display.Text.Replace("\"offX\": 45", "\"offX\": 56");
            live.Editor("display", "validate", display.Revision, update);
            Check(s.OffX == 45, "Validation has no side effects");
            var saved = live.Editor("display", "save", display.Revision, update);
            Check(s.OffX == 56 && saved.Backup && RadarSettings.Load().OffX == 56, "Save and apply");
            Reject(() => live.Editor("display", "save", display.Revision, display.Text));
            live.Editor("display", "restore", saved.Revision);
            Check(s.OffX == 45, "Restore last good");
            var path = Path.Combine(dir, "display.json");
            File.WriteAllText(path, "{");
            live.Poll();
            Check(live.Editor("display").Error != null && s.OffX == 45 && File.ReadAllText(path) == "{", "Keep invalid draft");
            File.WriteAllText(path, update);
            live.Poll();
            Check(s.OffX == 56 && live.Editor("display").Error == null, "Recover after external edit");
            s.OffX = 72;
            s.Save();
            live.Poll();
            Check(File.ReadAllText(path).Contains("\"offX\": 72"), "Mirror native changes");
            var keys = live.Editor("hotkeys");
            Reject(() => live.Editor("hotkeys", "save", keys.Revision, keys.Text.Replace("113,", "114,")));
            Check(s.RadarToggleKey == 113, "Conflicting hotkey rejected");
            live.Editor("hotkeys", "save", keys.Revision, keys.Text.Replace("113,", "118,"));
            Check(s.RadarToggleKey == 118, "Hotkey updated");
            var terrain = live.Editor("terrain");
            Reject(() => live.Editor("terrain", "save", terrain.Revision, terrain.Text.Replace("#3CDCFF", "#XYZ")));
            live.Editor("terrain", "save", terrain.Revision, terrain.Text.Replace("1000", "1500"));
            Check(s.Terrain.RainbowStepMs == 1500, "Rainbow timing");
            var pins = live.Editor("markers");
            live.Editor("markers", "save", pins.Revision, pins.Text.Replace("#FFD54A", "#ABCDEF").Replace("#40FFFF", "#112233"));
            Check(s.Markers.MapEntry is { Radius: 5, Text: "", Color: "#112233" }, "Map entry live style");
            Check(s.Markers.SummoningCircle.ActiveColor == "#ABCDEF", "Pin theme changed");
            var stones = live.Editor("waystones");
            live.Editor("waystones", "save", stones.Revision, stones.Text.Replace("0.714", "0.625"));
            Check(s.Waystones.Selected.Rules.Contains("0.625"), "Change yield weights");
        }
        var restored = new RadarSettings();
        using var next = new LiveConfig(restored, rules, Path.Combine(root, "upgrade"), false, archive, true);
        Check(restored.OffX == 72 && restored.RadarToggleKey == 118 && restored.Terrain.RainbowStepMs == 1500 &&
            restored.Markers.SummoningCircle.ActiveColor == "#ABCDEF" && restored.Waystones.Selected.Rules.Contains("0.625"),
            "Fresh upgrade imports display profiles");
        using var upgraded = JsonDocument.Parse(next.Editor("diagnostics").Text);
        Check(upgraded.RootElement.GetProperty("showFireEstimate").GetBoolean() &&
            upgraded.RootElement.GetProperty("fireHoldSeconds").GetInt32() == 12 &&
            restored.Diagnostics.IntervalMs == 150 && restored.Diagnostics.StatIds.Single() == 27467,
            "Old diagnostic profiles keep overrides and expose new fire defaults");
    }

    private static void CheckPins()
    {
        var memory = new CheckpointMemory();
        var dot = new Live.EntityDot(7, 0, new Vector2(20, 30), default, Live.EntityCategory.Object,
            "Metadata/MiscellaneousObjects/Checkpoints/Checkpoint_Endgame", 0, 0, true, 0, Live.Rarity.Normal, false);
        Check(memory.Update(1, 1, [dot]).Length == 0, "Do not recolor inactive checkpoints");
        var done = dot with { IconComplete = true };
        var remembered = new EncounterMemory();
        var matcher = new DisplayRules(new List<DisplayRule> { new() { Name = "Ritual Used",
            Match = ["/Ritual/RitualRuneObject", "/Ritual/RitualRuneInteractable"], Encounter = "Complete" } });
        var altar = dot with { Metadata = "Metadata/Terrain/Leagues/Ritual/RitualRuneObject" };
        var usedAltar = done with { Id = 8, Metadata = "Metadata/Terrain/Leagues/Ritual/RitualRuneInteractable" };
        var distant = altar with { Id = 9, Grid = new Vector2(749,1573) };
        Check(remembered.Update(1,1,[usedAltar,altar,distant],matcher) is { Count: 2 } both &&
            both.Count(x => x.IconComplete) == 1 &&
            remembered.Update(1,1,[altar],matcher)!.Single().IconComplete &&
            remembered.Update(1,1,[],matcher)!.Single().IconComplete &&
            !remembered.Update(1,2,[altar],matcher)!.Single().IconComplete, "Ritual position persists only on the same map");
        Check(POE2Radar.Core.Game.RadarPoint.CollapsedBreach("encounter_state", 4) &&
            !POE2Radar.Core.Game.RadarPoint.CollapsedBreach("encounter_state", 3) &&
            !POE2Radar.Core.Game.RadarPoint.CollapsedBreach("other", 4), "Only the observed collapsed Brequel state counts");
        Check(POE2Radar.Core.Game.RadarPoint.Breach("Metadata/MiscellaneousObjects/Brequel/BrequelInitiator"),
            "Live Brequel entrance matches Breach preview");
        var pins = memory.Update(1, 1, [done, done with { Id = 42 }, done with { Metadata = "Metadata/Shrines/Shrine" }]);
        Check(pins.Length == 1 && memory.Update(1, 1, []).Length == 1 &&
            CheckpointMemory.Contains(pins, dot.Grid) && memory.Update(1, 2, []).Length == 0, "Keep only same-area completed checkpoints");
        var shrines = new ShrineMemory();
        var regen = dot with { Metadata = "Metadata/Shrines/Shrine", ShrineId = "RegenerationShrine" };
        var gold = regen with { ShrineId = "GoldShrine", Id = 92 };
        var style = new ShrineStyle();
        Check(style.Valid() && style.Effects.Count == 29 && style.Resolve("GoldShrine").Text == "金币" &&
            style.Resolve("FireShrine").Text == "火伤" && style.Resolve("RegenerationShrine").Text == "回复" &&
            style.Resolve("NoEquipmentShrine").Text == "转化" && style.Resolve(null).Text == "神殿", "Shrine labels");
        Check(shrines.Update(1,2,[regen,gold]).Single().Second == "GoldShrine" &&
            shrines.Update(1,2,[]).Single().Entity.ShrineId == "RegenerationShrine" &&
            shrines.Update(1,2,[regen with { IconComplete = true },gold]).Single().Entity.IconComplete &&
            shrines.Update(1,3,[]).Length == 0, "Shrines persist, combine, consume and reset");
        var floor = new Live.BossFloor(2,[false,true,false,false]);
        Check(floor.Contains(23,0) && floor.Contains(45,22) && !floor.Contains(22,0) &&
            !floor.Contains(46,0) && !floor.Contains(23,23) && !floor.Contains(-1,0), "Boss floor tile edges");
        var bm = new BossRoomMemory();
        var ts = new TerrainSettings();
        var outside = Vector2.Zero;
        var corpse = dot with { Category = Live.EntityCategory.Monster, Rarity = Live.Rarity.Unique,
            HpCur = 0, HpMax = 4828732, Mods = ["MonsterMapBossT2"] };
        Check(bm.Update(1,1,floor,outside,[corpse with { Mods = [] }],ts) == floor &&
            bm.Update(1,1,floor,new Vector2(25,10),[],ts) == null &&
            bm.Update(1,1,floor,outside,[],ts) == null &&
            bm.Update(1,2,floor,outside,[corpse with { HpCur = 100 }],ts) == floor &&
            bm.Update(1,2,floor,outside,[corpse],ts) == null &&
            bm.Update(1,2,floor,outside,[],ts) == null, "Boss room hides on entry or confirmed death");
        ts.BossRoomHideAfterKill = false;
        Check(bm.Update(1,2,floor,outside,[],ts) == floor, "Live boss setting");
        CheckCircles();
        var badge = new ItemSlotHighlight(1, 2, 10, 10, 40, 40, "25", "#67C8FF", CornerOnly: true);
        Check(badge.VisibleOn(true) && badge.VisibleOn(false) && !(badge with { CornerOnly = false }).VisibleOn(true),
            "Keep waystone scores over atlas without ordinary equipment highlights");
        var cyan = new Vortice.Mathematics.Color4(0f, .8f, 1f, 1f);
        var activated = OverlayRenderer.CheckpointInk(cyan, cyan);
        Check(!activated.Equals(cyan) && !OverlayRenderer.CheckpointInk(activated, cyan).Equals(activated),
            "Contrast the current outline and inactive color");
        Check(POE2Radar.Core.Game.RadarPoint.Breach("Metadata/MiscellaneousObjects/Breach/UnstableBreach") &&
            !POE2Radar.Core.Game.RadarPoint.Breach("Metadata/Monsters/LeagueBreach/Monster") &&
            !POE2Radar.Core.Game.RadarPoint.Breach("Metadata/MiscellaneousObjects/StashSkins/BreachStashAdditive"),
            "Breach marker excludes monsters and decorations");
    }

    private static void CheckWaystones()
    {
        var settings = new RadarSettings();
        var cfg = settings.Waystones;
        Check(cfg.Valid() && cfg.Profiles.Length == 4, "Four editable profiles");
        Check(WaystoneCheck.AcceptOwner(0, 0, 123) && WaystoneCheck.AcceptOwner(1, 123, 123) &&
              !WaystoneCheck.AcceptOwner(1, 0, 123) && !WaystoneCheck.AcceptOwner(1, 456, 123),
              "Allow ownerless game copies, reject foreign and unresolved windows");
        const string liveStone = """
            物品種類: 換界石
            稀有度: 稀有
            神逐秩序
            換界石（階級 15）
            --------
            怪物等級: 79
            可用的復活數: 3 (augmented)
            ■ 物品稀有度: +14% (augmented)
            ■ 怪群大小: +8% (augmented)
            ■ 怪物效能: +13% (augmented)
            換界石掉落機率: +40% (augmented)
            --------
            物品等級: 79
            --------
            { 前綴 "穿孔的"(階層：1) }
            ■ 怪物有17(15-20)%機率在擊中時引起流血
            { 後綴 "減慢之"(階層：1) }
            ■■ 玩家正在持續被時空鎖鏈詛咒 — 無法變動的值
            { 後綴 "稜鏡之"(階層：1) }
            ■ +31(30-34)%怪物元素抗性
            --------
            可用於地圖裝置以進入地圖。每個換界石只能被使用一次。
            """;
        Check(WaystoneCheck.Analyze(liveStone, cfg.Profiles[0]) is
              { Unknown: false, Prefer: ["怪群大小"] } stone && stone.Title.StartsWith("T15"),
              "Live Traditional Chinese advanced copy");
        Check(WaystoneCheck.Analyze(liveStone, new("test", "怪物元素抗性", "引起流血\n時空鎖鏈", "")) is
              { Block.Length: 1, Warn.Length: 2 }, "Advanced modifier lines");
        Check(cfg.Batch && Live.IsWaystone("Metadata/Items/Maps/Test", "換界石（階級 15）") &&
              !Live.IsWaystone("Metadata/Items/Rings/Test", "Opal Ring"), "Recognize only waystones");
        Check(POE2Radar.Core.Game.UiItemPanelClassifier.Classify(["背包"], 1300, 900, 900, 300, 15,
              2560, 1920, true) == POE2Radar.Core.Game.UiItemPanelKind.Inventory, "Traditional Chinese backpack");
        var backpack = new Live.ItemDetails(1, Live.Rarity.Rare, true, "Metadata/Items/Maps/Test", "換界石", 0,
            [new("MapMonsterBleeding1", [17], []), new("MapPlayerTemporalChains1", [1], []),
             new("MapMonsterElementalResistances1", [31], [])]);
        Check(WaystoneCheck.BatchMark(backpack, cfg.Profiles[0]).Badge == "+" &&
              WaystoneCheck.BatchMark(backpack, new("test", "怪物元素抗性", "流血", "怪群大小")).Badge == "X" &&
              WaystoneCheck.BatchMark(backpack, new("test", "", "時空鎖鏈", "怪群大小")).Badge == "!" &&
              WaystoneCheck.BatchMark(backpack with { Mods = [] }, cfg.Profiles[0]).Badge == "?",
              "Batch uses secondary rewards, respects priority and flags missing data");
        var profile = cfg.Profiles[2] with { Prefer = "怪群大小\n物品稀有度", Warn = "更多怪物生命" };
        const string sample = "物品種類: 換界石\r\n稀有度: 稀有\r\n測試\r\n換界石（階級 15）\r\n--------\r\n" +
            "怪群大小: +21%\n--------\n{ 前綴 \"強韌的\" }\n21(20-25)%更多怪物生命\n怪物造成等同於傷害19%的額外閃電傷害";
        var result = WaystoneCheck.Analyze(sample, profile);
        Check(result is { Unknown: false, Block.Length: 1, Warn.Length: 1, Prefer.Length: 1 } &&
              result.Title.StartsWith("T15"), "Traditional Chinese waystone and mixed risk");
        Check(WaystoneCheck.Analyze(sample + "\n未鑑定", profile)?.Unknown == true &&
              WaystoneCheck.Analyze("物品種類: 戒指\n稀有度: 稀有\n換界石掉落機率", profile) == null,
              "Never rate unidentified maps or unrelated clipboard text");
        var english = new WaystoneProfile("Custom", "attack speed\nAttack Speed", "", "pack size");
        Check(WaystoneCheck.Analyze("Item Class: Waystones\nWaystone (Tier 5)\n--------\nMonster Pack Size: +20%\n15% increased Monster Attack Speed",
              english) is { Block.Length: 1, Prefer.Length: 1 }, "English deduplication");
        Check(WaystoneCheck.Analyze("物品类别: 引路石\n稀有度: 魔法\n引路石（等阶 9）\n--------\n怪物攻击速度提高",
              new("中文","攻击速度","","")) is { Block.Length: 1 }, "Simplified Chinese");
        const string scoring = """
            怪群大小=1
            怪物效能=0.5
            物品稀有度=0.45
            怪物稀有度=0.4
            換界石掉落機率=0.03
            詞綴 異常狀態門檻=-5
            詞綴 時空鎖鏈=-2
            顏色 0=#CBD5E1
            顏色 20=#67C8FF
            顏色 30=#56E69B
            顏色 40=#D594FF
            顏色 50=#FFD454
            """;
        profile = profile with { Rules = scoring };
        Check(StoneScore.Parse(scoring, out var rules) == null && rules != null, "Parse text scoring");
        var rolled = backpack with { Mods = [new("MapMonsterBleeding1", [17, 15, 13], []),
            new("MapPlayerTemporalChains1", [1, 15, 8], []), new("MapMonsterElementalResistances1", [31, 10, 14], [])] };
        Check(WaystoneCheck.Analyze(liveStone, profile)?.Score is ("20", "#67C8FF") &&
              WaystoneCheck.BatchMark(rolled, profile, rules) == ("20", "#67C8FF"), "Copy and panel score agree");
        Check(WaystoneCheck.BatchMark(backpack, profile, rules).Badge == "?" &&
              WaystoneCheck.BatchMark(rolled with { Identified = false }, profile, rules).Badge == "?",
              "Missing rolls are unknown, never zero");
        Check(rules!.Rate([45, 0, 0, 0, 0], ["時空鎖鏈", "時空鎖鏈"]) == ("43", "#D594FF") &&
              rules.Rate([0, 1, 0, 0, 0], []) == ("1", "#CBD5E1"), "One adjustment per term and round half up");
        Check(StoneScore.Parse(scoring + "\n怪群大小=2", out _) != null &&
              StoneScore.Parse(scoring.Replace("#67C8FF", "bad"), out _) != null &&
              StoneScore.Parse("怪群大小=1", out _) != null, "Reject duplicates, malformed colors and missing weights");
        Check(cfg.YieldOnly && StoneScore.Parse(cfg.Selected.Rules, out _) == null, "Yield only by default");
        StoneScore.Parse(cfg.Selected.Rules, out var yieldRules);
        Check(yieldRules!.Adjust.Count == 0 && WaystoneCheck.BatchMark(rolled, cfg.Selected, yieldRules).Badge == "20"
            && WaystoneCheck.Analyze(liveStone, cfg.Selected) is { YieldOnly: true, Score: ("20", _) },
            "No curse penalty and no waystone sustain bonus");
        Check(Live.IsWaystone("Metadata/Items/Maps/MapKeyTier15", null) &&
              !Live.IsWaystone("Metadata/Items/Maps/MapKeyTierBonus", null), "T15 even without a localized base name");
        Check(WaystoneCheck.BatchMark(rolled, cfg.Selected, yieldRules) == ("20", "#67C8FF") &&
            yieldRules.Rate([0, 0, 0, 0, 40], []) == ("0", "#C9D1DD") &&
            yieldRules.Rate([0, 55, 0, 0, 40], []) == ("39", "#67C8FF") &&
            WaystoneCheck.BatchMark(backpack, cfg.Selected, yieldRules).Badge == "?" &&
            yieldRules.Rate([0, 56, 0, 0, 120], ["異常狀態門檻"]) == ("40", "#56E69B"), "All yield score bands and unknown data");
        cfg.YieldOnly = false;
        Check(cfg.Selected == cfg.Profiles[0], "Custom scores still available");
        cfg.Active = 2;
        cfg.Profiles[2] = profile;
        settings.Save();
        var reload = RadarSettings.Load().Waystones;
        Check(reload.Active == 2 && reload.Profiles[2] == profile, "Saved waystone profile and selection");
        cfg.Active = 99;
        Check(!cfg.Valid(), "Invalid profile selection rejected");
    }

    private static void CheckOutlineFreeze()
    {
        const int multiply = 0x6A, divide = 0x6F;
        var s = new RadarSettings { RadarMapVisible = true };
        s.Terrain.OutlinePreset = 3;
        var pad = new RadarAdjustments();
        long Poll(long now, int key = 0, bool focused = true)
        {
            pad.Poll(s, focused, k => k == key, now);
            return pad.OutlineTimeMs;
        }

        Check(RadarAdjustments.Reserved(divide) && !RadarHotkeys.TryAssign(s, "quitKey", divide), "Reserve NumPad /");
        Poll(0);
        Check(Poll(900) == 900 && Poll(1010, divide) == 900 && Poll(3000, divide) == 900 &&
              Poll(3050) == 900 && !pad.Flush(), "Freeze the last displayed blend without repeats or writes");
        s.Save();
        var reload = RadarSettings.Load();
        var restarted = new RadarAdjustments();
        reload.RadarMapVisible = true;
        restarted.Poll(reload, true, _ => false, 100);
        restarted.Poll(reload, true, _ => false, 200);
        Check(reload.Terrain.RainbowOutline && restarted.OutlineTimeMs == 100, "Restart resumes animation");
        Check(Poll(3200, divide) == 900 && Poll(3250) == 950, "Resume from the exact held blend");
        Poll(3300, divide, false);
        Check(Poll(3350, divide) == 1000, "No freeze on Alt-Tab");
        Poll(3400);
        Poll(3450, divide);
        Check(Poll(4000) == 1050, "Freeze a stable color");
        Poll(4010, multiply);
        Check(!s.Terrain.RainbowOutline && Poll(4020, divide) == 0, "Divide does nothing on fixed colors");
        for (int i = 0; i < 3; i++) { Poll(4100 + i * 50, multiply); Poll(4110 + i * 50); }
        Check(s.Terrain.RainbowOutline && Poll(5100) == 900, "Returning with multiply always animates");
    }

    private static void CheckDecay()
    {
        Check(typeof(RadarSettings).Assembly.GetType("POE2Radar.Overlay.Input.SendInputNative") == null,
            "No flask input helper in the overlay binary");
        Check(new RadarSettings().ShowDecay, "Highest Decay enabled by default");
        Check(Live.FindDecay([100, 27467, 27467, 12345]) == 12345 && Live.FindDecay([100, 27467]) == 0,
            "Read the stat value, never confuse an unrelated value for its key");
        Check(Live.FindDecay([]) == null && Live.FindDecay([27467]) == null &&
            Live.FindDecay([27467, -10]) == null, "Invalid Decay is unavailable");

        float[] matrix = [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1];
        var mob = new Live.EntityDot(7, 0, default, default, Live.EntityCategory.Monster, "test", 10, 100,
            false, 0, Live.Rarity.Normal, false) { CurrentDecay = 260 };
        var top = mob with { Id = 4, CurrentDecay = 1370, World = new WorldPoint { X = .5f } };
        var hidden = mob with { CurrentDecay = 9000 };
        var result = OverlayRenderer.HighestDecay([mob, top, hidden with { HpCur = 0 },
            hidden with { Reaction = 1 }, hidden with { Category = Live.EntityCategory.Player },
            hidden with { World = new WorldPoint { X = 2 } }, hidden with { World = new WorldPoint { Y = float.NaN } }],
            matrix, 100, 100);
        Check(result.Amount == 1370 && result.Pixel == new Vector2(75, 50), "Highest visible hostile, not sum");
        var tie = top with { Id = 3, World = default };
        Check(OverlayRenderer.HighestDecay([tie, top], matrix, 100, 100) ==
              OverlayRenderer.HighestDecay([top, tie], matrix, 100, 100), "Stable tie");
        Check(OverlayRenderer.HighestDecay([mob, top with { HpCur = 0 }], matrix, 100, 100).Amount == 260 &&
              OverlayRenderer.HighestDecay([mob with { CurrentDecay = null }], matrix, 100, 100).Amount == 0 &&
              OverlayRenderer.HighestDecay([top], null, 100, 100).Amount == 0, "Never retain a stale maximum");
    }

    private static void CheckSessionLoop()
    {
        var sessions = new Queue<SessionResult>(new[] { SessionResult.Unavailable,
            SessionResult.Disconnected, SessionResult.Disconnected, SessionResult.Quit });
        var waits = new List<int>();
        Check(SessionLoop.Run(false, ms => { if (ms > 0) waits.Add(ms); return true; },
              () => sessions.Dequeue()) == 0 && sessions.Count == 0 &&
              waits.SequenceEqual(new[] { 2000, 2000, 2000 }), "Wait, reconnect twice and stop on manual quit");
        int attempts = 0;
        SessionLoop.Run(false, ms => ms == 0, () => { attempts++; return SessionResult.Unavailable; });
        Check(attempts == 1, "Cancel during standby");
        Check(SessionLoop.Run(true, ms => ms == 0, () => SessionResult.Unavailable) == 1,
              "Explicit PID must not fall back to another client");

        // Use a waiting child process to verify the Windows handle survives exit detection.
        using var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/d /q /k echo READY")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true })!;
        try
        {
            // Process.Start can return before Windows has initialized the child module list.
            Check(child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult() == "READY",
                "Test child initialized");
            using var handle = POE2Radar.Core.ProcessHandle.AttachToProcess(child.Id);
            Check(!handle.HasExited, "Live client");
            child.StandardInput.Close();
            Check(child.WaitForExit(5000) && handle.HasExited, "Exit on the original handle");
        }
        finally { child.StandardInput.Close(); }
    }

    private static void CheckPositionRecovery()
    {
        int lookups = 0;
        nint address = 0;
        var points = new Dictionary<nint, WorldPoint>();
        var cache = new POE2Radar.Core.Game.PlayerPositionCache(
            _ => { lookups++; return address; }, a => points.TryGetValue(a, out var p) ? p : null);
        WorldPoint? Read(long now) => cache.Read(1, 2, 3, now);
        Check(Read(0) == null && Read(99) == null && lookups == 1, "Rate limit unresolved player");
        address = 10;
        points[10] = new WorldPoint { X = 23, Y = 1 };
        Check(Read(100)?.X == 23 && lookups == 2, "Retry after missing component");
        points[10] = new WorldPoint { Y = 8 };
        Check(Read(101)?.Y == 8 && lookups == 2, "Read live position including one zero axis");
        points[10] = default;
        address = 11;
        points[11] = new WorldPoint { X = 52, Y = 10 };
        Check(Read(102)?.X == 52 && lookups == 3, "Recover from cached origin immediately");
        points[11] = new WorldPoint { X = float.NaN };
        Check(Read(103) == null, "Reject non-finite coordinates");
        points[11] = new WorldPoint { X = 2 };
        Check(cache.Read(1, 4, 3, 104)?.X == 2, "Area sequence change cancels retry delay");
        address = 10;
        Check(cache.Read(2, 4, 3, 105) == null, "Area address changed and origin rejected");
        address = 11;
        Check(cache.Read(2, 4, 5, 106)?.X == 2, "New character gets a fresh lookup");
        points.Clear();
        Check(cache.Read(2, 4, 5, 107) == null, "Unreadable component cannot yield stale coordinates");
    }

    public static void Run()
    {
        CheckAtlasLabels();
        RunRemainingChecks();
    }

    public static void CheckCircles()
    {
        var pins = new SummoningCircleMemory();
        var active = new Live.EntityDot(334, 7, new Vector2(310.5f,448.5f), default, Live.EntityCategory.Object,
            "Metadata/Terrain/Gallows/Leagues/StoneCircle/Objects/RuneRock_Controller", 0, 0, true, 0,
            Live.Rarity.Normal, false, true, MinimapIconId: "RuneMarkersActive");
        var unknown = active with { MinimapIconId = null };
        var inactive = active with { MinimapIconId = "RuneMarkersInactive" };
        Check(pins.Update(1,43,[unknown]).Length == 0, "No invented state");
        var ready = pins.Update(1,43,[active with { IconComplete = false },
            active with { Metadata = active.Metadata.Replace("_Controller", "Reactivator") },
            active with { Metadata = "Metadata/Terrain/Leagues/Ritual/RitualRuneInteractable" }]);
        Check(!ready.Single().IconComplete && !pins.Update(1,43,[active]).Single().IconComplete &&
            !pins.Update(1,43,[unknown]).Single().IconComplete, "Active despite generic completion");
        var used = pins.Update(1,43,[inactive]);
        Check(used.Single().IconComplete && pins.Update(1,43,[]).Single().IconComplete &&
            pins.Update(1,43,[unknown with { IconComplete = false }]).Single().IconComplete &&
            pins.Update(1,43,[inactive with { IconComplete = false }]).Single().IconComplete &&
            !pins.Update(1,43,[active with { Id = 44 }]).Single().IconComplete &&
            used.Single().IconComplete && !ready.Single().IconComplete && pins.Update(2,43,[]).Length == 0,
            "Inactive persists until reactivation or area change");
    }

    public static void CheckAtlasLabels()
    {
        Check(AtlasReader.IsCorruptionHint("Corruption") && !AtlasReader.IsCorruptionHint("Corrupted Mirage")
            && !AtlasReader.IsCorruptionHint("Corrupted Nexus"), "Corruption clues");
        var atlasNames = POE2Radar.Core.Game.AtlasMapData.Shared;
        Check(atlasNames.OverlayLabel("Sacred Reservoir") == "\u795e\u8056\u6c34\u6e90\u5730" &&
              atlasNames.OverlayLabel("The Iron Citadel") == "\u92fc\u9435\u57ce\u585e" &&
              atlasNames.OverlayLabel("Corrupted Nexus") == "\u8150\u5316\u8056\u57df" &&
              atlasNames.OverlayLabel("Immured Fury") == "\u7981\u932e\u4e4b\u6012" &&
              atlasNames.OverlayLabel("Unknown Map") == "Unknown Map", "Atlas zh-TW labels");
        foreach (var badge in new[] { "[CorruptedNexus|localized]", "[X|Corrupted Nexus]", "\u8150\u5316\u8056\u57df", "\u8150\u5316\u67a2\u7ebd", "corrupted_nexus" })
            Check(AtlasReader.ParseBadgeName(badge) == AtlasReader.NexusTag, badge);
        foreach (var badge in new[] { "Corruption", "Coalesced Corruption", "Cleansed", "Sacred Reservoir", "Nexus of Nightmare" })
            Check(AtlasReader.ParseBadgeName(badge) == badge, badge);
    }

    private static void RunRemainingChecks()
    {
        var directory = Directory.CreateTempSubdirectory("POE2Radar-");
        Environment.SetEnvironmentVariable("POE2RADAR_CONFIG_DIR", directory.FullName);
        try
        {
            Check(Path.GetDirectoryName(RadarSettings.FilePath) == directory.FullName, "Isolated test config");
            File.WriteAllText(RadarSettings.FilePath,
                """{"radarToggleKey":116,"addNearestKey":117,"clearPathsKey":118,"scaleMul":0.83,"offX":55,"autoFlaskEnabled":true}""");
            var loaded = RadarSettings.Load();
            Check(loaded.RadarToggleKey == 0x71 && loaded.ScaleMul == 0.83f && loaded.OffX == 55 &&
                  loaded.AutoFlaskEnabled, "Migrate without losing preferences");
            loaded.RadarToggleKey = 0x74;
            loaded.AddNearestKey = 0x75;
            loaded.ClearPathsKey = 0x76;
            var first = ApiServer.Bind(7777);
            using (first.Listener)
            {
                var second = ApiServer.Bind(first.Port);
                using (second.Listener)
                {
                    Check(second.Port != first.Port && second.Listener.IsListening, "Dashboard falls back on collision");
                    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                    var accept = second.Listener.GetContextAsync();
                    var response = client.GetStringAsync($"http://localhost:{second.Port}/");
                    var ctx = accept.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                    ctx.Response.Close("ok"u8.ToArray(), false);
                    Check(response.GetAwaiter().GetResult() == "ok", "Fallback dashboard can serve localhost");
                }
            }
            Check(!new HiddenEntities(Path.Combine(directory.FullName, "new-hidden.json"))
                .IsHidden("Metadata/MiscellaneousObjects/Abyss/AbyssCrack"), "Fresh install honors Abyss markers");
            CheckFireConsensus();
            CheckIgnite(directory.FullName);
            CheckIcons(directory.FullName);
            CheckScores();
            CheckLiveConfig(directory.FullName);
            CheckPins();
            CheckWaystones();
            CheckOutlineFreeze();
            CheckOutline(loaded);
            loaded.Save();
            Check(RadarSettings.Load().RadarToggleKey == 0x74, "Respect explicit legacy bindings after migration");
        }
        finally { directory.Delete(recursive: true); }

        CheckDecay();
        CheckSessionLoop();
        CheckPositionRecovery();
        TerrainOutlineChecks.Run();
        RadarLayerChecks.Run();
        var s = new RadarSettings();
        Check(!s.AutoFlaskEnabled && !s.RadarMapVisible, "Opt-in defaults");
        Check((s.RadarToggleKey, s.AddNearestKey, s.ClearPathsKey) == (0x71, 0x72, 0x73), "F2/F3/F4");
        Check(!RadarHotkeys.TryAssign(s, "quitKey", 0x65) &&
              !RadarHotkeys.TryAssign(s, "manaKey", 0x71) &&
              !RadarHotkeys.TryAssign(s, "clearPathsKey", 0x64) &&
              !RadarHotkeys.AvailableForExpedition(s, 0x72), "Cross-action conflicts");
        Check(RadarHotkeys.TryAssign(s, "quitKey", 0x7A) && s.QuitKey == 0x7A, "Live edit");

        static RadarSettings Old() => new() { RadarToggleKey = 0x74, AddNearestKey = 0x75, ClearPathsKey = 0x76 };
        var old = Old();
        Check(RadarHotkeys.Normalize(old) && (old.RadarToggleKey, old.AddNearestKey, old.ClearPathsKey) ==
              (0x71, 0x72, 0x73) && !RadarHotkeys.Normalize(old), "One-time layout migration");
        old = Old();
        old.Expedition.CalculateHotkey = "F3";
        RadarHotkeys.Normalize(old);
        Check(old.RadarToggleKey == 0x74 && old.Expedition.CalculateHotkey == "F3", "Preserve occupied keys");
        old = Old();
        old.AddNearestKey = 0x41;
        old.LifeKey = 0x41;
        RadarHotkeys.Normalize(old);
        Check(old.RadarToggleKey == 0x74 && old.AddNearestKey == 0x41 && old.LifeKey == 0x31, "Custom layout repair");

        var pad = new RadarAdjustments();
        bool Poll(long ms, int key, bool focused = true) => pad.Poll(s, focused, k => k == key, ms);
        Poll(0, 0x68); Poll(349, 0x68);
        Check(s.OffY == -20, "Immediate movement and initial delay");
        Poll(350, 0x68); Poll(449, 0x68); Poll(450, 0x68);
        Check(s.OffY == -60, "Repeat every 100 ms");
        Poll(500, 0x68, false);
        Check(!Poll(749, 0x68) && Poll(750, 0x68) && !Poll(800, 0x68) && s.OffY == -60, "Alt-Tab and one deferred save");
        Poll(810, 0); Poll(820, 0x66); Poll(830, 0x67);
        Check(pad.Flush() && !pad.Flush(), "Shutdown flush");
        var radar = RadarProjection.From(s, 1920, 1354);
        Check(radar.Center == new Vector2(980, 617) && radar.Scale == 0.5f && radar.Opacity == 0.95f, "Independent projection");
        s.ScaleMul = 0.05f;
        Poll(850, 0x61);
        Check(s.ScaleMul == 0.05f, "Zoom limit");
        var current = new Version(0, 20, 2, 13);
        Check(UpstreamReleaseChecker.Parse("v0.20.13", current)?.IsNewer == true &&
              UpstreamReleaseChecker.Parse("v0.20.2", current)?.IsNewer == false &&
              UpstreamReleaseChecker.Parse("v0.20.2.14", current) == null, "Upstream version ordering");
        using var dict = JsonDocument.Parse(DashboardLocalization.TraditionalChineseJson);
        Check(dict.RootElement.GetProperty("Map Calibration").GetString() == "雷達地圖校準" &&
              DashboardHtml.Page.Contains("function makeTranslator"), "Embedded zh-TW resources");
        Check(dict.RootElement.GetProperty("Trial of the Sekhemas").GetString() == "絲克瑪試煉" &&
              DashboardHtml.Page.Contains("data-set=\"sekhemasProfile\"") &&
              DashboardHtml.Page.Contains("data-set=\"radarCurrentLayerOnly\""), "Trial and layer controls coexist");
        Console.WriteLine("Fork regression checks passed.");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
