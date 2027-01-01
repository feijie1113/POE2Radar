namespace POE2Radar.Core.Game;

// Only map objects, never the league's monsters, player skills, stash skins or loot.
public static class RadarPoint
{
    public static bool SummoningCircle(string path) =>
        path.EndsWith("/StoneCircle/Objects/RuneRock_Controller", StringComparison.OrdinalIgnoreCase);

    public static bool Checkpoint(string path) =>
        path.StartsWith("Metadata/MiscellaneousObjects/Checkpoint", StringComparison.OrdinalIgnoreCase);

    public static bool CollapsedBreach(string key, long value) => key == "encounter_state" && value == 4;

    public static bool Breach(string path) =>
        path.StartsWith("Metadata/MiscellaneousObjects/", StringComparison.OrdinalIgnoreCase) &&
        (path.Contains("Breach", StringComparison.OrdinalIgnoreCase) ||
         path.EndsWith("/Brequel/BrequelInitiator", StringComparison.OrdinalIgnoreCase)) &&
        !path.Contains("Stash", StringComparison.OrdinalIgnoreCase) &&
        !path.Contains("Hand", StringComparison.OrdinalIgnoreCase) &&
        !path.Contains("Chest", StringComparison.OrdinalIgnoreCase) &&
        !path.Contains("Effect", StringComparison.OrdinalIgnoreCase);
}
