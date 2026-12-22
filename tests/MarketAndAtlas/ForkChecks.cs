using System.Numerics;
using System.Text.Json;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Web;

internal static class ForkChecks
{
    public static void Run()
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
            loaded.Save();
            Check(RadarSettings.Load().RadarToggleKey == 0x74, "Respect explicit legacy bindings after migration");
        }
        finally { directory.Delete(recursive: true); }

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
