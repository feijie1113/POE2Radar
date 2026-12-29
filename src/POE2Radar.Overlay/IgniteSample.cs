using System.Text.Json;
using POE2Radar.Overlay.Config;
using POE2Radar.Core.Game;
using Point = System.Numerics.Vector2;
using Stats = POE2Radar.Core.Game.Poe2Live.FireStats;

namespace POE2Radar.Overlay;

// Only the world thread touches the file and snapshots. The HUD only sees status text.
internal sealed partial class IgniteSample(string? directory = null) : IDisposable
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
    private long Limit => _options.MaxMiB * 1024L * 1024;

    internal void Tick(Poe2Live game, List<Poe2Live.EntityDot> enemies, Point player, uint area, long now,
        nint localPlayer, nint areaInstance, DiagnosticSettings options)
    {
        try
        {
            Configure(options, now);
            if (!Update(area, now)) return;
            _ticks++;
            var ms = now - _start;
            var self = enemies.FirstOrDefault(e => e.Address == localPlayer);
            if (self.Address == 0) self = self with { Address = localPlayer, Grid = player, Metadata = "" };
            uint playerId = self.Id;
            Detail(game, areaInstance, self, now);
            bool Ground(Poe2Live.EntityDot e) => (options.FireGround && GroundCandidate(e.Metadata)) ||
                (options.ExtraEntityPaths.Length > 0 && DiagnosticSettings.Match(e.Metadata, options.ExtraEntityPaths));
            var nearby = enemies.Where(e => e.Address != 0 && e.Address != localPlayer &&
                e.Category != Poe2Live.EntityCategory.Player && Point.DistanceSquared(e.Grid, player) <= options.Radius * options.Radius)
                .OrderBy(e => Point.DistanceSquared(e.Grid, player)).ToArray();
            int count = 0, hot = options.EffectLimit, baseline = options.EffectLimit, final = options.TerminalLimit;
            _sources.Clear();
            foreach (var e in nearby)
            {
                if (e.Category != Poe2Live.EntityCategory.Monster || e.IsFriendly || Ground(e) ||
                    !DiagnosticSettings.Match(e.Metadata, options.MonsterPaths))
                    continue;
                if (!e.IsAlive)
                {
                    if (!_last.ContainsKey(e.Id) || !_dead.Add(e.Id)) continue;
                    // A kill can occur between two samples. Keep the final observable state separate.
                    if (final-- > 0)
                    {
                        var terminal = Observe(game, now, e, "terminal");
                        var snapshot = Effects(game, e);
                        Health(game, e, ms);
                        Write(new { type = "terminal", ms, id = e.Id, x = (int)e.Grid.X, y = (int)e.Grid.Y,
                            terminal.Dynamic, terminal.Item, effects = snapshot });
                    }
                    else { _terminalMiss++; _skipped++; }
                    Write(new { type = "dead", ms, id = e.Id, dead = true });
                    _last.Remove(e.Id);
                    _tables.Remove(e.Id);
                    _statusDue.Remove(e.Id);
                    continue;
                }
                if (count++ >= options.MonsterLimit) { _skipped++; _monsterMiss++; continue; }
                _dead.Remove(e.Id);
                Health(game, e, ms);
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
                bool urgent = lit || wasLit || drop;
                if (options.CaptureEffects && (urgent || now >= _statusDue.GetValueOrDefault(e.Id)))
                {
                    if (urgent ? hot-- > 0 : baseline-- > 0)
                    {
                        _statusDue[e.Id] = now + options.DetailMs;
                        effects = Effects(game, e)!;
                        _statusCount++;
                        foreach (var effect in effects.Effects)
                            if (Poe2Live.FireEffectName(effect.Kind) && effect.SourceId != 0)
                                _sources.Add(effect.SourceId);
                    }
                    else _effectMiss++;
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
                if (!Ground(e)) continue;
                current.Add(e.Id);
                bool added = _visibleGround.Add(e.Id);
                if (added)
                {
                    _groundCount++;
                    Write(new { type = "groundSeen", ms, id = e.Id, x = (int)e.Grid.X, y = (int)e.Grid.Y,
                        path = e.Metadata });
                }
                if (!added && now < _nextGround && !_sources.Contains(e.Id)) continue;
                if (groundReads++ >= options.GroundLimit) { _skipped++; _groundMiss++; continue; }
                var sample = Observe(game, now, e, "ground");
                RecordGround(now, e.Id, e.Grid, e.Metadata, sample, _sources.Contains(e.Id));
                if (options.CaptureEffects && now >= _statusDue.GetValueOrDefault(e.Id))
                {
                    if (groundEffects++ >= options.EffectLimit) { _effectMiss++; continue; }
                    _statusDue[e.Id] = now + options.DetailMs;
                    Changed(ms, "groundEffects", e.Id, Effects(game, e));
                }
            }
            if (now >= _nextGround) _nextGround = now + options.DetailMs;
            foreach (var id in _visibleGround.Where(id => !current.Contains(id)).ToArray())
            {
                Write(new { type = "groundLost", ms, id });
                _visibleGround.Remove(id);
                _seen.Remove("groundEffects/" + id);
                _ground.Remove(id);
                _tables.Remove(id);
                _statusDue.Remove(id);
            }
            if (now >= _reportAt)
            {
                Write(new { type = "coverage", ms, x = (int)player.X, y = (int)player.Y,
                    enemies = count, ground = current.Count, ticks = _ticks, skipped = _skipped,
                    statusReads = _statusCount, fireSignals = _fires, misses = Misses() });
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
                category = e.Category.ToString(), e.MinimapIconId, e.Opened, e.IconComplete,
                rarity = e.Rarity.ToString(), mods = e.ModList.Take(40),
                path = e.Metadata.StartsWith("Metadata/", StringComparison.Ordinal) ? e.Metadata : null });
        if (!_tables.TryGetValue(e.Id, out var tables)) _tables[e.Id] = tables = new();
        var result = game.SampleFire(e, tables);
        if (!result.Dynamic.Read && !result.Item.Read) _noStats++;
        RecordTables(now, e.Id, role, tables);
        return result;
    }

    internal void RecordTables(long now, uint id, string role, Poe2Live.FireTables tables)
    {
        if (!tables.Changed) return;
        var dynamicPairs = SelectPairs(tables.Dynamic)!;
        var item = SelectPairs(tables.Item)!;
        bool same = dynamicPairs.AsSpan().SequenceEqual(item);
        Write(new { type = "stats", ms = now - _start, id, role, tables.Present, tables.Revision,
            dynamicPairs, same, itemPairs = same ? null : item });
    }

    private object Misses() => new { monsters = _monsterMiss, ground = _groundMiss, effects = _effectMiss,
        terminal = _terminalMiss, unavailableTables = _noStats, incompleteEffects = _badEffects };

    internal bool Update(uint area, long now)
    {
        bool toggle = (Interlocked.Exchange(ref _toggles, 0) & 1) != 0;
        bool expired = now - _start >= _options.DurationSeconds * 1000L;
        if (_output != null && (toggle || area != _area || expired || _bytes >= Limit || _rows >= 400000))
        {
            _until = now + 3000;
            _status = $"FIRE SAVED   {_fires} / {_groundCount}";
            try
            {
                Write(new { type = "end", ms = now - _start, ticks = _ticks, fireSignals = _fires,
                    groundSeen = _groundCount, skipped = _skipped,
                    misses = Misses(), reason = toggle ? "manual" : area != _area ? "area" : expired ? "time" : "limit" }, true);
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
                _monsterMiss = _groundMiss = _effectMiss = _terminalMiss = _noStats = _badEffects = 0;
                _instances.Clear();
                ResetSnapshots(now);
                Write(new { type = "ignite-v4", units = "raw stats, not DPS", options = _options,
                    schema = "stats: alternating id,value; same means itemPairs equals dynamicPairs",
                    fields = "300 fireRes,302 chaosRes,468 shocked,1785 frozen,1786 chilled,1787 ignited,2226 damageTakenPct,3159 dot,18890 extraDot,26592 fromOil,27467 decay" });
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        if (now < _next) return false;
        _next = now + _options.IntervalMs;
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
            path = path.StartsWith("Metadata/", StringComparison.Ordinal) ? path : null, source, sample.Dynamic, sample.Item });
    }

    internal void Record(long now, uint id, Point grid, (Stats Dynamic, Stats Item) sample,
        Poe2Live.EffectSample? effects = null)
    {
        if (effects == null && _last.TryGetValue(id, out var previous) && previous == sample) return;
        _last[id] = sample;
        Write(new { type = "monster", ms = now - _start, id, x = (int)grid.X, y = (int)grid.Y,
            sample.Dynamic, sample.Item, effects });
    }

    private void Write<T>(T row, bool footer = false)
    {
        if (!footer && (_bytes >= Limit || _rows >= 400000)) return;
        string line = JsonSerializer.Serialize(row);
        int size = System.Text.Encoding.UTF8.GetByteCount(line) + 2;
        if (!footer && _bytes + size + 1024 > Limit) { _bytes = Limit; return; }
        _output!.WriteLine(line);
        _bytes += size;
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
