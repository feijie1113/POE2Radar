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
    private readonly HashSet<uint> _sampled = new();
    private readonly Dictionary<uint, (long Seen, int? Decay)> _alive = new();
    private readonly Poe2Live.FireTables _player = new(), _target = new();
    private long _next, _checkBuild, _lastTick;
    private int? _previousGain;
    private bool _matched;
    private nint _playerAddress;
    private sealed record Label(uint Area, long Until, string Text);
    private volatile Label? _label;

    internal string? Text(uint area, long now) =>
        _label is { } l && l.Area == area && now < l.Until ? l.Text : null;

    internal void Reset()
    {
        _label = null;
        _fit.Clear();
        _alive.Clear();
        _sampled.Clear();
        _next = _checkBuild = _lastTick = 0;
        _matched = false;
        _previousGain = null;
        _playerAddress = 0;
    }

    private static int? Stat(int[] pairs, int id)
    {
        for (int i = 0; i + 1 < pairs.Length; i += 2)
            if (pairs[i] == id) return pairs[i + 1];
        return null;
    }

    internal static bool Profile(int[] skill, int[] player) =>
        Stat(skill, 20421) == 75800 && Stat(skill, 20426) == 1485 &&
        Stat(skill, 18735) == 30 && Stat(skill, 27662) == 121 &&
        Stat(skill, 17538) == 150 && Stat(player, 12181) == 1 &&
        Stat(player, 9358) == 97 && Stat(player, 201) == -67 &&
        Stat(player, 17453) is int g && Stat(skill, 17453) == g + 44;

    internal static int? Rate(int[] pairs) =>
        Stat(pairs, 1787) == 1 && Stat(pairs, 3157) is int rate && rate > 0 &&
        Stat(pairs, 18890) == rate && Stat(pairs, 302) is null or 0 &&
        Stat(pairs, 3499) is null or 0 && Stat(pairs, 2007) is null or 0 ? rate : null;

    internal void Tick(Poe2Live game, List<Poe2Live.EntityDot> entities, Point player, nint address,
        uint area, long now, DiagnosticSettings options)
    {
        if (_playerAddress != address || now - _lastTick > 1500) Reset();
        _playerAddress = address;
        _lastTick = now;
        if (!options.ShowFireEstimate)
        {
            if (_matched || _label != null) Reset();
            return;
        }
        if (!_matched && now < _checkBuild) return;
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
                _matched = skills?.Any(s => s.Pairs != null && Profile(s.Pairs, _player.Dynamic)) == true;
                if (!_matched)
                {
                    _fit.Clear();
                    _alive.Clear();
                    _sampled.Clear();
                    _previousGain = null;
                    _label = null;
                    return;
                }
            }
        }
        if (!_matched) return;
        // In both recordings the skill's gain tracked player stat 17453 + 44.
        // On a simultaneous buff change, the application used the preceding sample.
        int? current = Stat(_player.Dynamic, 17453) + 44;
        int? gain = _previousGain ?? current;
        _previousGain = current;
        int? full = Stat(_player.Dynamic, 572);
        int liveBudget = 40, finalBudget = 40;
        foreach (var e in entities)
        {
            if (e.Category != Poe2Live.EntityCategory.Monster || e.IsFriendly || e.Address == 0 ||
                e.Rarity == Poe2Live.Rarity.Unique || Point.DistanceSquared(player, e.Grid) > 40000) continue;
            var previous = _alive.GetValueOrDefault(e.Id);
            if (e.IsAlive)
            {
                _alive[e.Id] = (now, e.CurrentDecay);
                if (!poll || _sampled.Contains(e.Id) || liveBudget-- <= 0) continue;
            }
            else
            {
                // Death, stats and effects may arrive on separate frames. Retry only
                // recently living targets, never pre-existing corpses on entering an area.
                if (previous.Seen == 0 || now - previous.Seen > 200)
                {
                    _alive.Remove(e.Id);
                    continue;
                }
                if (_sampled.Contains(e.Id) || finalBudget-- <= 0) continue;
            }
            if (_sampled.Contains(e.Id) || gain == null || full == null) continue;
            game.SampleFire(e, _target);
            if (Rate(_target.Dynamic) is not int rate) continue;
            var effects = game.ReadFireEffects(e);
            if (effects.State != "ok" || !effects.Effects.Any(x => x.Kind == "ignited" &&
                x.SourceId == self.Id && x.Duration is float duration && Math.Abs(duration - 1.485f) < .01f)) continue;
            if (_fit.Observe(now, e.Id, rate, gain.Value, full.Value))
            {
                _sampled.Add(e.Id);
                int? consumed = now - previous.Seen <= 200 && Stat(_target.Dynamic, 27467) == 0
                    ? previous.Decay : null;
                _label = new(area, now + options.FireHoldSeconds * 1000L,
                    _fit.Label(consumed));
            }
        }
        if (_alive.Count + _sampled.Count > 16384) Reset();
    }
}
