# POE2Radar

An external, read-only **map/radar overlay for Path of Exile 2**.

It attaches to the PoE2 client, reads game state directly out of process memory (no injection, no
hooks), and draws a terrain + entity overlay on top of the game's map.

> ⚠️ Reading game memory carries account risk. This build does not send gameplay inputs.
> See the [third-party policy](https://www.pathofexile.com/developer/docs).

## 點燃診斷（預設關閉）

遊戲在前景時按小鍵盤 0（Num Lock 開啟，按鍵未另行綁定）開始，再按一次結束。畫面上方顯示 FIRE REC，切換區域或錄滿 90 秒自動結束。只記錄附近最多 40 隻存活敵人的狀態變化。每次取樣相隔至少 45 毫秒，短暫出現的狀態可能漏掉。

記錄位於 %LOCALAPPDATA%/POE2Radar/diagnostics/ignite-*.jsonl。Dynamic 和 Item 分別記錄兩份屬性表，請勿相加。BaseFire、Chaos、Combined 為候選點燃數值，Dot、ExtraDot 為持續傷害對照。空值表示未讀到，非零值也需實測確認。資料不含血量、角色名稱或記憶體位址，不上傳。

第二版採樣（ignite-v2）另記錄點燃狀態來源、計時、階段、層數及原始效果欄位，並比對可見實體中的油地、地火及來源候選。FromOil 是油地來源候選，Effectiveness 尚未證實代表傷害。每輪最多檢查 10 個目標的狀態和 16 個候選物件。未出現記錄無法排除客戶端另有資料，或效果在採樣前已結束。

## 自訂圖示

將 SVG 放進雷達旁的 icons 資料夾，F12 選擇器和預覽會在約兩秒內更新。標記規則的 shape 使用檔名（不含副檔名）。同名檔案可覆寫內建圖示，刪除後恢復內建版本。刪除自訂圖示前，先改掉引用它的規則。換目錄安裝請一併帶走自訂 SVG。炸彈 Bomb 已內建。

使用單色填滿路徑（svg 的 viewBox 和 path 的 d，檔案上限 256 KiB）。顏色與大小由標記規則控制。請先將文字、描邊和變形轉換成路徑。讀取失敗時會保留記憶體中最後有效的圖示。

## F12 配置編輯

開啟雷達後按 F12，選「配置編輯」，從清單選檔。直接修改 JSON，按「校驗」檢查，按 Ctrl+S 或「儲存並套用」生效。「還原上一版」只復原選中的檔案。按「重新載入」可讀取外部修改。不要刪除其他欄位。

右側方形示例地圖會隨輸入更新，使用目前的標記規則和圖示。可切換亮背景、關閉示例名稱看實際標籤、取消自動置中查看縮放與位移。編輯換界石時另有範例分數。草稿未儲存前不影響雷達，格式錯誤時保留上次有效預覽。

| 檔案 | 調整內容 |
| --- | --- |
| markers.json | summoningCircle 為召喚法陣，checkpoint 為記錄點。size 控制大小，activeColor 與 usedColor 控制顏色。rules 由上往下比對，新增玩法可沿用現有規則，須有雷達能讀到的實體。 |
| terrain.json | outlinePreset 0 自訂、1 深色、2 亮黃、3 跑馬燈。rainbowStepMs 是每色毫秒數，包含漸變。 |
| display.json | offX、offY、scaleMul、radarMapOpacity、mapFontSize 以及地形、分層與腐蝕顯示。 |
| hotkeys.json | bindings 採 Windows 虛擬鍵碼。固定的小鍵盤校準鍵保留，expedition 用鍵名。 |
| waystones.json | yieldRules 為純收益權重和顏色，profiles 為自訂方案，active 從 0 開始。 |

雷達每 650 毫秒檢查一次 config 資料夾中的這五個檔案。舊有面板與快捷鍵的已儲存改動會同步寫回。若外部檔案有誤，雷達保留有效值並暫停覆寫該檔，請到編輯頁修正或還原。每個檔案保留一份 .bak。遇到其他編輯已先儲存的提示，先複製草稿，再重新載入。

首次從舊版升級請沿用原有 config 資料夾。新版會另外在 %LOCALAPPDATA%/POE2Radar/profiles 保留這五份設定，新安裝目錄第一次啟動時自動沿用。現有安裝優先使用自己的設定。指定 POE2RADAR_CONFIG_DIR 的獨立環境不共用這份副本。

## Features

- **Summoning circles** — a three-node gold triangle marks an available circle. Violet marks the
  last observed used state. A reactivated circle turns gold again when the controller updates.
- **Atlas inventory** — waystone scores stay visible when the backpack is open over the Atlas.

- **Yield scores** (default) — show 0–19 in gray, 20–39 in blue, 40+ in green, 50+ in purple and 60+ in gold.
  Ctrl+C shows the score even below 40. No difficulty penalties. Turn off 使用純收益評分
  to restore the saved custom profile. These are selection points, not measured profit.
  One vote per attribute recommended for waystones in each strategy, counting up to three
  priorities per strategy. A typical roll earns 2.5 points per vote, normalized to 10 for four votes.
  The 40-point threshold corresponds to four typical top-priority rolls.
  - [General crafting and roll sizes](https://guides.craftman.dev/poe2/1.0/knowledge/waystone-and-tablet-crafting/) — item rarity, monster rarity, effectiveness.
  - [Expedition](https://exilesbase.com/poe2/atlas/fubgun-full-expedition-juicing-yWVl8pUwjv) — effectiveness, monster rarity, item rarity.
  - [Abyss](https://exilesbase.com/blog/poe2-abyss-farm-1-0) — monster rarity.
  - [Abyss 170-map report](https://poexile.com/news/2026-12-27-misoxshiru-abyss-170-maps/) — effectiveness and item rarity.
  - [Breach farming](https://exilesbase.com/blog/poe2-breach-farm-1-0) — effectiveness, pack size and monster rarity.
  - Base rolls use medians from the crafting table, excluding the separate additional rare modifier.
    Per percentage point, effectiveness 10/14, monster rarity 10/19, item rarity 7.5/13,
    pack size 2.5/8. Waystone sustain is excluded from general loot scoring.
- **Waystone scoring** — F12 → 地圖石 → 複製方案 → 載入黑武僧範例 → 儲存並套用.
  Edit the five weights per percentage point, optional one-time keyword adjustments and color
  thresholds. Scores round to 0–999. Blank text restores keyword badges. The F12 preview and Ctrl+C
  use copied totals. Batch checks reconstruct known rolls and use translated lines and supported
  aliases, so custom wording can differ. These are preferences, not predicted drop rates.
- **Waystone batch check** — visible backpack and stash slots are marked automatically using the active
  F12 → 地圖石 profile. Red X takes priority over amber ! and green +. Gray . means no match and ?
  means unreadable or unidentified. Checks use English mod lines and common Traditional Chinese
  keywords. Custom text may not match, and a preferred roll does not imply safety.
- **Waystones** — in game, hover a waystone and press Ctrl+C. A seven-second panel lists matching
  avoid, warning and preferred keywords. Only new copies after the in-game shortcut are checked. Copies with no owner window are accepted, but known foreign windows are rejected.
  Nothing is sent to the game. Open F12 → 地圖石 to edit the four starter profiles or clone one.
  Use one literal substring per line in your client language. Paste item text in the preview to verify
  the wording and press 儲存並套用. Examples are Traditional Chinese and are not exhaustive.
  Paste the generated search into a waystone stash tab to exclude blocked terms, optionally requiring
  any or all preferred terms. Warnings never filter items out. Check for search-box truncation.

- **Independent radar map** — toggled with **F2** by default; draws a player-centered walkable-terrain
  mask + entity dots whether or not the in-game map is open. Its scale and offset ignore the game's map controls.
- **Entity radar** — alive enemies (red), NPCs, chests, area transitions, other players, and
  **POIs** (anything the game flags with a minimap icon) shown with a ring. Optional world-space
  **HP bars** over monsters. Enable **Distant entities** in Settings to experiment with the
  sleeping entity map for far monsters, chests and Abyss markers.
  **Remember Abyss markers** retains observed locations and completion for the current area.
- **Tile landmarks** — static features pulled from terrain tile data (boss arenas, area
  transitions, …), shown the moment you enter an area, with community-curated friendly names.
  Campaign coverage includes Acts 5–6 using data extracted from the installed game, with precise
  tile anchors, batched terrain reads and live minimap-icon matching.
  Optional **Room landmarks** uses AreaGraph room geometry for additional campaign targets.
  **Community landmarks** adds area-scoped tile aliases and live entity targets, with optional
  auto-selection on area entry. **Partial navigation routes** guide to the nearest reachable cell.
  Static markers snap to nearby walkable terrain, confirmed room targets take precedence over
  decorative alternatives, and objective markers update as their matching live entities are discovered or completed.
- **Atlas overlay** — highlights maps and content, including Deadly Map Boss, Citadels and
  Conquerors castles, usable Recruitment Outposts and the player hideout. Routes start from
  accessible maps. Castle and outpost matches use live area codes and state. Batched reads and
  bounded canvas scans reduce memory-read load during Atlas panning.
- **Currency Exchange** — shows stock and a whole-lot fill estimate in the game's
  **I Want / I Have** order. Empty reverse markets are supported.
- **Loot values** — prices dropped items from poe.ninja and draws the value on the drop / its loot
  tag, including revealing what **unidentified uniques** are. Unique variants use their base type
  when available; thin supply is flagged with `?`. Filter by category and value floor. Optional
  **Gear inspection** shows item level, socket count and explicit-mod count for hovered gear.
  The Item Value tab also offers optional vendor/stash highlights, local rare gear build-fit
  hints, and currency-relative colors. Traditional Chinese item names match English market entries.
  Optional **Stash & Inventory Value** shows per-stack estimated value, totals and top items for
  the visible open stash tab and backpack. Partial scans are indicated in the panel.
- **League reward values** — prices Ritual rewards, War Spoils and War Provisions by stack total,
  including Forgemarks and Bloodmarks through poe.ninja. Expedition monolith and Runeforge pricing
  uses the recovered 1.0 rune layout. The **Monolith Rewards** switch controls the feature;
  saved settings are respected. Unresolved anchors produce no recipe predictions.
- **Expedition planner** — enable the Expedition dashboard tab before placing explosives. Search for
  a route across runic markers, chests, remnants, Logbook caves/bosses and priced monoliths, using
  the detected explosive count and placement geometry. Select the remnant hazards your build must
  avoid. The overlay draws the resulting numbered suggestions and blast circles for manual placement.
  NumPad 5 calculates a route during an eligible encounter by default (configurable in the Expedition tab).
- **Battlefield advisor** — enable in Settings for experimental Conquerors placement suggestions
  based on troop traits and enemy resistances. The overlay displays suggested front/back lanes and
  siege reservation. Troop placement is performed manually in game.
- **Trial of the Sekhemas** — experimental floor-route suggestions based on the room graph, rewards,
  afflictions and observed honour. Choose Balanced, Preserve honour, Rewards or No-hit in Settings.
  Revealed room types are labelled directly on the trial map and recommended paths distinguish
  revealed rooms from the provisional route through unrevealed rooms. The radar labels crystals,
  levers, trial doors, portals and 134 confirmed reward caches, and draws a terrain route to a nearby
  crystal or lever when a complete route is available. Floor-map geometry and room data
  were verified in a live first-floor trial; later floors and resource counters still need validation.
- **Monster threat detection** — flags dangerous rare/magic monster mods and auras. Combine
  multiple mod terms with `+` (all required) and commas (any alternative). The Rules tab also has
  a visual AND/OR builder with searchable English names.
- **Navigation** — pick any landmark, POI, or entity as a destination and the overlay draws a
  smoothed A* route to it: on the independent radar when it's open, or as waypoints on the world ground
  when it's closed. Multi-select (each route its own color). Auto-nav patterns (e.g. the expedition
  encounter) re-acquire their target automatically in each new zone.
  Optional **Campaign Auto-Radar** selects routes to exits, bosses, waypoints, checkpoints,
  quest rewards and league mechanics by category. Configure it in the navigation widget or the
  dashboard. F4 clears selections and pauses automatic selection in this instance. Toggle Auto-Radar to resume.
- **Customizable icons & display rules** — per-rule icon shape/color/size/opacity, editable live in
  the dashboard; drop your own `*.svg` into the `icons/` folder next to the exe to add or override
  any icon. Normal and magic chest icons have optional individual styles.
- **Highest Decay** (F12 → Settings, on by default) marks the projected enemy with the highest
  positive CurrentDecay. No hover or enabled HP bars needed. Unavailable values stay hidden.
  The label shows one monster's value, excluding nearby explosions. Detonation is manual.
  Based on [DecayForDummies](https://github.com/Daxtoni/DecayForDummies/tree/17cfca8e256982da31038025a8efba97ef28f42a)
  and [GameHelper2](https://github.com/Gordin/GameHelper2/tree/245f747b13bcdae81408d6308bb6602005e54609)
  field definitions. Neither package is required. Recheck stat compatibility after client patches.
- Automatic flasks are disabled in this build, including for previously enabled profiles.
- **Web dashboard** (**F12** opens the active local port, normally 7777 with automatic fallback) — a local control panel: a
  searchable list of every entity/landmark you can click to navigate to, plus settings tabs (radar
  display + icon styling, monster HP bars, atlas tracking, loot-value pricing/league, monster-mod
  rules, Decay marker). Served same-origin only; setting/navigation writes are loopback-gated.
  Read endpoints: `GET /state`, `/entities`, `/landmarks`, `/api/icons`.

## Download (no build required)

Grab the latest **`POE2Radar-vX.Y.Z.N-win-x64.zip`** from the
[Releases page](https://github.com/feijie1113/POE2Radar/releases), unzip, and run `POE2Radar.Overlay.exe`
**as Administrator** (reading another process's memory requires it) before or after launching PoE2.
When the game exits, the overlay hides and waits in the tray. It checks every two seconds and
reconnects once your character enters a zone. Use tray Exit or Ctrl+C to quit while waiting.
An explicit --pid targets only that process and disables automatic reconnection.
The build is self-contained — no .NET install needed.

Notes:
- Windows SmartScreen may warn about an unsigned exe (expected for a community tool) — "More info →
  Run anyway".
- Antivirus may flag it because it reads game memory and (optionally) sends keystrokes; that's
  inherent to what the tool does.

## Fork releases

The first three numbers track the upstream release. The fourth starts at 1 and increases
numerically for each custom release on that base. GitHub Actions tests changes, builds the
Windows x64 ZIP, and publishes it only for a matching release tag on main.
Upstream changes are reviewed and merged on request.

## Build from source

Requires the **.NET 10 SDK**, Windows x64.

```
dotnet build POE2Radar.slnx
# launch with PoE2 already running and you in a zone:
src\POE2Radar.Overlay\bin\Debug\net10.0-windows\POE2Radar.Overlay.exe
```

Reading another process generally requires running the overlay **as Administrator**.

To **exit**: right-click the **POE2Radar system-tray icon → Exit**, or press **F9** by default (or close the
console window).

Hotkeys default to **F2** toggle the independent radar map, **F3** add the nearest route target,
**F4** clear routes, **F5** toggle current layer / full map, **F9** quit, **F10** inspect an Atlas tile, and
**F12** open the dashboard. They can be edited in the dashboard's Settings tab; duplicate assignments are rejected and accepted changes apply immediately. Expedition planning uses NumPad 5 by default. The radar map
stays centered and ignores the in-game map toggle, zoom, and pan; dashboard calibration defaults to
0.5 scale and zero offset, using a fixed reference zoom to preserve the prior projection size.
On first upgrade, an unchanged F5/F6/F7 trio moves to F2/F3/F4 if all three are free.
Custom bindings stay in place. The dashboard is localized in Traditional Chinese.
By default, the radar shows only the walkable region connected to the player. Stairs and
teleports switch regions automatically. With the game focused and radar visible, press
**F5** to restore the entire map and its markers at the same scale and position. Press
again to return. Settings saves the mode and lets you rebind the shortcut. If F5 was
already in use, check the assigned key in Settings. The game map is unaffected.
Radar-map opacity is adjustable in the dashboard (default 100%).
With Num Lock on and the game focused, NumPad 8/4/6/2 moves the map by 20 px per press;
NumPad 7/9 changes opacity by 5%, and NumPad 1/3 changes scale by 0.05 per press. Hold for 350 ms to repeat every 100 ms.
Tap NumPad Multiply (*) to cycle just the outline from your configured color (default cyan) to dark navy for bright ground,
then bright yellow for dark ground, then rainbow, then back. NumPad + and - are left to the game.
In F12 → Settings → Rainbow outline, select a swatch and drag on the 360° wheel. Adjust brightness or type
a hex color. Add or remove colors (1–24), or restore the six bright defaults. Changes save automatically. Each color holds for 0.8 seconds, then blends for 0.2 seconds.
With the radar visible, tap NumPad Divide (/) to freeze the current rainbow color, even mid-blend. Tap it again to resume.
The preset is saved. Switching away and back or restarting the app clears the freeze. Holding either key
only switches once.
At startup the custom build checks the original author's latest GitHub release once (4-second timeout).
It only shows a notice in the F12 Settings page when the author is ahead; it never downloads or installs updates.

## Architecture

Three projects:

- `src/POE2Radar.Core` — memory plumbing (`OpenProcess` + `ReadProcessMemory`), the PoE2 offset
  table (`Game/Poe2Offsets.cs`), and the live read layer (`Game/Poe2Live.cs`).
- `src/POE2Radar.Overlay` — the radar `.exe`: attaches, AOB-resolves the game roots, runs the tick
  loop, renders the Direct2D overlay, and serves the API.
- `src/POE2Radar.Research` — dev-time offset discovery/validation tools (AOB scan, HP value-scan,
  entity/tile/UI probes, an area-change watcher). Never linked into the overlay binary.

## Offsets & patches

See the [patch notes](docs/poe2-1.0-recovery.md) for Steam build `27464856`, including live
Atlas, exchange and hover checks, plus the original launch recovery procedure.

PoE2 memory offsets drift with game patches. Validated offsets live in `Game/Poe2Offsets.cs`
(each marked `✓` when confirmed live). After a patch that breaks reads, use the `POE2Radar.Research`
probes to re-discover them. There is no live oracle for PoE2, so validation is value-scan / manual.

## Credits

Memory-layout research and the AOB approach draw heavily on the open-source **GameHelper2** project
(its `GameOffsets` were the starting reference for PoE2's struct shapes). GameHelper2 is not
redistributed here; only independently re-validated offset values are recorded in this repo.

The 1.0 campaign tile additions draw on [mooltik's poe2-helper](https://github.com/mooltik/poe2-helper)
(MIT). The [external-tool review](docs/external-tool-review-2026-12-20.md) records catalog sources,
release verification, coverage gaps and follow-up research.

The [local campaign data pipeline](docs/campaign-data-pipeline.md) documents extraction from the
installed game, exact terrain anchors, generated POIs and regeneration after a client patch.

Community contributions include davidgao93's [Expedition planner](https://github.com/Sikaka/POE2Radar/pull/27),
[Atlas performance, shrine, Expedition and stash valuation improvements](https://github.com/Sikaka/POE2Radar/pull/30),
Sunkyoku's [radar target catalog](https://github.com/Sikaka/POE2Radar/pull/15),
[mod rule builder](https://github.com/Sikaka/POE2Radar/pull/16) and [item highlights](https://github.com/Sikaka/POE2Radar/pull/17),
and xmrea / shanhq96's [Abyss, pricing and rare gear improvements](https://github.com/Sikaka/POE2Radar/pull/25).

## License

MIT — see [LICENSE](LICENSE).
