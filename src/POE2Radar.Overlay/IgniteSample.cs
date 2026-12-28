using System.Text.Json;
using POE2Radar.Core.Game;
using Point = System.Numerics.Vector2;
using Stats = POE2Radar.Core.Game.Poe2Live.FireStats;

namespace POE2Radar.Overlay;

// Only the world thread touches the file and snapshots. The HUD only sees status text.
internal sealed class IgniteSample(string? directory = null) : IDisposable
{
    private int _toggles;
    private volatile string? _status;
    private long _start, _next, _flush, _until;
    private uint _area;
    private StreamWriter? _output;
    private int _rows;
    private readonly Dictionary<uint, (Stats Dynamic, Stats Item)> _last = new();
    internal string? Status => _status;
    internal void Toggle() => Interlocked.Increment(ref _toggles);

    internal void Tick(Poe2Live game, List<Poe2Live.EntityDot> enemies, Point player, uint area, long now)
    {
        if (!Update(area, now)) return;
        try
        {
            int count = 0;
            foreach (var e in enemies.Where(e => e.Category == Poe2Live.EntityCategory.Monster &&
                         !e.IsFriendly && e.Address != 0 && Point.DistanceSquared(e.Grid, player) <= 180 * 180)
                     .OrderBy(e => Point.DistanceSquared(e.Grid, player)))
            {
                if (!e.IsAlive)
                {
                    if (_last.Remove(e.Id)) Write(new { ms = now - _start, id = e.Id, dead = true });
                    continue;
                }
                if (count++ >= 40) continue;
                Record(now, e.Id, e.Grid, game.SampleFire(e));
            }
            if (now >= _flush)
            {
                _output!.Flush();
                _flush = now + 500;
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    internal bool Update(uint area, long now)
    {
        bool toggle = (Interlocked.Exchange(ref _toggles, 0) & 1) != 0;
        if (_output != null && (toggle || area != _area || now - _start >= 90000 || _rows >= 20000))
        {
            _until = now + 3000;
            _status = $"FIRE SAVED   {_rows}";
            Dispose();
            return false;
        }
        if (_output == null)
        {
            if (!toggle)
            {
                if (now >= _until) _status = null;
                return false;
            }
            try
            {
                var path = directory ?? Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "POE2Radar", "diagnostics");
                Directory.CreateDirectory(path);
                var file = Path.Combine(path, $"ignite-{DateTime.Now:yyyyMMdd-HHmmss-fff}.jsonl");
                _output = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                _area = area;
                _start = _next = _flush = now;
                _rows = 0;
                _last.Clear();
                Write(new { type = "ignite-v1", units = "raw per minute candidates, not DPS" });
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        if (now < _next) return false;
        _next = now + 45;
        _status = $"FIRE REC   {(now - _start) / 1000}s   {_rows}";
        return true;
    }

    internal void Record(long now, uint id, Point grid, (Stats Dynamic, Stats Item) sample)
    {
        if (_last.TryGetValue(id, out var previous) && previous == sample) return;
        _last[id] = sample;
        Write(new { ms = now - _start, id, x = (int)grid.X, y = (int)grid.Y, sample.Dynamic, sample.Item });
        _rows++;
    }

    private void Write<T>(T row) => _output!.WriteLine(JsonSerializer.Serialize(row));

    private void Fail(Exception ex)
    {
        Console.Error.WriteLine($"Ignite sample: {ex.Message}");
        _until = Environment.TickCount64 + 4000;
        _status = "FIRE REC ERROR";
        Dispose();
    }

    public void Dispose()
    {
        var writer = _output;
        _output = null;
        try { writer?.Dispose(); }
        catch (IOException ex) { Fail(ex); }
    }
}
