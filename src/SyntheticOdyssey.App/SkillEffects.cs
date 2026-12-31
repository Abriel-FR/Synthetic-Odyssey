using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>
/// Shows the effects of the skill of the pet: a part behind it and a part in front. Each one has its own small window,
/// that clicks go through, and that only exists while there is something to see.
/// </summary>
/// <param name="pet">The window of the pet.</param>
internal sealed class SkillEffects(nint pet) : IDisposable
{
    private const double Rate = 24;

    /// <summary>Pictures of the gestures at which the effects begin. All of this is from the approved mock-up, at 24 pictures a second.</summary>
    private const int CastStart = 11, BeamStart = 3, FirstBurst = 13, SecondBurst = 20;

    /// <summary>At 100 %: how far the missiles were drawn to fly, and the middle of an enemy.</summary>
    private const double MissileReach = 169, EnemyMiddle = 45;

    /// <summary>Where the chest is during the gesture of the beam, from the ground point.</summary>
    private static readonly (int X, int Y)[] Chest =
        [(4, -94), (7, -90), (10, -85), (13, -81), (16, -76), (17, -72), (17, -70), (17, -69), (17, -68), (17, -73), (15, -81), (11, -85), (7, -86), (4, -87), (5, -86), (6, -86), (8, -85)];

    private readonly List<Window> _windows = [];
    private (Skill, Rarity)? _wanted, _ready;
    private Task<SpriteSheet>? _work;
    private SpriteSheet? _sheet;
    private SkillUse? _use;
    private (double X, double Y, int Facing) _from;
    private int _shown;

    /// <summary>To call often: it only works when the module changes.</summary>
    private void Prepare(Item module)
    {
        if (_work is { IsCompleted: true })
        {
            _sheet?.Dispose();
            _sheet = _work.GetAwaiter().GetResult();
            _ready = _wanted;
            _work = null;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true); // unpacking leaves several MB behind
        }
        if (_work is not null || module.Skill is not { } skill || _wanted == (skill, module.Rarity)) return;
        _wanted = (skill, module.Rarity);
        _work = Task.Run(() => Wardrobe.Effects(skill, module.Rarity));
    }

    public void Update(Pet pet, Combat combat, Item module, double scale)
    {
        Prepare(module);
        _shown = 0;
        if (combat.LastSkill is { } use && _ready == (use.Skill, use.Rarity)) Draw(use, pet, combat, scale);
        while (_windows.Count > _shown)
        {
            _windows[^1].Dispose();
            _windows.RemoveAt(_windows.Count - 1);
        }
    }

    private void Draw(SkillUse use, Pet pet, Combat combat, double scale)
    {
        if (use != _use)
        {
            _use = use;
            _from = (pet.X, pet.Y, pet.Facing);
        }
        int at = (int)(use.Time * Rate), since = at - CastStart;
        var (x, y, facing) = _from;
        double distance = (use.Target.X - x) * facing / scale;
        switch (use.Skill)
        {
            case Skill.Barrier when combat.Shield > 0:
                int blow = (int)(combat.ShieldHitAgo * Rate);
                if (blow < 9) Show("hit", blow, pet.X, pet.Y, pet.Facing);
                else if (since < 9) Show("rise", since, pet.X, pet.Y, pet.Facing);
                else Show("hold", (since - 9) % 24, pet.X, pet.Y, pet.Facing);
                break;
            case Skill.Barrier when use.Started && !use.Interrupted:
                Show("break", (int)(combat.ShieldGoneAgo * Rate), pet.X, pet.Y, pet.Facing);
                break;
            case Skill.NanoRepair when use.Started && !use.Interrupted:
                Show("repair", since, pet.X, pet.Y, pet.Facing);
                break;
            case Skill.Shockwave when !use.Interrupted:
                Show("wave", since, x, y, facing);
                break;
            case Skill.MissileSwarm when !use.Interrupted:
                Show("swarm", since, x, y, facing, Math.Clamp(distance / MissileReach, 0.5, 2));
                break;
            case Skill.RailBeam when !use.Interrupted:
                var (chestX, chestY) = Chest[Math.Min(at, Chest.Length - 1)];
                double target = (use.Target.Y - y) / scale - EnemyMiddle;
                double slope = Math.Clamp((target - chestY) / Math.Max(40, distance - chestX), 0, 0.5);
                Show("beam", at - BeamStart, x + chestX * facing * scale, y + chestY * scale, facing, slope: slope);
                double hitY = y + (chestY + slope * (distance - chestX)) * scale;
                Show("burst", at - FirstBurst, use.Target.X, hitY, facing);
                Show("burst", at - SecondBurst, use.Target.X, hitY, facing);
                break;
        }

        void Show(string effect, int frame, double left, double top, int side, double stretch = 1, double slope = 0)
        {
            foreach (bool front in (bool[])[false, true])
            {
                if (_sheet!.Find(effect + (front ? "Front" : "Back")) is not { } clip || frame < 0 || frame >= clip.Frames.Length || clip.Frames[frame].Width == 0) continue;
                var window = Next(front);
                window.Draw(_sheet, new Scene(clip, frame, side, Stretch: stretch, Slope: slope), left, top, scale);
            }
        }
    }

    /// <summary>The windows are used again from one picture to the next, as long as they are on the same side of the pet.</summary>
    private Window Next(bool front)
    {
        int found = _windows.FindIndex(_shown, window => window.Front == front);
        if (found < 0)
        {
            found = _windows.Count;
            _windows.Add(new Window(pet, front));
        }
        (_windows[_shown], _windows[found]) = (_windows[found], _windows[_shown]);
        return _windows[_shown++];
    }

    public void Dispose()
    {
        foreach (var window in _windows) window.Dispose();
        _windows.Clear();
        _use = null;
    }

    /// <summary>A window with an owner is always above it. The part behind has none, and goes right under the pet.</summary>
    private sealed class Window(nint pet, bool front) : SpriteWindow(null, 0, front ? pet : 0, takesClicks: false)
    {
        private bool _placed;

        public bool Front => front;

        public void Draw(SpriteSheet sheet, in Scene scene, double x, double y, double scale)
        {
            const uint noMove = 0x2;
            Sheet = sheet;
            Show(scene, x, y, scale);
            if (_placed || front) return;
            _placed = true;
            SetWindowPos(Handle, pet, 0, 0, 0, 0, noMove | SwpNoSize | SwpNoActivate);
        }
    }
}
