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
    private long _nextGround;
    private readonly Dictionary<uint, (Stats Dynamic, Stats Item, bool Source, int X, int Y)> _ground = new();
    private readonly HashSet<uint> _sources = new();
    private readonly Dictionary<uint, (Stats Dynamic, Stats Item)> _last = new();
    internal string? Status => _status;
    internal void Toggle() => Interlocked.Increment(ref _toggles);

    internal void Tick(Poe2Live game, List<Poe2Live.EntityDot> enemies, Point player, uint area, long now)
    {
        if (!Update(area, now)) return;
        try
        {
            int count = 0, effectsBudget = 10;
            _sources.Clear();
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
                var sample = game.SampleFire(e);
                Poe2Live.EffectSample? effects = null;
                bool lit = sample.Dynamic.HasFire || sample.Item.HasFire;
                bool wasLit = _last.TryGetValue(e.Id, out var old) && (old.Dynamic.HasFire || old.Item.HasFire);
                // Sample even when the aggregate doesn't change: the timer or source can change.
                bool consumed = (old.Dynamic.Decay > 0 || old.Item.Decay > 0) &&
                    (sample.Dynamic.Read || sample.Item.Read) &&
                    !(sample.Dynamic.Decay > 0 || sample.Item.Decay > 0);
                if ((lit || wasLit || consumed) && effectsBudget > 0)
                {
                    effectsBudget--;
                    effects = game.ReadFireEffects(e);
                    foreach (var effect in effects.Effects)
                        if (effect.SourceId != 0) _sources.Add(effect.SourceId);
                }
                Record(now, e.Id, e.Grid, sample, effects);
            }
            if (now >= _nextGround || _sources.Count != 0)
            {
                _nextGround = now + 100;
                int remaining = 16;
                foreach (var e in enemies)
                {
                    if (e.Address == 0 || e.Category == Poe2Live.EntityCategory.Player ||
                        Point.DistanceSquared(e.Grid, player) > 200 * 200) continue;
                    bool source = _sources.Contains(e.Id);
                    if (!source && !GroundCandidate(e.Metadata)) continue;
                    if (remaining-- == 0) break;
                    RecordGround(now, e.Id, e.Grid, e.Metadata, game.SampleFire(e), source);
                }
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
                _ground.Clear();
                _nextGround = now;
                Write(new { type = "ignite-v2", units = "raw per minute candidates, not DPS" });
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        if (now < _next) return false;
        _next = now + 45;
        _status = $"FIRE REC   {(now - _start) / 1000}s   {_rows}";
        return true;
    }

    internal static bool GroundCandidate(string path) =>
        path.StartsWith("Metadata/", StringComparison.OrdinalIgnoreCase) &&
        (path.Contains("GroundEffect", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("GroundFire", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("FireGround", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("BurningGround", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("IgnitedGround", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("OilGround", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("GroundOil", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("OilGrenade", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("GrenadeOil", StringComparison.OrdinalIgnoreCase));

    internal void RecordGround(long now, uint id, Point grid, string path, (Stats Dynamic, Stats Item) sample, bool source)
    {
        var state = (sample.Dynamic, sample.Item, source, (int)grid.X, (int)grid.Y);
        if (_ground.TryGetValue(id, out var previous) && previous == state) return;
        _ground[id] = state;
        // Candidate metadata identifies the object type, not proof of a damaging patch.
        Write(new { type = "candidate", ms = now - _start, id, x = (int)grid.X, y = (int)grid.Y,
            path = GroundCandidate(path) ? path : null, source, sample.Dynamic, sample.Item });
        _rows++;
    }

    internal void Record(long now, uint id, Point grid, (Stats Dynamic, Stats Item) sample,
        Poe2Live.EffectSample? effects = null)
    {
        if (effects == null && _last.TryGetValue(id, out var previous) && previous == sample) return;
        _last[id] = sample;
        Write(new { type = "monster", ms = now - _start, id, x = (int)grid.X, y = (int)grid.Y,
            sample.Dynamic, sample.Item, effects });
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
