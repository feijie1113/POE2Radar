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

    private readonly Dictionary<uint, Poe2Live.FireTables> _tables = new();
    private readonly Dictionary<uint, long> _statusDue = new();
    private readonly HashSet<uint> _visibleGround = new();
    private readonly HashSet<uint> _dead = new();
    private readonly HashSet<uint> _known = new();
    private long _reportAt, _bytes;
    private int _ticks, _fires, _groundCount, _statusCount, _skipped;
    private const long Limit = 32L * 1024 * 1024;

    internal void Tick(Poe2Live game, List<Poe2Live.EntityDot> enemies, Point player, uint area, long now,
        nint localPlayer)
    {
        if (!Update(area, now)) return;
        try
        {
            _ticks++;
            var ms = now - _start;
            uint playerId = enemies.FirstOrDefault(e => e.Address == localPlayer).Id;
            var nearby = enemies.Where(e => e.Address != 0 && e.Address != localPlayer &&
                e.Category != Poe2Live.EntityCategory.Player && Point.DistanceSquared(e.Grid, player) <= 200 * 200)
                .OrderBy(e => Point.DistanceSquared(e.Grid, player)).ToArray();
            int count = 0, hot = 10, baseline = 4, final = 6;
            _sources.Clear();
            foreach (var e in nearby)
            {
                if (e.Category != Poe2Live.EntityCategory.Monster || e.IsFriendly || GroundCandidate(e.Metadata))
                    continue;
                if (!e.IsAlive)
                {
                    if (!_last.ContainsKey(e.Id) || !_dead.Add(e.Id)) continue;
                    // A kill can occur between two samples. Keep the final observable state separate.
                    if (final-- > 0)
                    {
                        var terminal = Observe(game, now, e, "terminal");
                        var snapshot = game.ReadFireEffects(e, true);
                        Write(new { type = "terminal", ms, id = e.Id, terminal.Dynamic, terminal.Item, effects = snapshot });
                    }
                    Write(new { type = "dead", ms, id = e.Id, dead = true });
                    _last.Remove(e.Id);
                    _tables.Remove(e.Id);
                    _statusDue.Remove(e.Id);
                    continue;
                }
                if (count++ >= 40) { _skipped++; continue; }
                _dead.Remove(e.Id);
                var sample = Observe(game, now, e, "monster");
                bool lit = sample.Dynamic.HasFire || sample.Item.HasFire;
                bool known = _last.TryGetValue(e.Id, out var old);
                bool wasLit = known && (old.Dynamic.HasFire || old.Item.HasFire);
                var before = old.Dynamic.Decay ?? old.Item.Decay ?? 0;
                var after = sample.Dynamic.Decay ?? sample.Item.Decay ?? 0;
                bool drop = before > after && (sample.Dynamic.Read || sample.Item.Read);
                if (drop || lit != wasLit)
                    Write(new { type = "transition", ms, id = e.Id, before, after, lit, wasLit,
                        x = (int)e.Grid.X, y = (int)e.Grid.Y });
                if (lit && !wasLit) _fires++;
                Poe2Live.EffectSample? effects = null;
                if ((lit || wasLit || drop) ? hot-- > 0 :
                    now >= _statusDue.GetValueOrDefault(e.Id) && baseline-- > 0)
                {
                    // Independent controls even when every candidate is absent.
                    _statusDue[e.Id] = now + 500;
                    effects = game.ReadFireEffects(e, true);
                    _statusCount++;
                    foreach (var effect in effects.Effects)
                        if (Poe2Live.FireEffectName(effect.Kind) && effect.SourceId != 0)
                            _sources.Add(effect.SourceId);
                }
                Record(now, e.Id, e.Grid, sample, effects);
            }

            // Source relationships are observations, not proof of which patch inflicted an ignite.
            foreach (var source in _sources)
                Write(new { type = "source", ms, id = source, player = source == playerId,
                    visible = enemies.Any(e => e.Id == source) });

            var current = new HashSet<uint>();
            int groundReads = 0, groundEffects = 0;
            foreach (var e in nearby)
            {
                if (!GroundCandidate(e.Metadata)) continue;
                current.Add(e.Id);
                bool added = _visibleGround.Add(e.Id);
                if (added)
                {
                    _groundCount++;
                    Write(new { type = "groundSeen", ms, id = e.Id, x = (int)e.Grid.X, y = (int)e.Grid.Y,
                        path = e.Metadata });
                }
                if (!added && now < _nextGround && !_sources.Contains(e.Id)) continue;
                if (groundReads++ >= 16) { _skipped++; continue; }
                var sample = Observe(game, now, e, "ground");
                RecordGround(now, e.Id, e.Grid, e.Metadata, sample, _sources.Contains(e.Id));
                if (now >= _statusDue.GetValueOrDefault(e.Id) && groundEffects++ < 4)
                {
                    _statusDue[e.Id] = now + 250;
                    var snapshot = game.ReadFireEffects(e, true);
                    Write(new { type = "groundEffects", ms, id = e.Id, effects = snapshot });
                }
            }
            if (now >= _nextGround) _nextGround = now + 90;
            foreach (var id in _visibleGround.Where(id => !current.Contains(id)).ToArray())
            {
                Write(new { type = "groundLost", ms, id });
                _visibleGround.Remove(id);
                _ground.Remove(id);
                _tables.Remove(id);
                _statusDue.Remove(id);
            }
            if (now >= _reportAt)
            {
                Write(new { type = "coverage", ms, x = (int)player.X, y = (int)player.Y,
                    enemies = count, ground = current.Count, ticks = _ticks, skipped = _skipped,
                    statusReads = _statusCount, fireSignals = _fires });
                _reportAt = now + 500;
            }
            if (now >= _flush)
            {
                _output!.Flush();
                _flush = now + 500;
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private (Stats Dynamic, Stats Item) Observe(Poe2Live game, long now, Poe2Live.EntityDot e, string role)
    {
        if (_known.Add(e.Id))
            Write(new { type = "entity", ms = now - _start, id = e.Id, role,
                rarity = e.Rarity.ToString(), mods = e.ModList.Take(40),
                path = e.Metadata.StartsWith("Metadata/", StringComparison.Ordinal) ? e.Metadata : null });
        if (!_tables.TryGetValue(e.Id, out var tables)) _tables[e.Id] = tables = new();
        var result = game.SampleFire(e, tables);
        RecordTables(now, e.Id, role, tables);
        return result;
    }

    internal void RecordTables(long now, uint id, string role, Poe2Live.FireTables tables)
    {
        if (!tables.Changed) return;
        bool same = tables.Dynamic.AsSpan().SequenceEqual(tables.Item);
        Write(new { type = "stats", ms = now - _start, id, role, tables.Present, tables.Revision,
            dynamicPairs = tables.Dynamic, same, itemPairs = same ? null : tables.Item });
    }

    internal bool Update(uint area, long now)
    {
        bool toggle = (Interlocked.Exchange(ref _toggles, 0) & 1) != 0;
        if (_output != null && (toggle || area != _area || now - _start >= 90000 || _bytes >= Limit || _rows >= 40000))
        {
            _until = now + 3000;
            _status = $"FIRE SAVED   {_fires} / {_groundCount}";
            try
            {
                Write(new { type = "end", ms = now - _start, ticks = _ticks, fireSignals = _fires,
                    groundSeen = _groundCount, skipped = _skipped,
                    reason = toggle ? "manual" : area != _area ? "area" : now - _start >= 90000 ? "time" : "limit" });
            }
            catch (Exception ex) { Fail(ex); }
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
                _rows = _ticks = _fires = _groundCount = _statusCount = _skipped = 0;
                _reportAt = _bytes = 0;
                _tables.Clear();
                _statusDue.Clear();
                _visibleGround.Clear();
                _known.Clear();
                _dead.Clear();
                _last.Clear();
                _ground.Clear();
                _nextGround = now;
                Write(new { type = "ignite-v3", units = "raw stats, not DPS",
                    schema = "stats: alternating id,value; same means itemPairs equals dynamicPairs",
                    fields = "300 fireRes,302 chaosRes,468 shocked,1785 frozen,1786 chilled,1787 ignited,2226 damageTakenPct,3159 dot,18890 extraDot,26592 fromOil,27467 decay" });
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        if (now < _next) return false;
        _next = now + 25;
        _status = $"FIRE REC   {(now - _start) / 1000}s   F{_fires} G{_groundCount}";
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
         path.Contains("GrenadeOil", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("FirePatch", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("GroundIgnite", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("GroundBurn", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("FlameGround", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("OilPatch", StringComparison.OrdinalIgnoreCase));

    internal void RecordGround(long now, uint id, Point grid, string path, (Stats Dynamic, Stats Item) sample, bool source)
    {
        var state = (sample.Dynamic, sample.Item, source, (int)grid.X, (int)grid.Y);
        if (_ground.TryGetValue(id, out var previous) && previous == state) return;
        _ground[id] = state;
        // Candidate metadata identifies the object type, not proof of a damaging patch.
        Write(new { type = "candidate", ms = now - _start, id, x = (int)grid.X, y = (int)grid.Y,
            path = GroundCandidate(path) ? path : null, source, sample.Dynamic, sample.Item });
    }

    internal void Record(long now, uint id, Point grid, (Stats Dynamic, Stats Item) sample,
        Poe2Live.EffectSample? effects = null)
    {
        if (effects == null && _last.TryGetValue(id, out var previous) && previous == sample) return;
        _last[id] = sample;
        Write(new { type = "monster", ms = now - _start, id, x = (int)grid.X, y = (int)grid.Y,
            sample.Dynamic, sample.Item, effects });
    }

    private void Write<T>(T row)
    {
        string line = JsonSerializer.Serialize(row);
        _output!.WriteLine(line);
        _bytes += System.Text.Encoding.UTF8.GetByteCount(line) + 2;
        _rows++;
    }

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
