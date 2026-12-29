using POE2Radar.Core.Game;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using Point = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

public sealed partial class OverlayRenderer
{
    // Rank projected, living enemies only. A tie is resolved by entity ID so list order
    // changes do not cause the marker to flicker between monsters.
    internal static (int Amount, Point Pixel) HighestDecay(IReadOnlyList<Poe2Live.EntityDot> entities,
        float[]? matrix, float width, float height)
    {
        if (matrix is not { Length: >= 16 } m) return default;
        int best = 0;
        uint bestId = uint.MaxValue;
        Point pixel = default;
        for (int i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            if (e.CurrentDecay is not int amount || amount <= 0 || amount < best ||
                (amount == best && e.Id >= bestId) || e.Category != Poe2Live.EntityCategory.Monster ||
                !e.IsAlive || e.IsFriendly) continue;

            var w = e.World;
            var cw = w.X*m[3] + w.Y*m[7] + w.Z*m[11] + m[15];
            if (!(cw > 0.0001f) || !float.IsFinite(cw)) continue;
            var x = (w.X*m[0] + w.Y*m[4] + w.Z*m[8] + m[12]) / cw;
            var y = (w.X*m[1] + w.Y*m[5] + w.Z*m[9] + m[13]) / cw;
            if (!(x >= -1 && x <= 1 && y >= -1 && y <= 1)) continue;
            best = amount;
            bestId = e.Id;
            pixel = new Point((x + 1) * width / 2, (1 - y) * height / 2);
        }
        return (best, pixel);
    }

    private int _lastDecay;
    private string _decayLabel = "";

    private void DrawDecay(ID2D1RenderTarget rt, RenderContext ctx)
    {
        if (ctx.IgniteStatus is { } status)
        {
            float center = ctx.WindowWidth / 2f;
            rt.FillRectangle(new Vortice.RawRectF(center - 100, 38, center + 100, 62), _bPanel!);
            rt.DrawText(status, _tf!, new Rect(center - 94, 41, 188, 20), _bText!, DrawTextOptions.Clip);
        }
        if (ctx.WindowWidth < 160 || ctx.WindowHeight < 80) return;
        if (ctx.FireEstimateText is { } fire)
        {
            float mid = ctx.WindowWidth / 2f;
            float half = Math.Min(mid, fire.Contains('–') ? 104 : 74);
            rt.FillRectangle(new Vortice.RawRectF(mid - half, 10, mid + half, 34), _bPanel!);
            _bStyle!.Color = new Color4(1f, .68f, .25f, 1f);
            rt.DrawText(fire, _tf!, new Rect(mid - half + 10, 13, 2 * half - 14, 20), _bStyle, DrawTextOptions.Clip);
        }
        if (!ctx.ShowDecay) return;
        var (amount, pixel) = HighestDecay(ctx.Entities, ctx.CameraMatrix, ctx.WindowWidth, ctx.WindowHeight);
        if (amount == 0) return;
        if (amount != _lastDecay)
        {
            _lastDecay = amount;
            _decayLabel = $"DECAY  {amount:N0}";
        }

        float x = Math.Clamp(pixel.X + ctx.HpBars.OffsetX, 73, ctx.WindowWidth - 73);
        float y = Math.Clamp(pixel.Y + ctx.HpBars.OffsetY - 30, 4, ctx.WindowHeight - 32);
        var panel = new Vortice.RawRectF(x - 70, y, x + 70, y + 22);
        _bStyle!.Color = new Color4(0.08f, 0.025f, 0.14f, 0.94f);
        rt.FillRectangle(panel, _bStyle);
        _bStyle.Color = new Color4(1f, 0.88f, 0.35f, 1f);
        rt.DrawRectangle(panel, _bStyle, 1.5f);
        rt.DrawText(_decayLabel, _tf!, new Rect(x - 62, y + 3, 128, 18), _bStyle, DrawTextOptions.Clip);
        var tip = new Point(pixel.X, Math.Clamp(pixel.Y + ctx.HpBars.OffsetY, 0, ctx.WindowHeight));
        rt.DrawLine(new Point(x, y + 22), tip, _bStyle, 2f);
        rt.FillEllipse(new Ellipse(tip, 3, 3), _bStyle);
    }
}
