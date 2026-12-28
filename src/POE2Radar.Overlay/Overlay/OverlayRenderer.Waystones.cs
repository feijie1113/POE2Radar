using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace POE2Radar.Overlay;

public sealed partial class OverlayRenderer
{
    internal WaystoneReport? Waystone;
    internal (int X, int Y) WaystoneCursor;
    private IDWriteTextFormat? _stoneText;

    private void DrawWaystone(ID2D1RenderTarget rt, RenderContext ctx)
    {
        if (Waystone is not { } w || ctx.WindowWidth < 340 || ctx.WindowHeight < 210) return;
        _stoneText ??= _window.DWriteFactory.CreateTextFormat("Microsoft JhengHei", null, FontWeight.SemiBold,
            FontStyle.Normal, FontStretch.Normal, 15f, "zh-TW");
        var red = new Color4(1f,.42f,.38f,1f);
        var amber = new Color4(1f,.80f,.32f,1f);
        var green = new Color4(.42f,.94f,.66f,1f);
        var white = new Color4(.95f,.94f,.90f,1f);
        var (verdict, color) = w.Unknown ? ("未鑑定或資料不完整", amber)
            : w.Block.Length > 0 ? ("不建議開圖", red)
            : w.Warn.Length > 0 ? ("注意風險", amber)
            : w.Prefer.Length > 0 ? ("符合偏好", green) : ("未命中規則", white);
        if (w.Score is { } score)
        {
            verdict = w.YieldOnly ? $"收益分數  {score.Badge}" : $"偏好分數  {score.Badge}    ·    {verdict}";
            color = ParseColor(score.Color, 1f);
        }
        float width = Math.Min(400, ctx.WindowWidth - 48);
        float x = WaystoneCursor.X > ctx.WindowWidth / 2 ? 24 : ctx.WindowWidth - width - 24;
        float y = Math.Clamp(WaystoneCursor.Y - 60, 10, ctx.WindowHeight - 176);
        var panel = new Vortice.RawRectF(x,y,x+width,y+(w.YieldOnly ? 70 : 154));
        _bStyle!.Color = new Color4(.035f,.031f,.028f,.96f);
        rt.FillRectangle(panel,_bStyle);
        _bStyle.Color = color;
        rt.DrawRectangle(panel,_bStyle,1.5f);
        void Line(string text, Color4 ink, int row)
        {
            _bStyle.Color = ink;
            rt.DrawText(text, _stoneText, new Rect(x+14,y+10+row*27,width-28,24),_bStyle,DrawTextOptions.Clip);
        }
        Line(w.Title, white, 0);
        Line(verdict, color, 1);
        if (w.YieldOnly) return;
        void Group(string name, string[] terms, Color4 ink, int row)
        {
            string matches = terms.Length == 0 ? "—" : string.Join("、", terms);
            Line($"{name} ({terms.Length})   {matches}", terms.Length > 0 ? ink : white, row);
        }
        Group("避開",w.Block,red,2);
        Group("注意",w.Warn,amber,3);
        Group("偏好",w.Prefer,green,4);
    }
}
