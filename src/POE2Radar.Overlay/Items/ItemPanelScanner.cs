using POE2Radar.Core;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Pricing;

namespace POE2Radar.Overlay.Items;

/// <summary>Optional, independent UI reader. The ordinary radar world and render loops never wait for a scan.</summary>
internal sealed class ItemPanelScanner : IDisposable
{
    private sealed record Frame(nint Area, ItemHighlightSettings Settings, WaystoneSettings Stones, ScorePlan StonePlan, ScorePlan TabletPlan, List<Poe2Live.UiItemSlot> Slots, bool Complete, long ReadAt, float Width, float Height,
        IReadOnlyList<ItemSlotHighlight> Marks, StashValueSettings ValuationSettings, IReadOnlyList<StashValuation.PanelResult> Values);

    private readonly Poe2Live _reader;
    private readonly CancellationTokenSource _stop = new();
    private Task? _scan;
    private volatile Frame? _frame;
    private long _nextScan;
    private Frame? _renderFrame;
    private long _nextValidation;
    private IReadOnlyList<ItemSlotHighlight> _visible = [];
    private Frame? _valueFrame;
    private long _nextValueValidation;
    private volatile StashValueSnapshot _visibleValues = StashValueSnapshot.Empty;

    public ItemPanelScanner(ProcessHandle process, nint gameStateSlot) =>
        _reader = new Poe2Live(new MemoryReader(process), gameStateSlot);

    // World thread. Single flight; a slow UI scan cannot stack up pending work.
    public void Update(nint area, float width, float height, ItemHighlightSettings settings,
        StashValueSettings valuation, PriceBook prices, int minQuantity, WaystoneSettings stones, ScorePlan stonePlan, ScorePlan tabletPlan)
    {
        var highlight = settings.Enabled && (settings.HighlightNpc || settings.HighlightStash);
        var value = valuation.Enabled && prices.IsLoaded;
        var scoring = (stones.Batch && stonePlan.Enabled) || tabletPlan.Enabled;
        if (!highlight && !value && !scoring) { _frame = null; return; }
        var now = Environment.TickCount64;
        if (now < _nextScan || _scan is { IsCompleted: false }) return;
        _nextScan = now + 800;
        var ct = _stop.Token;
        _scan = Task.Run(() =>
        {
            try
            {
                if (ct.IsCancellationRequested || !_reader.TryResolve(out var state, out var currentArea, out _) || currentArea != area) return;
                var scan = _reader.ScanOpenItemPanels(state, width, height, value,
                    scoring || (value && valuation.IncludeInventory), highlight, ct, scoring);
                var marks = new List<ItemSlotHighlight>();
                var profile = stones.Selected;
                StoneScore.Parse(profile.Rules, out var rules);
                var slots = new List<Poe2Live.UiItemSlot>();
                int ordinary = 0;
                foreach (var slot in scan.Slots)
                {
                    bool tablet = Poe2Live.IsTablet(slot.Item.Metadata);
                    if (slot.Panel is UiItemPanelKind.Inventory or UiItemPanelKind.Stash &&
                        (tablet ? tabletPlan.Enabled && slot.Item.Rarity != Poe2Live.Rarity.Unique :
                            stones.Batch && stonePlan.Enabled && Poe2Live.IsWaystone(slot.Item.Metadata, slot.Item.BaseName)))
                    {
                        if (!slot.InViewport) continue;
                        slots.Add(slot);
                        var marker = tablet ? ItemScores.Rate(slot.Item,tabletPlan) : ItemScores.Rate(slot.Item,stonePlan,profile,rules);
                        marks.Add(new(slot.Element, slot.Item.ItemAddr, slot.X, slot.Y, slot.W, slot.H,
                            marker.Badge, marker.Color, CornerOnly: true));
                        continue;
                    }
                    if (!highlight || ordinary >= 64 || slot.Panel == UiItemPanelKind.Inventory) continue;
                    if (ItemHighlightEvaluator.Evaluate(slot.Item, slot.Panel, settings) is not { } match) continue;
                    marks.Add(new(slot.Element, slot.Item.ItemAddr, slot.X, slot.Y, slot.W, slot.H, match.Badge, match.Color));
                    ordinary++;
                }
                var values = value ? StashValuation.Build(scan, valuation,
                    item => item.Rarity == Poe2Live.Rarity.Unique ? prices.TryByArt(item.Art, item.BaseName) :
                        item.BaseName is { Length: > 0 } name ? prices.TryByName(name) : null,
                    prices.Format, minQuantity) : [];
                if (!ct.IsCancellationRequested) _frame = new(area, settings, stones, stonePlan, tabletPlan, slots, scan.Complete, Environment.TickCount64, width, height, marks, valuation, values);
            }
            catch (Exception ex) { _frame = null; Console.Error.WriteLine($"Item panel read failed: {ex.Message}"); }
        });
    }

    /// <summary>Validate representative slots at a bounded cadence; rescan all values off-thread.</summary>
    public StashValueSnapshot VisibleValues(Poe2Live reader, nint area, float width, float height, StashValueSettings settings)
    {
        var frame = _frame;
        var now = Environment.TickCount64;
        if (!settings.Enabled || frame == null || frame.Area != area || !ReferenceEquals(frame.ValuationSettings, settings) ||
            now - frame.ReadAt > 1500 || frame.Width != width || frame.Height != height)
        {
            _valueFrame = null;
            return _visibleValues = StashValueSnapshot.Empty;
        }
        if (ReferenceEquals(frame, _valueFrame) && now < _nextValueValidation) return _visibleValues;
        _valueFrame = frame;
        _nextValueValidation = now + 200;
        bool StillVisible(Poe2Live.UiItemSlot slot) => reader.ItemSlotStillVisible(slot.Element, slot.Item.ItemAddr) &&
            reader.TryUiElementRect(slot.Element, width, height, out var x, out var y, out var w, out var h) &&
            MathF.Abs(x - slot.X) < 2f && MathF.Abs(y - slot.Y) < 2f && MathF.Abs(w - slot.W) < 2f && MathF.Abs(h - slot.H) < 2f;
        var visible = frame.Values.Where(result => StillVisible(result.First) && StillVisible(result.Last)).ToArray();
        return _visibleValues = new(visible.SelectMany(v => v.Labels).ToArray(), visible.Select(v => v.Panel).ToArray());
    }

    public StashValueSnapshot CurrentValues => _frame is { } frame && Environment.TickCount64 - frame.ReadAt <= 1500
        ? _visibleValues : StashValueSnapshot.Empty;

    // Render thread. Validate cached slots and their current screen geometry at a limited cadence.
    public IReadOnlyList<ItemSlotHighlight> Visible(Poe2Live renderReader, nint area, float width, float height, ItemHighlightSettings settings, WaystoneSettings stones, ScorePlan stonePlan, ScorePlan tabletPlan)
    {
        var frame = _frame;
        var now = Environment.TickCount64;
        if (frame == null || frame.StonePlan != stonePlan || frame.TabletPlan != tabletPlan || frame.Area != area ||
            !ReferenceEquals(frame.Settings, settings) || !ReferenceEquals(frame.Stones, stones) ||
            now - frame.ReadAt > 1500 || frame.Width != width || frame.Height != height) return [];
        if (ReferenceEquals(frame, _renderFrame) && now < _nextValidation) return _visible;
        _renderFrame = frame;
        _nextValidation = now + 120;
        var visible = new List<ItemSlotHighlight>();
        foreach (var mark in frame.Marks)
            if (renderReader.ItemSlotStillVisible(mark.Element, mark.Item) &&
                renderReader.TryUiElementRect(mark.Element, width, height, out var x, out var y, out var w, out var h) &&
                float.IsFinite(w) && float.IsFinite(h) && w > 2 && h > 2 && x >= 0 && y >= 0 && x + w <= width && y + h <= height)
                if (!mark.CornerOnly || (MathF.Abs(x - mark.X) < 2 && MathF.Abs(y - mark.Y) < 2))
                    visible.Add(mark with { X = x, Y = y, W = w, H = h });
        return _visible = visible;
    }

    internal object Query(string filter, string? file, string? text)
    {
        var f = _frame;
        var age = Environment.TickCount64 - (f?.ReadAt ?? 0);
        ScorePlan? draft = null;
        if (file != null)
        {
            if (file is not ("tablets" or "stone-score")) throw new InvalidDataException("需要 tablets 或 stone-score");
            draft = System.Text.Json.JsonSerializer.Deserialize<ScorePlan>(text!,LiveSections.Json)
                ?? throw new InvalidDataException("空方案");
            draft.Validate();
        }
        if (f == null || age > 1500) return new { stale=true, items=Array.Empty<object>() };
        var profile=f.Stones.Selected;
        StoneScore.Parse(profile.Rules,out var legacy);
        var items=new List<object>();
        foreach(var s in f.Slots)
        {
            var i=s.Item;
            bool t=Poe2Live.IsTablet(i.Metadata);
            var kind=t?"tablets":"stone-score";
            if(filter!="all" && filter!=kind) continue;
            ItemScores.Result Rate(ScorePlan p) => t ? ItemScores.Rate(i,p) : ItemScores.Rate(i,p,profile,legacy);
            var current=Rate(t?f.TabletPlan:f.StonePlan);
            var preview=file==kind && draft!=null ? Rate(draft) : null;
            if (preview!=null && !draft!.Enabled) preview=preview with { Badge="关", Score=null };
            items.Add(new {kind,i.BaseName,i.Metadata,i.Level,rarity=i.Rarity.ToString(),i.Identified,i.Corrupted,
                corruptionStatus=i.Corrupted==null?"未确认，不能据此判断可制作":"已确认",
                panel=s.Panel.ToString(),s.Column,s.Row,rect=new{s.X,s.Y,s.W,s.H},current,preview,delta=preview?.Score-current.Score});
        }
        return new {stale=false,ageMs=age,f.Complete,items};
    }

    public void Dispose()
    {
        _stop.Cancel();
        _scan?.Wait(500);
        _stop.Dispose();
    }
}
