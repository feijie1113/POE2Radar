using POE2Radar.Core;
using POE2Radar.Overlay;
using System.Runtime.InteropServices;

ConsoleQuickEdit.Disable();
Console.WriteLine("POE2Radar DIAGNOSTIC - NumPad 0 starts/stops local logging. Flask input disabled.");
Console.WriteLine("=============================");

var pidIndex = Array.IndexOf(args, "--pid");
if (pidIndex >= 0 && (pidIndex + 1 == args.Length || !int.TryParse(args[pidIndex + 1], out _)))
{
    Console.Error.WriteLine("--pid requires a numeric game process ID.");
    return 1;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
using var window = OverlayWindow.Create();
bool pinned = pidIndex >= 0;
int pid = pinned ? int.Parse(args[pidIndex + 1]) : 0;
const bool inputEnabled = false; // diagnostic build: never send flask keys
Console.WriteLine("Waiting for PoE2. Use tray Exit or Ctrl+C to quit.");

bool Wait(int milliseconds)
{
    long until = Environment.TickCount64 + milliseconds;
    do
    {
        if (!window.PumpMessages()) stop.Cancel();
        if (stop.IsCancellationRequested) return false;
        if (Environment.TickCount64 >= until) return true;
        Thread.Sleep(50);
    } while (true);
}

string? lastError = null;
return SessionLoop.Run(pinned, Wait, () =>
{
    ProcessHandle? attached;
    try
    {
        attached = pinned ? ProcessHandle.AttachToProcess(pid) : ProcessHandle.AttachToPoE();
    }
    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
    {
        if (lastError != ex.Message) Console.Error.WriteLine(lastError = ex.Message);
        return SessionResult.Unavailable;
    }

    using var process = attached;
    if (process is null) return SessionResult.Unavailable;
    lastError = null;
    Console.WriteLine($"Attached to {process.ProcessName} (PID {process.ProcessId})");
    var reader = new MemoryReader(process);
    var slot = Bootstrap.ResolveGameStateSlot(process, reader, Wait);
    if (!Wait(0)) return SessionResult.Quit;
    if (process.HasExited) return SessionResult.Disconnected;
    if (slot == 0) return SessionResult.Quit;

    using var app = new RadarApp(window, process, reader, slot, inputEnabled);
    Console.WriteLine("Radar running. F12 opens the dashboard.");
    return app.Run(stop.Token) ? SessionResult.Disconnected : SessionResult.Quit;
});

// Console selections can block Console.WriteLine and stall the overlay's worker threads.
// This only changes the overlay's own console input mode.
static partial class ConsoleQuickEdit
{
    private const int StdInputHandle = -10;
    private const uint QuickEdit = 0x0040;
    private const uint ExtendedFlags = 0x0080;

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleMode(nint handle, out uint mode);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConsoleMode(nint handle, uint mode);

    public static void Disable()
    {
        var handle = GetStdHandle(StdInputHandle);
        if (handle != 0 && handle != -1 && GetConsoleMode(handle, out var mode) && (mode & QuickEdit) != 0)
            SetConsoleMode(handle, (mode & ~QuickEdit) | ExtendedFlags);
    }
}
