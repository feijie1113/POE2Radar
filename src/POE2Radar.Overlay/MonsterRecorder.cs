using System.Text.Json;
using POE2Radar.Core.Game;
using Point = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;

namespace POE2Radar.Overlay;

// Render-thread observer. Uses only the published snapshot, never a process handle.
internal sealed class MonsterRecorder(string directory) : IDisposable
{
    private StreamWriter? _writer;
    private Dot _target;
    private uint _area;
    private long _start, _next, _until;
    private bool _down;
    internal string Status { get; private set; } = "";
    internal bool Recording => _writer != null;

    internal void Tick(bool focused, bool down, long now, bool fresh, uint area, Point player, IReadOnlyList<Dot> entities)
    {
        bool press = focused && down && !_down;
        _down = down;
        try
        {
            bool stopping = Recording && press;
            if (!Recording)
            {
                if (now >= _until) Status = "";
                if (!press) return;
                var target = entities.Where(e => e.Category == Poe2Live.EntityCategory.Monster &&
                    !e.IsFriendly && e.IsAlive && e.HasLife)
                    .OrderBy(e => Point.DistanceSquared(e.Grid, player)).FirstOrDefault();
                if (!fresh || !target.HasLife) { Notice("No enemy with HP nearby", now); return; }
                _target = target;
                _area = area;
                _start = _next = now;
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, $"monster-{DateTime.Now:yyyyMMdd-HHmmss-fff}-{target.Id}.jsonl");
                _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                Console.WriteLine($"Recording: {path}");
                Write(new { type = "start", utc = DateTimeOffset.UtcNow, target.Id, target.Metadata,
                    rarity = target.Rarity.ToString(), mods = target.ModList });
            }
            if (fresh && area != _area) { Finish(now, "zone changed"); return; }
            if (!press && now < _next) return;
            _next = now + 100;
            var elapsed = now - _start;
            Dot match = default;
            if (fresh)
                foreach (var e in entities)
                    if (e.Id == _target.Id && e.Address == _target.Address && e.Metadata == _target.Metadata)
                    { match = e; break; }
            bool found = match.Category == Poe2Live.EntityCategory.Monster;
            string state = !fresh ? "unavailable" : !found ? "missing" : !match.HasLife ? "unknown" :
                match.IsAlive ? "alive" : "dead";
            Write(new { type = "sample", ms = elapsed, state,
                hp = found && match.HasLife ? (int?)match.HpCur : null,
                maxHp = found && match.HasLife ? (int?)match.HpMax : null,
                distance = found ? (double?)Math.Round(Point.Distance(player, match.Grid), 2) : null,
                reaction = found ? (int?)match.Reaction : null,
                mods = found ? match.ModList : null });
            var label = match.HasLife ? $"HP {match.HpCur}/{match.HpMax}" : state;
            Status = $"REC  {elapsed / 1000.0:0.0}s   #{_target.Id}   {label}   Num 0: stop";
            if (stopping) Finish(now, "manual");
            else if (elapsed >= 600000) Finish(now, "10 min limit");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Close();
            Console.Error.WriteLine(ex.Message);
            Notice("Recording failed - check console", now);
        }
    }

    private void Write(object row)
    {
        _writer!.WriteLine(JsonSerializer.Serialize(row));
        _writer.Flush();
    }

    private void Notice(string text, long now) { Status = text; _until = now + 3500; }

    private void Finish(long now, string reason)
    {
        Write(new { type = "end", ms = now - _start, reason });
        Close();
        Notice($"Saved  {(now - _start) / 1000.0:0.0}s   {reason}", now);
        Console.WriteLine(Status);
    }

    private void Close()
    {
        var writer = _writer;
        _writer = null;
        try { writer?.Dispose(); } catch (IOException ex) { Console.Error.WriteLine(ex.Message); }
    }

    public void Dispose()
    {
        try { if (Recording) Finish(Environment.TickCount64, "session ended"); }
        catch (IOException) { Close(); }
    }
}
