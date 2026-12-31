using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>Shows one glitch. It lives as long as the glitch.</summary>
internal sealed class GlitchWindow : SpriteWindow
{
    private const double Rate = 24;
    private const uint Magenta = 0xFFFF2BD6;
    private const int ClickRadius = 56;

    private readonly Glitch _glitch;
    private readonly Action<Glitch> _clicked;
    private readonly int _barY;

    private GlitchWindow(Glitch glitch, SpriteSheet sheet, nint owner, Action<Glitch> clicked) : base(sheet, Magenta, owner)
    {
        _glitch = glitch;
        _clicked = clicked;
        _barY = sheet["rest"].Frames[0].Y - 14;
    }

    public GlitchWindow(Glitch glitch, nint owner, Action<Glitch> clicked)
        : this(glitch, SpriteSheet.Load(glitch.Kind.ToString()), owner, clicked) { }

    public Glitch Glitch => _glitch;

    public void Update(double scale)
    {
        var (name, frame) = PictureOf(_glitch);
        var clip = Sheet![name];
        bool bar = _glitch.Active && _glitch.Action != GlitchAction.Appear;
        Show(new Scene(clip, Math.Clamp(frame, 0, clip.Frames.Length - 1), _glitch.Facing,
            bar ? _glitch.Health / (double)_glitch.MaxHealth : -1, _barY, _glitch.Active ? ClickRadius : 0,
            _glitch.Active && _glitch.RepairedAgo < StatusMarks.RepairLength ? StatusMarks.Crosses(_glitch.RepairedAgo, scale) : null), _glitch.X, _glitch.Y, scale);
    }

    private static (string Clip, int Frame) PictureOf(Glitch glitch)
    {
        double t = glitch.ActionTime;
        int at = (int)(t * Rate);
        return glitch.Action switch
        {
            GlitchAction.Appear => ("appear", at),
            GlitchAction.WindUp or GlitchAction.Strike => ("attack", glitch.AttackFrame),
            GlitchAction.Die => ("die", at),
            GlitchAction.Leave => ("appear", 13 - at),
            _ when glitch.HitAgo < 9 / Rate => ("hit", (int)(glitch.HitAgo * Rate)),
            _ when glitch.StunnedFor > 0 => ("hit", 2 + (int)(glitch.StunnedFor * 12) % 3),
            _ => (glitch.Moving ? "walk" : "rest", at % 24),
        };
    }

    protected override bool OnMessage(uint message, nint wParam, nint lParam)
    {
        const uint leftButtonDown = 0x201, leftButtonDoubleClick = 0x203;
        if (message is not (leftButtonDown or leftButtonDoubleClick)) return false;
        _clicked(_glitch);
        return true;
    }
}
