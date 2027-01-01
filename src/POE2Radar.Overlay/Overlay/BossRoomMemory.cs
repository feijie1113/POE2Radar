using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

internal sealed class BossRoomMemory
{
    private (nint Area,uint Hash) _zone;
    private bool _entered, _killed;

    internal Poe2Live.BossFloor? Update(nint area, uint hash, Poe2Live.BossFloor? floor,
        Vec player, IReadOnlyList<Poe2Live.EntityDot> entities, TerrainSettings settings)
    {
        if (_zone != (area,hash))
        {
            _zone = (area,hash);
            _entered = _killed = false;
        }
        if (floor == null) return null;
        _entered |= floor.Contains((int)player.X,(int)player.Y);
        if (!_killed)
            foreach (var e in entities)
            {
                if (e.Category != Poe2Live.EntityCategory.Monster || e.Rarity != Poe2Live.Rarity.Unique ||
                    e.HpMax <= 0 || e.HpCur != 0 || e.IsFriendly) continue;
                if (!e.ModList.Any(m => m.StartsWith("MonsterMapBoss",StringComparison.OrdinalIgnoreCase)) &&
                    !(floor.Contains((int)e.Grid.X,(int)e.Grid.Y) &&
                      e.Metadata.Contains("BossMap",StringComparison.OrdinalIgnoreCase))) continue;
                _killed = true;
                break;
            }
        return (_entered && settings.BossRoomHideAfterEntry) || (_killed && settings.BossRoomHideAfterKill)
            ? null : floor;
    }
}
