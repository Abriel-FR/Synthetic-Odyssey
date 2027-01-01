using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>Shows one glitch, a boss or a rival. It lives as long as it.</summary>
internal sealed class GlitchWindow : SpriteWindow
{
    private const double Rate = 24;
    private const uint Magenta = 0xFFFF2BD6;
    private const int ClickRadius = 56, BossBar = 150;

    private readonly Glitch _glitch;
    private readonly Combat _combat;
    private readonly Pet _pet;
    private readonly Func<SpriteSheet?>? _rival;
    private readonly SpriteSheet? _small;
    private readonly Task<SpriteSheet>? _work;
    private readonly ChallengeMarks? _marks;
    private int _barY;
    private double _walkSince = 10;
    private bool _walked;

    /// <param name="rival">Gives the pictures of the rival, once they are ready.</param>
    public GlitchWindow(Glitch glitch, nint owner, Combat combat, Pet pet, Func<SpriteSheet?>? rival) : base(null, Magenta, owner)
    {
        (_glitch, _combat, _pet, _rival) = (glitch, combat, pet, rival);
        if (glitch.Outfit is not null || glitch.Boss) _marks = new ChallengeMarks(glitch.Boss);
        if (glitch.Outfit is not null) return;
        Sheet = _small = SpriteSheet.Load(glitch.Kind.ToString());
        _barY = Sheet["rest"].Frames[0].Y - 14;
        if (glitch.Boss) _work = Task.Run(() => Wardrobe.Boss(glitch.Kind));
    }

    public Glitch Glitch => _glitch;

    /// <summary>When the owner last clicked on an enemy, on the clock of <see cref="Environment.TickCount64"/>.</summary>
    public static long LastClick { get; private set; } = long.MinValue / 2;

    /// <summary>The owner has just parried, or hit a weak spot.</summary>
    public bool Impact => _marks?.Impact == true;

    /// <param name="seconds">Real time, even when the game stops for an impact.</param>
    public void Update(double seconds, double scale)
    {
        var marks = _marks?.Picture(_glitch, _combat, _barY, seconds, scale);
        double x = _glitch.X + (_marks?.Shake ?? 0) * scale;
        bool bar = _glitch.Active && _glitch.Action != GlitchAction.Appear;
        double part = bar ? _glitch.Health / (double)_glitch.MaxHealth : -1;
        if (_glitch.Outfit is not null)
        {
            Sheet = _rival?.Invoke();
            if (Sheet is null) return;
            _walkSince = _glitch.Moving == _walked ? _walkSince + seconds : 0;
            _walked = _glitch.Moving;
            var (pose, at, shift) = Rival.PictureOf(_glitch, _walkSince);
            // It breaks up into a thin line, and opens again somewhere else.
            double blink = _glitch.BlinkTime is { } t ? Math.Max(0.05, Math.Round(Math.Pow(Math.Abs(t / Glitch.BlinkLength * 2 - 1), 2) * 20) / 20) : 1;
            var moves = Sheet[pose + (_glitch.Facing > 0 ? "R" : "L")];
            double left = _glitch.Action == GlitchAction.Leave ? Math.Max(0, Math.Round(1 - _glitch.ActionTime / Glitch.LeaveLength, 1)) : 1;
            Show(new Scene(moves, Math.Clamp(at, 0, moves.Frames.Length - 1), _glitch.Facing, part, Rival.BarY, _glitch.Active ? ClickRadius : 0, marks, blink, Opacity: left, Fringe: true), x + shift * scale, _glitch.Y, scale);
            return;
        }

        if (_work is { IsCompleted: true } && Sheet == _small)
        {
            Sheet = _work.GetAwaiter().GetResult();
            _barY = Sheet["rest"].Frames[0].Y - 16;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true); // unpacking leaves several MB behind
        }
        var (name, frame) = PictureOf(_glitch);
        var clip = Sheet![name];
        if (_glitch.Boss)
        {
            // Its large pictures take a moment to unpack: it comes out of the rift with the small ones, made larger.
            bool ready = Sheet != _small;
            if (ready && name != "hit") frame /= 2;
            Show(new Scene(clip, Math.Clamp(frame, 0, clip.Frames.Length - 1), _glitch.Facing, ready ? part : -1, _barY, 0, ready ? marks : null, BarWidth: BossBar), x, _glitch.Y, ready ? scale : scale * _glitch.Size);
            return;
        }
        Show(new Scene(clip, Math.Clamp(frame, 0, clip.Frames.Length - 1), _glitch.Facing, part, _barY, _glitch.Active ? ClickRadius : 0,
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
        LastClick = Environment.TickCount64;
        if (!_glitch.Boss) _combat.Click(_glitch, _pet);
        else if (ChallengeMarks.SpotOf(_glitch, _combat) is { } spot && FromGround(lParam) is var (x, y) && Math.Abs(x - spot.X) + Math.Abs(y - spot.Y) < ChallengeMarks.SpotRadius * 1.5) _combat.HitWeakSpot(_pet);
        return true;
    }
}
