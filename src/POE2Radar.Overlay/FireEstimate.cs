using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using Point = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

// Empirical equivalent Decay for this Blackflame setup. No HP deltas or observed peak
// stacks enter the fit. The inputs are target-side rates, not DPS or an ignite payload.
internal sealed class FireConsensus
{
    private const double Scale = 421526.25 / 314 / 32434;
    private readonly Queue<(long Time, uint Target, HashSet<int> Values)> _window = new();
    private readonly HashSet<int> _common = new();
    internal int? Estimate { get; private set; }
    internal string Label(int? consumed = null)
    {
        if (Estimate is int n) return $"FIRE  ~{n:N0}";
        if (_common.Count == 0) return "FIRE  ...";
        if (consumed is int peak && _common.Contains(peak)) return $"FIRE  {peak:N0}?";
        if (_common.Count == 1) return $"FIRE  {_common.Single():N0}?";
        return $"FIRE  {_common.Min():N0}–{_common.Max():N0}";
    }

    internal void Clear()
    {
        _window.Clear();
        _common.Clear();
        Estimate = null;
    }

    internal bool Observe(long now, uint target, int rate, int gain, int fullLife)
    {
        if (rate <= 0 || gain is < 95 or > 214 || (gain - 95) % 17 != 0 || fullLife is not (0 or 1)) return false;
        var raw = rate / (Scale * (100 + gain) * (fullLife == 1 ? 221d / 201 : 1));
        var values = new HashSet<int>();
        for (int band = 78; band <= 101; band++)
        {
            double value = raw / band;
            int stacks = (int)Math.Round(value);
            if (stacks > 0 && Math.Abs(value - stacks) < .2) values.Add(stacks);
        }
        while (_window.Count > 0 && (now - _window.Peek().Time > 30000 || _window.Count >= 64))
            _window.Dequeue();
        if (_window.Any(x => x.Target == target)) return false;
        _common.Clear();
        _common.UnionWith(values);
        foreach (var prior in _window) _common.IntersectWith(prior.Values);
        if (_common.Count == 0)
        {
            Clear();
            _common.UnionWith(values);
        }
        if (values.Count > 0) _window.Enqueue((now, target, values));
        Estimate = _window.Count >= 2 && _common.Count == 1 ? _common.Single() : null;
        return true;
    }
}

internal sealed class FireEstimate
{
    private readonly FireConsensus _fit = new();
    private readonly Dictionary<uint, (long Seen, int Decay, nint Address)> _alive = new();
    private readonly Dictionary<uint, (long Time, nint Address)> _seen = new();
    private readonly HashSet<uint> _sampled = new();
    private readonly Poe2Live.FireTables _player = new(), _target = new();
    private long _next, _checkBuild, _lastTick, _lastLog;
    private int? _previousGain;
    private nint _playerAddress;
    private DiagnosticSettings? _options;
    private string? _logged;
    private Build? _build;
    private sealed record Label(uint Area, long Until, string Text);
    private volatile Label? _label;

    internal string? Text(uint area, long now) =>
        _label is { } l && l.Area == area && now < l.Until ? l.Text : null;

    private void ClearHits()
    {
        _label = null;
        _fit.Clear();
        _alive.Clear();
        _seen.Clear();
        _sampled.Clear();
        _previousGain = null;
        _spread.Reset();
        _relative.Clear();
    }

    internal void Reset()
    {
        ClearHits();
        _next = _checkBuild = _lastTick = 0;
        _build = null;
        _playerAddress = 0;
    }

    private static int? Stat(int[] pairs, int id)
    {
        for (int i = 0; i + 1 < pairs.Length; i += 2)
            if (pairs[i] == id) return pairs[i + 1];
        return null;
    }

    internal readonly record struct Build(int? Power, int? Duration, int? Effect, int? Added,
        int? Magnitude, int? Modifier, int? Chaos, int? Conversion, int? GainOffset)
    {
        // Only this historical rate model has a known absolute scale. Direct observations
        // and locally learned propagation signatures do not depend on this fingerprint.
        internal bool Legacy => this == new Build(75800,1485,97,121,30,150,-67,1,44);
    }

    internal static Build Profile(int[] skill, int[] player) =>
        new(Stat(skill,20421), Stat(skill,20426), Stat(player,9358), Stat(skill,27662),
            Stat(skill,18735), Stat(skill,17538), Stat(player,201), Stat(player,12181),
            Stat(skill,17453) - Stat(player,17453));

    private void LogBuild(long now, Build build, int[] skill)
    {
        if (now < _lastLog + 5000) return;
        var key = build.ToString();
        if (_logged == key) return;
        _lastLog = now;
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "POE2Radar", "diagnostics");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "fire-profile.jsonl");
            if (File.Exists(path) && new FileInfo(path).Length > 1048576)
                File.Move(path, path + ".bak", true);
            var line = System.Text.Json.JsonSerializer.Serialize(new { time = DateTimeOffset.Now, build, skill });
            File.AppendAllText(path, line + Environment.NewLine);
            _logged = key;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    internal static int? Decay(int[] pairs, int[] ids)
    {
        foreach (int id in ids)
            if (Stat(pairs, id) is int value) return value >= 0 ? value : null;
        return null;
    }

    internal static bool OwnIgnite(Poe2Live.EffectSample effects, uint player) =>
        effects.State == "ok" && effects.Effects.Any(x => x.Kind == "ignited" && x.SourceId == player);

    internal static bool Consumed(int before, int? after, long age, int window) =>
        before > 0 && after == 0 && age >= 0 && age <= window;

    internal static int? Rate(int[] pairs) =>
        Stat(pairs, 1787) == 1 && Stat(pairs, 3157) is int rate && rate > 0 &&
        Stat(pairs, 18890) == rate && Stat(pairs, 302) is null or 0 &&
        Stat(pairs, 3499) is null or 0 && Stat(pairs, 2007) is null or 0 ? rate : null;

    // Learn a propagation fingerprint only after observing a consumption. Never turn
    // an uncalibrated target rate into stacks. Two different rates must agree.
    internal sealed class Spread
    {
        private readonly List<double> _samples = [];
        private long _start;
        private double _scale;
        internal int Stacks { get; private set; }
        internal void Reset(int stacks = 0, long now = 0)
        {
            _samples.Clear();
            _start = now;
            Stacks = stacks;
            _scale = 0;
        }

        private static bool Fits(double rate, double scale)
        {
            double band = rate / scale;
            return band is >= 77.999 and <= 101.001 && Math.Abs(band - Math.Round(band)) < .001;
        }

        internal bool Match(long now, int rate, int gain, int full, float duration)
        {
            if (Stacks <= 0 || rate <= 0 || gain <= -100 || !(duration > 0) ||
                !float.IsFinite(duration) || full is not (0 or 1)) return false;
            double normalized = rate * (double)duration / (100d + gain) / (full == 1 ? 221d / 201 : 1);
            if (_scale > 0) return Fits(normalized, _scale);
            if (now - _start > 6000 || _samples.Count >= 40) return false;
            foreach (double prior in _samples)
            {
                if (Math.Abs(normalized / prior - 1) < .001) return false;
                double candidate = 0;
                for (int band = 78; band <= 101; band++)
                {
                    double scale = prior / band;
                    if (!Fits(normalized, scale)) continue;
                    if (candidate != 0) { candidate = 0; break; }
                    candidate = scale;
                }
                if (candidate == 0) continue;
                _scale = candidate;
                return true;
            }
            _samples.Add(normalized);
            return false;
        }
    }
    private readonly Spread _spread = new();
    private readonly RelativeFire _relative = new();

    // A comparison index, NOT a recovered stack count. Reference: the propagation
    // following a directly observed 24,334-stack consumption, band 101, gain 129.
    internal sealed class RelativeFire
    {
        private const double Reference = 37637340d * .7425 / 229 / (221d / 201) / 101 / 24334;
        private readonly Queue<(long Time, double Value)> _samples = new();
        private double _scale;
        private long _last;
        internal void Clear() { _samples.Clear(); _scale = 0; _last = 0; }

        private static int Band(double value, double scale)
        {
            double ratio = value / scale;
            return ratio is >= 77.999 and <= 101.001 && Math.Abs(ratio - Math.Round(ratio)) < .001
                ? (int)Math.Round(ratio) : 0;
        }

        // Called once per distinct target. Repeated identical rates alone cannot
        // identify a band. Require three distinct bands and a unique common scale.
        internal int? Observe(long now, int rate, int gain, int full, float duration)
        {
            if (rate <= 0 || gain <= -100 || full is not (0 or 1) || !(duration > 0) ||
                !float.IsFinite(duration)) return null;
            double value = rate * (double)duration / (100d + gain) / (full == 1 ? 221d / 201 : 1);
            if (now - _last > 6000) _scale = 0;
            while (_samples.Count > 0 && (now - _samples.Peek().Time > 6000 || _samples.Count >= 48))
                _samples.Dequeue();
            _samples.Enqueue((now,value));
            if (_scale == 0 || Band(value,_scale) == 0)
            {
                int best = 2;
                double chosen = 0;
                for (int band = 78; band <= 101; band++)
                {
                    double scale = value / band;
                    uint mask = 0;
                    foreach (var sample in _samples)
                    {
                        int b = Band(sample.Value,scale);
                        if (b != 0) mask |= 1u << (b - 78);
                    }
                    int count = System.Numerics.BitOperations.PopCount(mask);
                    if (count > best) { best = count; chosen = scale; }
                    else if (count == best) chosen = 0;
                }
                if (chosen == 0) return null;
                _scale = chosen;
            }
            _last = now;
            double index = Math.Round(_scale / Reference);
            return index is > 0 and <= int.MaxValue ? (int)index : null;
        }
    }

    internal void Tick(Poe2Live game, List<Poe2Live.EntityDot> entities, Point player, nint address,
        uint area, long now, DiagnosticSettings options)
    {
        if (_playerAddress != address || now - _lastTick > 1500 || _options != options) Reset();
        _options = options;
        _playerAddress = address;
        _lastTick = now;
        if (!options.ShowFireEstimate) return;
        var self = entities.FirstOrDefault(e => e.Address == address);
        if (self.Id == 0 || !self.IsAlive) { Reset(); return; }
        bool poll = now >= _next;
        if (poll)
        {
            _next = now + 100;
            game.SampleFire(self, _player);
            if (now >= _checkBuild)
            {
                _checkBuild = now + 2000;
                var skills = game.DiagnosticActor(address, true, false, n => n == "HeraldOfChayula").Skills;
                var skill = skills?.Where(s => s.Pairs is { Length: > 0 })
                    .OrderByDescending(s => Stat(s.Pairs!,20421)).FirstOrDefault()?.Pairs;
                if (skill != null && _player.Dynamic.Length > 0)
                {
                    var build = Profile(skill, _player.Dynamic);
                    if (_build != build)
                    {
                        if (_build is { } prior && prior with { GainOffset = build.GainOffset } != build) ClearHits();
                        _build = build;
                    }
                    if (options.FireLogChanges) LogBuild(now, build, skill);
                }
                else
                {
                    if (_build != null) ClearHits();
                    _build = null;
                }
            }
        }
        if (_build == null) return;
        if (_label is { } last && now >= last.Until)
        {
            _spread.Reset();
            _label = null;
        }
        int? current = Stat(_player.Dynamic,17453) + _build?.GainOffset;
        int? gain = _previousGain ?? current;
        _previousGain = current;
        int? full = Stat(_player.Dynamic,572);
        int liveBudget = 40, finalBudget = 40, best = 0;
        bool standard = options.FireDecayIds is [27467];
        foreach (var e in entities)
        {
            if (e.Category != Poe2Live.EntityCategory.Monster || e.IsFriendly || e.Address == 0 ||
                Point.DistanceSquared(player, e.Grid) > 40000) continue;
            var previous = _alive.GetValueOrDefault(e.Id);
            if (previous.Address != e.Address) previous = default;
            bool tracked = previous.Decay > 0 && now - previous.Seen <= options.FireConsumeMs;
            if (e.IsAlive)
            {
                if (_seen.TryGetValue(e.Id, out var priorLive) && priorLive.Address != e.Address)
                {
                    _alive.Remove(e.Id);
                    _sampled.Remove(e.Id);
                }
                _seen[e.Id] = (now,e.Address);
                if (standard && e.CurrentDecay is > 0 && (!_sampled.Contains(e.Id) || tracked))
                    _alive[e.Id] = (now, e.CurrentDecay.Value, e.Address);
                bool urgent = standard && e.CurrentDecay == 0 && tracked;
                if (!urgent && (!poll || liveBudget-- <= 0)) continue;
            }
            else
            {
                if (!_seen.TryGetValue(e.Id, out var live) || live.Address != e.Address ||
                    now - live.Time > options.FireConsumeMs || (!tracked && _sampled.Contains(e.Id))) continue;
                if (!tracked && finalBudget-- <= 0) continue;
            }

            game.SampleFire(e, _target);
            var pairs = _target.Dynamic;
            int? decay = Decay(pairs, options.FireDecayIds);
            if (e.IsAlive && decay is > 0) _alive[e.Id] = (now, decay.Value, e.Address);
            bool consumed = tracked && Consumed(previous.Decay, decay, now - previous.Seen, options.FireConsumeMs);
            if (!consumed && (_sampled.Contains(e.Id) || _build == null || e.Rarity == Poe2Live.Rarity.Unique)) continue;
            bool lit = false;
            foreach (int id in options.FireIgnitedIds)
                if (Stat(pairs,id) == 1) { lit = true; break; }
            if (!lit) continue;
            var effects = game.ReadFireEffects(e);
            if (!OwnIgnite(effects,self.Id)) continue;
            if (consumed)
            {
                best = Math.Max(best, previous.Decay);
                _alive.Remove(e.Id);
                _sampled.Add(e.Id);
                continue;
            }
            if (gain == null || full == null || Rate(pairs) is not int rate) continue;
            var effect = effects.Effects.First(x => x.Kind == "ignited" && x.SourceId == self.Id);
            if (effect.Duration is not float duration) continue;
            if (_spread.Stacks > 0)
            {
                _sampled.Add(e.Id);
                if (_spread.Match(now,rate,gain.Value,full.Value,duration))
                    _label = new(area, now + options.FireHoldSeconds * 1000L, $"FIRE  ~{_spread.Stacks:N0}");
            }
            else if (_build is { Legacy: true } && Math.Abs(duration - 1.485f) < .01f &&
                _fit.Observe(now,e.Id,rate,gain.Value,full.Value))
            {
                _sampled.Add(e.Id);
                _label = new(area, now + options.FireHoldSeconds * 1000L, _fit.Label());
            }
            else if (options.FireRelative && _build is { Legacy: false })
            {
                _sampled.Add(e.Id);
                if (_relative.Observe(now,rate,gain.Value,full.Value,duration) is int index)
                    _label = new(area, now + options.FireHoldSeconds * 1000L, $"FIRE  R{index:N0}");
            }
        }
        if (best > 0)
        {
            _fit.Clear();
            _relative.Clear();
            _spread.Reset(best,now);
            _label = new(area, now + options.FireHoldSeconds * 1000L, $"FIRE  ≈{best:N0}");
        }
        if (_seen.Count + _sampled.Count > 16384) Reset();
    }
}
