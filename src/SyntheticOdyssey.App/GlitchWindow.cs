using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>Shows one glitch at a time. It is hidden between two fights, then used again.</summary>
internal sealed class GlitchWindow : OverlayWindow
{
    private const double CanvasUnits = 260, GroundFromTop = 230;

    private readonly GlitchView _view;
    private readonly Action<Glitch> _clicked;

    /// <param name="unit">Size of one drawing unit, before the display scale.</param>
    public GlitchWindow(double unit, Action<Glitch> clicked) : base(CanvasUnits * unit)
    {
        _clicked = clicked;
        Content = _view = new GlitchView(this, unit);
    }

    /// <summary>The glitch it shows, or null when it is free.</summary>
    public Glitch? Glitch { get; private set; }

    public void Update(Glitch glitch, double pixelsPerUnit)
    {
        Glitch = glitch;
        if (!IsVisible) Show();
        MoveTo(glitch.X - CanvasUnits / 2 * pixelsPerUnit, glitch.Y - GroundFromTop * pixelsPerUnit);
        _view.InvalidateVisual();
    }

    public void Free()
    {
        Glitch = null;
        if (IsVisible) Hide();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Glitch is not null) _clicked(Glitch);
    }

    private sealed class GlitchView(GlitchWindow owner, double unit) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            if (owner.Glitch is not { } glitch) return;
            dc.PushTransform(new MatrixTransform(unit * glitch.Facing, 0, 0, unit, CanvasUnits / 2 * unit, GroundFromTop * unit));
            GlitchSkin.Draw(dc, glitch);
            dc.Pop();
        }
    }
}
