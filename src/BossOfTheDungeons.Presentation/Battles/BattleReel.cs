namespace BossOfTheDungeons.Presentation.Battles;

// Only settled events enter a reel. The prior formation stays in place until the
// last frame, even when a death changes the number of columns in the next menu.
internal sealed class BattleReel
{
    internal enum Action { Arrival, Strike, Counter, Wound, Drink, Guard, Brace, Raise, Aid, Shout, Fall }
    internal sealed record Scene(Action Kind, int Seat = -1, int Subject = -1, int Amount = 0,
        SkillId Skill = SkillId.Basic, Move? Move = null, int[]? Damage = null);

    private readonly List<Scene> _scenes = [];
    public int Count => _scenes.Count;
    public Scene this[int index] => _scenes[index];
    public CharacterClassEnum[] Heroes { get; }
    public EnemyKind[] Enemies { get; }
    public int[] Slots { get; }
    private readonly bool[] _active;
    private readonly int _depth;
    private readonly bool _atlas;
    private readonly bool _trial;
    private readonly bool _flooded;
    public bool Ending { get; }

    private BattleReel(CharacterClassEnum[] heroes, bool[] active, EnemyKind[] enemies, int[] slots,
        int depth, bool atlas, bool trial, bool flooded, bool ending)
    {
        Heroes = heroes;
        _active = active;
        Enemies = enemies;
        Slots = slots;
        _depth = depth;
        _atlas = atlas;
        _trial = trial;
        _flooded = flooded;
        Ending = ending;
    }

    public static BattleReel? Solo(CharacterClassEnum kind, Battle current, PlayedTurn? turn)
    {
        var before = turn?.Before ?? current;
        var room = before.Room;
        var reel = new BattleReel([kind], [true], [.. before.Enemies.Select(e => e.Kind)],
            [.. Enumerable.Range(0, before.Enemies.Count).Where(i => before.Enemies[i].Alive)],
            room.Depth, room.Visit != null, room.Visit?.Trial == true, room.Route == Route.Secret, current.Over);
        if (turn == null) reel.Entrance();
        var skill = turn?.Command.Skill ?? SkillId.Basic;
        Move? move = null;
        foreach (var e in turn?.Result.Events ?? current.OpeningEvents)
        {
            if (e.Kind == EventKind.Reaction) skill = e.Skill;
            if (e.Kind == EventKind.EnemyMove) move = e.ExecutedMove;
            reel.Add(e.Kind, 0, e.Subject, e.Amount, skill, move);
        }
        // A spell's burn can resolve after the first counter. Show the same
        // per-target loss as the turn header without displaying that burn twice.
        // Distinct attacks (including reactions) retain their own damage.
        if (turn != null && reel._scenes.FirstOrDefault()?.Damage is { } damage &&
            !reel._scenes.Skip(1).Any(s => s.Kind == Action.Strike))
        {
            reel._scenes.RemoveAll(s => s is { Kind: Action.Wound, Subject: >= 0 } && damage[s.Subject] > 0);
            foreach (int i in reel.Slots)
                if (damage[i] > 0) damage[i] = Math.Max(0, before.Enemies[i].Health - current.Enemies[i].Health);
        }
        if (current.Life == 0) reel._scenes.Add(new(Action.Fall, Seat: 0));
        return reel.Count > 0 ? reel : null;
    }

    public static BattleReel? Room(RoomView? previous, RoomView now)
    {
        if (previous == null || previous.Attempt != now.Attempt || previous.Seat != now.Seat ||
            previous.Generation != now.Generation || previous.Revision + 1 != now.Revision || previous.Sequence >= now.Sequence ||
            now.Battle != null && now.FinalBattle != null ||
            (now.Battle ?? now.FinalBattle) is not { } field || !field.ValidFor(now.Seat)) return null;
        var prior = previous.Battle;
        if (prior == null && now.FinalBattle != null || prior != null && (!prior.ValidFor(now.Seat) ||
            prior.Depth != field.Depth || prior.Heroes.Length != field.Heroes.Length ||
            !prior.Heroes.Select(h => h.Class).SequenceEqual(field.Heroes.Select(h => h.Class)) ||
            !prior.Enemies.Select(e => e.Kind).SequenceEqual(field.Enemies.Select(e => e.Kind)))) return null;

        var reel = new BattleReel([.. field.Heroes.Select(h => h.Class)],
            // The first snapshot is already settled. Keep the victim of an
            // opening strike on stage, but leave previously fallen seats empty.
            [.. field.Heroes.Select(h => h.Life > 0 || prior?.Heroes[h.Seat].Life > 0 ||
                prior == null && field.Events.Any(e => e.Seat == h.Seat &&
                    e.Kind is EventKind.EnemyStrike or EventKind.WoundDamage or EventKind.Collapse or EventKind.Wave))],
            [.. field.Enemies.Select(e => e.Kind)], [.. field.Enemies.Select(e => e.Index)],
            field.Depth, field.Atlas, field.Trial, now.Mod == null && field.Enemies is [{ Kind: EnemyKind.Tollkeeper }], now.FinalBattle != null);
        if (prior == null) reel.Entrance();
        foreach (var e in field.Events)
            reel.Add(e.Kind, e.Seat, e.Subject, e.Amount, e.Skill, e.ExecutedMove);
        foreach (var h in field.Heroes)
            if (h.Life == 0 && reel._active[h.Seat]) reel._scenes.Add(new(Action.Fall, Seat: h.Seat));
        foreach (var e in field.Enemies)
            if (e.Health == 0 && prior?.Enemies[e.Index].Health == 0) reel._hidden.Add(e.Index);
        return reel.Count > 0 ? reel : null;
    }

    private void Entrance()
    {
        foreach (int i in Slots)
            if (Bestiary.Get(Enemies[i]).Boss) _scenes.Add(new(Action.Arrival, Subject: i));
    }

    private void Add(EventKind kind, int seat, int subject, int amount, SkillId skill, Move? move)
    {
        if ((uint)seat >= Heroes.Length) return;
        bool enemy = (uint)subject < Enemies.Length;
        switch (kind)
        {
            case EventKind.Strike when enemy:
                var last = _scenes.LastOrDefault();
                if (last is not { Kind: Action.Strike } || last.Seat != seat || last.Skill != skill)
                {
                    last = new(Action.Strike, seat, subject, Skill: skill, Damage: new int[Enemies.Length]);
                    _scenes.Add(last);
                }
                last.Damage![subject] += amount;
                break;
            case EventKind.EnemyStrike when enemy:
                _scenes.Add(new(Action.Counter, seat, subject, amount, Move: move));
                break;
            case EventKind.Ailment or EventKind.Harvest or EventKind.Execution or EventKind.Reflection or EventKind.Discharge
                or EventKind.Explosion when enemy && amount > 0:
                // Add secondary damage to the hit that triggered it. Separate
                // ticks still show a loss, but never invent another attack.
                if (_scenes.LastOrDefault()?.Damage is { } damage && damage[subject] > 0)
                    damage[subject] += amount;
                else
                    _scenes.Add(new(Action.Wound, Subject: subject, Amount: amount));
                break;
            case EventKind.WoundDamage when amount > 0:
                _scenes.Add(new(Action.Wound, Seat: seat, Amount: amount));
                break;
            case EventKind.Braced when (uint)subject < Heroes.Length && subject != seat:
                _scenes.Add(new(Action.Brace, seat, subject));
                break;
            case EventKind.Revived:
                _active[seat] = true;
                _scenes.Add(new(Action.Raise, seat, Amount: amount));
                break;
            case EventKind.Leech when skill == SkillId.Bandage:
            case EventKind.Barrier when skill == SkillId.Cover:
                // RoomBattle reports the recipient in Seat for both kinds of aid.
                _scenes.Add(new(Action.Aid, seat, Amount: amount, Skill: skill));
                break;
            case EventKind.Provoked when enemy && skill == SkillId.Shout:
                _scenes.Add(new(Action.Shout, seat, subject, Skill: skill));
                break;
            case EventKind.Guard:
                _scenes.Add(new(Action.Guard, seat));
                break;
            case EventKind.Flask:
                _scenes.Add(new(Action.Drink, seat, Amount: amount));
                break;
            case EventKind.Death when enemy:
                _scenes.Add(new(Action.Fall, Subject: subject));
                break;
        }
    }

    private readonly HashSet<int> _hidden = [];
    public bool HeroVisible(int seat, int segment) => _active[seat] &&
        !_scenes.Take(segment).Any(s => s.Kind == Action.Fall && s.Seat == seat);
    public bool EnemyVisible(int slot, int segment) => !_hidden.Contains(slot) &&
        !_scenes.Take(segment).Any(s => s.Kind == Action.Fall && s.Subject == slot);

    public void Finale(Layout view)
    {
        int left = view.Width * Heroes.Length / (Heroes.Length + Slots.Length);
        int floor = view.Bottom - 3;
        var c = view.Screen;
        var scene = this[view.Page.Segment];
        bool fallen = scene is { Kind: Action.Fall, Seat: >= 0 };
        c.Text(1, 1, view.Width - 2, "◆  Последний ход  ◆", Tone.Gold, true);
        c.Rule(0, 2, view.Width);
        if (c.HalfColors)
            BattleBackdrop.Draw(c, _depth, _atlas, _trial, 3, floor, left, 0, _flooded);
        int scale = floor >= 16 && view.Width / (Heroes.Length + Slots.Length) >= 34 ? 2 : 1;
        BattleImpact.Draw(view, this, left, floor, scale);
        c.Rule(0, floor + 1, view.Width);
        string label = scene.Kind switch
        {
            Action.Arrival => Bestiary.Get(Enemies[scene.Subject]).Name,
            Action.Strike or Action.Aid or Action.Shout => Skill.Get(scene.Skill).Name,
            Action.Counter => Bestiary.Get(Enemies[scene.Subject]).Name + " · удар",
            Action.Wound => "Урон от эффектов",
            Action.Fall when fallen => $"Пал герой {scene.Seat + 1}",
            Action.Fall => $"Побеждён · {Bestiary.Get(Enemies[scene.Subject]).Name}",
            Action.Brace => "Щит к щиту",
            Action.Raise => "Искра жизни",
            Action.Drink => "Фляга",
            _ => "Защита"
        };
        c.Text(1, floor + 2, view.Width - 2, label, fallen ? Tone.Red : Tone.Teal, true);
        view.Controls = "Любая клавиша · пропустить   Q выход";
    }
}
