using POE2Radar.Core;
using POE2Radar.Core.Game;

namespace POE2Radar.Overlay;

/// <summary>
/// Resolves the PoE2 GameState global-pointer slot via the "Game States" AOB pattern, validated
/// by confirming the full chain resolves to a real local player. Returns the slot address (the
/// thing the RIP-relative instruction points at); deref it each tick to get the live GameState.
/// </summary>
internal static class Bootstrap
{
    public static nint ResolveGameStateSlot(ProcessHandle process, MemoryReader reader, Func<int, bool> wait)
    {
        // Cache candidates only for this process. At character select the player may
        // remain unavailable for minutes, so avoid rescanning the executable on each poll.
        Console.WriteLine("Waiting for a character to enter a zone...");
        IReadOnlyList<nint> slots = [];
        long retryScanAt = 0;
        while (!process.HasExited)
        {
            if (Environment.TickCount64 >= retryScanAt)
            {
                slots = AobScanner.FindGameStateSlots(process, reader);
                retryScanAt = Environment.TickCount64 + (slots.Count == 0 ? 10000 : 60000);
            }
            foreach (var slot in slots)
            {
                var live = new Poe2Live(reader, slot);
                if (live.TryResolve(out _, out _, out _)) return slot;
            }
            if (!wait(2000)) return 0;
        }
        return 0;
    }
}
