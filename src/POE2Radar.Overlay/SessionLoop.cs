namespace POE2Radar.Overlay;

internal enum SessionResult { Unavailable, Disconnected, Quit }

internal static class SessionLoop
{
    internal static int Run(bool pinned, Func<int, bool> wait, Func<SessionResult> runSession)
    {
        while (wait(0))
        {
            var result = runSession();
            if (result == SessionResult.Quit) break;
            if (pinned) return result == SessionResult.Unavailable ? 1 : 0;
            if (result == SessionResult.Disconnected)
                Console.WriteLine("Game closed. Waiting for PoE2...");
            if (!wait(2000)) break;
        }
        return 0;
    }
}
