using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using System.Text.Json;

namespace POE2Radar.Overlay;

internal sealed partial class IgniteSample
{
    private DiagnosticSettings _options = new();
    private HashSet<int> _ids = [];
    private readonly Dictionary<nint, int> _instances = new();
    private readonly Dictionary<string, string> _seen = new();
    private readonly Dictionary<int, Poe2Live.DiagnosticSkill> _skills = new();
    private long _nextDetail, _nextArea;
    private int _monsterMiss, _groundMiss, _effectMiss, _terminalMiss, _noStats, _badEffects;

    internal void Configure(DiagnosticSettings options, long now)
    {
        if (ReferenceEquals(options, _options)) return;
        options.Validate();
        _options = options;
        _ids = options.StatIds.ToHashSet();
        if (_output == null) return;
        // A new segment is a fresh baseline, not a new ignition or a disappearance.
        Write(new { type = "config", ms = now - _start, options });
        ResetSnapshots(now);
    }

    private void ResetSnapshots(long now)
    {
        _tables.Clear();
        _statusDue.Clear();
        _visibleGround.Clear();
        _known.Clear();
        _dead.Clear();
        _last.Clear();
        _ground.Clear();
        _seen.Clear();
        _skills.Clear();
        _next = _nextGround = _nextArea = _nextDetail = now;
    }

    internal int[]? SelectPairs(int[]? pairs)
    {
        if (pairs == null || _ids.Count == 0) return pairs;
        var result = new List<int>();
        for (int i = 0; i + 1 < pairs.Length; i += 2)
            if (_ids.Contains(pairs[i])) { result.Add(pairs[i]); result.Add(pairs[i+1]); }
        return result.ToArray();
    }

    private int Instance(nint ptr)
    {
        if (!_instances.TryGetValue(ptr, out int number))
            _instances[ptr] = number = _instances.Count + 1;
        return number;
    }

    private Poe2Live.EffectSample? Effects(Poe2Live game, Poe2Live.EntityDot entity)
    {
        if (!_options.CaptureEffects) return null;
        var sample = game.ReadFireEffects(entity, true, Instance);
        if (sample.State is not ("ok" or "empty" or "absent")) _badEffects++;
        if (_options.EffectNames.Length != 0)
            sample.Effects.RemoveAll(e => !DiagnosticSettings.Match(e.Kind, _options.EffectNames));
        return sample;
    }

    private void Changed<T>(long ms, string type, uint id, T data)
    {
        var key = type + "/" + id;
        var json = JsonSerializer.Serialize(data);
        if (_seen.GetValueOrDefault(key) == json) return;
        _seen[key] = json;
        Write(new { type, ms, id, data });
    }

    private void Health(Poe2Live game, Poe2Live.EntityDot e, long ms)
    {
        if (!_options.CaptureVitals) return;
        var shield = game.DiagnosticShield(e.Address);
        Changed(ms, "vitals", e.Id, new { e.HpCur, e.HpMax, es = shield.Current, esMax = shield.Max });
    }

    private void Detail(Poe2Live game, nint area, Poe2Live.EntityDot self, long now)
    {
        var o = _options;
        long ms = now - _start;
        if (o.AreaStats && now >= _nextArea)
        {
            _nextArea = now + 1000;
            var a = game.DiagnosticArea(area);
            Changed(ms, "area", 0, new { code = game.AreaCode(area), level = game.AreaLevel(area),
                areaPairs = SelectPairs(a.Area), mapPairs = SelectPairs(a.Map) });
        }
        if (now < _nextDetail || self.Address == 0) return;
        _nextDetail = now + o.DetailMs;
        if (o.PlayerStats)
        {
            Observe(game, now, self, "player");
            if (o.CaptureEffects) Changed(ms, "playerEffects", self.Id, Effects(game, self));
            if (o.CaptureVitals) Changed(ms, "playerVitals", self.Id, game.PlayerVitals(self.Address));
        }
        if (!o.SkillStats && !o.DeployedEntities) return;
        var actor = game.DiagnosticActor(self.Address, o.SkillStats, o.DeployedEntities,
            name => DiagnosticSettings.Match(name, o.SkillNames));
        if (o.DeployedEntities) Changed(ms, "deployed", self.Id, actor.Deployed);
        if (!o.SkillStats) return;
        Changed(ms, "skillList", self.Id, new { actor.Invalid, slots = actor.Skills?.Select(s => s.Slot).ToArray() });
        if (actor.Skills == null) { _skills.Clear(); return; }
        foreach (int slot in _skills.Keys.Except(actor.Skills.Select(s => s.Slot)).ToArray()) _skills.Remove(slot);
        foreach (var skill in actor.Skills)
        {
            var snapshot = skill with { Pairs = SelectPairs(skill.Pairs) };
            if (_skills.TryGetValue(skill.Slot, out var old) &&
                (old with { Pairs = snapshot.Pairs }) == snapshot &&
                (old.Pairs == null || snapshot.Pairs == null ? old.Pairs == snapshot.Pairs :
                    old.Pairs.AsSpan().SequenceEqual(snapshot.Pairs))) continue;
            _skills[skill.Slot] = snapshot;
            Write(new { type = "skill", ms, id = self.Id, data = snapshot });
        }
    }
}
