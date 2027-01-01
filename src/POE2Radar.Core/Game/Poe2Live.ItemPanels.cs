using System.Diagnostics;

namespace POE2Radar.Core.Game;

public sealed partial class Poe2Live
{
    public readonly record struct ItemModInfo(string ModId, IReadOnlyList<int> Values, IReadOnlyList<string> TranslatedLines, AffixKind Kind = AffixKind.Explicit);
    public readonly record struct ItemDetails(nint ItemAddr, Rarity Rarity, bool Identified, string Metadata,
        string? BaseName, int Sockets, IReadOnlyList<ItemModInfo> Mods, string? Art = null, int Stack = 1, int? Level = null, bool? Corrupted = null, bool Complete = true);
    public readonly record struct UiItemSlot(UiItemPanelKind Panel, nint Element, ItemDetails Item, float X, float Y, float W, float H, bool InViewport = true, int? Column = null, int? Row = null);
    public static bool IsTablet(string metadata) => metadata.StartsWith("Metadata/Items/TowerAugment/", StringComparison.Ordinal);
    public static bool IsWaystone(string metadata, string? name)
    {
        if (!metadata.StartsWith("Metadata/Items/", StringComparison.OrdinalIgnoreCase)) return false;
        const string key = "Metadata/Items/Maps/MapKeyTier";
        if (metadata.StartsWith(key, StringComparison.OrdinalIgnoreCase) &&
            metadata.Length > key.Length && char.IsAsciiDigit(metadata[key.Length])) return true;
        if (metadata.StartsWith("Metadata/Items/Maps/MapWorlds", StringComparison.OrdinalIgnoreCase) ||
            metadata.StartsWith("Metadata/Items/Maps/Waystone", StringComparison.OrdinalIgnoreCase) ||
            metadata.StartsWith("Metadata/Items/Waystones/", StringComparison.OrdinalIgnoreCase)) return true;
        if (name == null) return false;
        int i = name.IndexOfAny(['(', '（']);
        return (i < 0 ? name : name[..i]).Trim() is "換界石" or "换界石" or "引路石" or "地图石" or "地圖石" or "Waystone";
    }

    public sealed record ItemPanelScan(IReadOnlyList<UiItemSlot> Slots, bool Complete);

    // Reuse the shared current item-slot offsets and inspection reader (PR #17).
    public IReadOnlyList<UiItemSlot> ReadOpenItemPanels(nint inGameState, float winW, float winH, CancellationToken ct = default)
        => ScanOpenItemPanels(inGameState, winW, winH, false, false, true, ct).Slots;

    public ItemPanelScan ScanOpenItemPanels(nint inGameState, float winW, float winH, bool valuation,
        bool includeInventory, bool inspectMods, CancellationToken ct = default, bool inspectWaystones = false)
    {
        var root = Ptr(inGameState + Poe2.InGameState.UiRoot);
        if (root == 0 || winW <= 0 || winH <= 0) return new([], false);
        var watch = Stopwatch.StartNew();
        var maxSlots = valuation ? 1024 : 256;
        var complete = true;
        var queue = new Queue<nint>();
        var visited = new HashSet<nint>();
        var texts = new Dictionary<nint, string>();
        var children = new Dictionary<nint, List<nint>>();
        var slots = new Dictionary<nint, List<(nint Element, nint Item)>>();
        var visibleElements = new List<nint>();
        queue.Enqueue(root);
        while (queue.Count > 0 && visited.Count < 6000 && watch.ElapsedMilliseconds < 250 && !ct.IsCancellationRequested)
        {
            var el = queue.Dequeue();
            if (el == 0 || !visited.Add(el)) continue;
            if (el != root && (Ptr(el + Poe2.UiElement.Self) != el || !IsVisible(el))) continue;
            if (el != root) visibleElements.Add(el);
            var text = ReadStdWString(el + Poe2.UiElement.Text).Trim();
            if (text.Length is > 0 and <= 80) texts[el] = text;
            if (!ChildSpan(el, out var first, out var count)) continue;
            if (count > (valuation ? 1024 : 512)) { complete = false; continue; }
            var kids = children[el] = new List<nint>((int)count);
            for (var i = 0; i < count; i++)
            {
                if (queue.Count >= 6000) { complete = false; break; }
                var child = Ptr(first + (nint)(i * 8));
                if (child == 0) continue;
                kids.Add(child);
                queue.Enqueue(child);
            }
        }
        // Most scans run while gameplay UI alone is open. Skip the item-offset probes in that case.
        complete &= queue.Count == 0 && !ct.IsCancellationRequested;
        if (!texts.Values.Any(text => UiItemPanelClassifier.IsPotentialPanelLabel(text, includeInventory))) return new([], complete);
        foreach (var el in visibleElements)
        {
            if (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 300) { complete = false; break; }
            var item = TileItem(el);
            if (item == 0) continue;
            var parent = Ptr(el + Poe2.UiElement.Parent);
            if (parent == 0) continue;
            if (!slots.TryGetValue(parent, out var items)) slots[parent] = items = new();
            items.Add((el, item));
        }

        bool stashWindow = inspectWaystones && texts.Any(t => UiItemPanelClassifier.StashTitle(t.Value) &&
            TryUiElementRect(t.Key,winW,winH,out var titleX,out var titleY,out _,out _) &&
            titleX >= 0 && titleX < winW * .48f && titleY >= 0 && titleY < winH * .25f);
        var result = new List<UiItemSlot>();
        var itemCache = new Dictionary<nint, ItemDetails>();
        var viewportCache = new Dictionary<nint, (bool Ok, float X, float Y, float W, float H, nint Parent)>();
        foreach (var (grid, group) in slots)
        {
            if (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 400 || result.Count >= maxSlots) { complete = false; break; }
            var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cur = grid;
            for (var up = 0; cur != 0 && cur != root && up < 6; cur = Ptr(cur + Poe2.UiElement.Parent), up++)
            {
                if (texts.TryGetValue(cur, out var own)) labels.Add(own);
                if (!children.TryGetValue(cur, out var kids)) continue;
                foreach (var child in kids)
                {
                    if (texts.TryGetValue(child, out var label)) labels.Add(label);
                    if (children.TryGetValue(child, out var grandkids))
                        foreach (var g in grandkids)
                            if (texts.TryGetValue(g, out var caption)) labels.Add(caption);
                }
            }
            if (labels.Count == 0 && !stashWindow) continue;
            var rects = new List<(nint Element, nint Item, float X, float Y, float W, float H)>();
            foreach (var (el, item) in group.Take(maxSlots))
            {
                if (valuation && (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 400)) { complete = false; break; }
                if (TryUiElementRect(el, winW, winH, out var x, out var y, out var w, out var h) &&
                    float.IsFinite(w) && float.IsFinite(h) && w > 2 && h > 2 &&
                    x >= 0 && y >= 0 && x + w <= winW && y + h <= winH)
                    rects.Add((el, item, x, y, w, h));
            }
            if (rects.Count == 0) continue;
            var left = rects.Min(r => r.X);
            var top = rects.Min(r => r.Y);
            var width = rects.Max(r => r.X + r.W) - left;
            var height = rects.Max(r => r.Y + r.H) - top;
            var inventoryGrid = includeInventory && left >= winW * 0.48f &&
                TryUiElementRect(grid, winW, winH, out _, out _, out var gw, out var gh) &&
                gw * gh >= rects.Max(r => r.W * r.H) * 3f;
            var kind = UiItemPanelClassifier.Classify(labels.ToArray(), left, top, width, height, rects.Count, winW, winH, inventoryGrid, stashWindow);
            if (kind == UiItemPanelKind.Unknown) continue;
            var hasGrid = TryUiElementRect(grid,winW,winH,out var gx,out var gy,out var gridWidth,out var gridHeight);
            foreach (var r in rects)
            {
                if (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 400 || result.Count >= maxSlots) { complete = false; break; }
                var inViewport = (!valuation && !inspectWaystones) || kind == UiItemPanelKind.Npc ||
                    SlotCenterVisible(r.Element, root, r.X + r.W / 2f, r.Y + r.H / 2f, r.W * r.H, winW, winH, viewportCache);
                if (!inViewport && !inspectMods) continue;
                if (!itemCache.TryGetValue(r.Item, out var details))
                {
                    var metadata = ReadMetadata(r.Item);
                    if (!metadata.StartsWith("Metadata/Items/", StringComparison.Ordinal)) continue;
                    var (rarity, art, identified, name) = ReadIdentityFromItem(r.Item);
                    var stone = inspectWaystones && kind != UiItemPanelKind.Npc && (IsWaystone(metadata, name) || IsTablet(metadata));
                    if (!stone && !valuation && !inspectMods) continue;
                    var inspection = stone || (inspectMods && kind != UiItemPanelKind.Inventory)
                        ? InspectItem(r.Item, identified) : null;
                    var mods = inspection?.Affixes.Select(a => new ItemModInfo(a.Id, a.Values,
                        ItemModTranslator.Shared.RenderMod(a.Id, a.Values), a.Kind)).ToArray() ?? [];
                    var stack = 1;
                    if (valuation && ResolveComponent(r.Item, "Stack") is var stackComp && stackComp != 0 &&
                        _reader.TryReadStruct<int>(stackComp + Poe2.StackComponent.Count, out var count) && count > 0) stack = count;
                    bool? corrupted = null;
                    if (stone && ResolveComponent(r.Item, "Base") is var itemBase && itemBase != 0 &&
                        _reader.TryReadStruct<byte>(itemBase + Poe2.BaseComponent.CorruptionFlags, out var flags))
                        corrupted = (flags & 1) != 0;
                    details = new ItemDetails(r.Item, rarity, identified, metadata, name, inspection?.SocketCount ?? 0, mods, art, stack, inspection?.ItemLevel, corrupted, inspection?.Complete ?? false);
                    itemCache[r.Item] = details;
                }
                int? column=null, row=null;
                if (hasGrid && r.X>=gx-2 && r.Y>=gy-2 && r.X+r.W<=gx+gridWidth+2 && r.Y+r.H<=gy+gridHeight+2 &&
                    Math.Abs(r.W-r.H)<2 && r.W>2 && r.H>2)
                {
                    column=1+(int)Math.Round((r.X-gx)/r.W);
                    row=1+(int)Math.Round((r.Y-gy)/r.H);
                }
                result.Add(new UiItemSlot(kind, r.Element, details, r.X, r.Y, r.W, r.H, inViewport,column,row));
            }
        }
        return new(result, complete);
    }

    private bool SlotCenterVisible(nint element, nint root, float cx, float cy, float slotArea, float winW, float winH,
        Dictionary<nint, (bool Ok, float X, float Y, float W, float H, nint Parent)> cache)
    {
        var parent = Ptr(element + Poe2.UiElement.Parent);
        for (var i = 0; parent != 0 && parent != root && i < 24; i++)
        {
            // Ignore per-cell wrappers. Larger, resolved ancestors can be scroll viewports.
            if (!cache.TryGetValue(parent, out var rect))
            {
                var ok = TryUiElementRect(parent, winW, winH, out var x, out var y, out var w, out var h);
                cache[parent] = rect = (ok, x, y, w, h, Ptr(parent + Poe2.UiElement.Parent));
            }
            if (rect.Ok && rect.W * rect.H >= slotArea * 1.5f &&
                (cx < rect.X - 1f || cx > rect.X + rect.W + 1f || cy < rect.Y - 1f || cy > rect.Y + rect.H + 1f)) return false;
            var next = rect.Parent;
            if (next == parent) break;
            parent = next;
        }
        return true;
    }

    /// <summary>Cheap read-only stale-slot check before drawing a cached highlight.</summary>
    public bool ItemSlotStillVisible(nint el, nint item)
    {
        if (el == 0 || item == 0 || Ptr(el + Poe2.UiElement.Self) != el ||
            (Ptr(el + Poe2.Ritual.TileSlotItem) != item && Ptr(el + Poe2.Ritual.AlternateTileSlotItem) != item)) return false;
        var cur = el;
        for (var depth = 0; cur != 0 && depth < 24; depth++)
        {
            if (!IsVisible(cur)) return false;
            var parent = Ptr(cur + Poe2.UiElement.Parent);
            if (parent == cur) return true;
            cur = parent;
        }
        return cur == 0;
    }
}
