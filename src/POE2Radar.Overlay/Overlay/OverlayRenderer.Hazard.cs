using Vortice.Direct2D1;
using Vortice.Mathematics;
using Point = System.Numerics.Vector2;
using WorldPoint = POE2Radar.Core.Game.Vector3;

namespace POE2Radar.Overlay;

public sealed partial class OverlayRenderer
{
    private void DrawHazard(ID2D1RenderTarget rt, RenderContext ctx)
    {
        if (ctx.Hazard is not { } h || Environment.TickCount64 - h.ObservedAt > 350 ||
            ctx.PlayerWorld is not { } player || ctx.CameraMatrix is not { Length: >= 16 } m) return;

        bool ProjectPoint(WorldPoint w, out Point pixel)
        {
            pixel = default;
            float cw = w.X*m[3] + w.Y*m[7] + w.Z*m[11] + m[15];
            if (!(cw > .0001f) || !float.IsFinite(cw)) return false;
            float x = (w.X*m[0] + w.Y*m[4] + w.Z*m[8] + m[12]) / cw;
            float y = (w.X*m[1] + w.Y*m[5] + w.Z*m[9] + m[13]) / cw;
            pixel = new Point((1+x)*ctx.WindowWidth/2, (1-y)*ctx.WindowHeight/2);
            return float.IsFinite(pixel.X) && float.IsFinite(pixel.Y);
        }

        if (!ProjectPoint(player, out var feet) || !ProjectPoint(h.World, out var source)) return;
        var delta = source - feet;
        float scale = Math.Clamp(ctx.WindowHeight / 1080f, .8f, 2f);
        float radius = 30 * scale;
        bool overlap = delta.LengthSquared() < 64 * scale * scale;
        Span<Point> arc = stackalloc Point[13];
        if (!overlap)
        {
            float angle = MathF.Atan2(delta.Y, delta.X);
            for (int i = 0; i < arc.Length; i++)
            {
                float a = angle + (i - 6) * .09f;
                arc[i] = feet + radius * new Point(MathF.Cos(a), MathF.Sin(a));
            }
        }

        var color = h.Urgent ? new Color4(1f, .19f, .09f, 1f) : new Color4(1f, .72f, .15f, .95f);
        for (int pass = 0; pass < 2; pass++)
        {
            _bStyle!.Color = pass == 0 ? new Color4(0, 0, 0, .85f) : color;
            float stroke = scale * ((h.Urgent ? 4 : 3) + (pass == 0 ? 3 : 0));
            if (overlap)
                rt.DrawEllipse(new Ellipse(feet, radius * .65f, radius * .65f), _bStyle, stroke);
            else
                for (int i = 1; i < arc.Length; i++)
                    rt.DrawLine(arc[i-1], arc[i], _bStyle, stroke);
        }
    }
}
