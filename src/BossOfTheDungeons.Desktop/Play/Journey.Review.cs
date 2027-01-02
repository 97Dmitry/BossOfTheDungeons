using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using static BossOfTheDungeons.Desktop.Play.BattleOrders;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public Character? ReviewHero => Current.ReplayHero ?? Practice?.Hero;
    public Dungeon? RecordedRoom { get; private init; }
    public string? RecordingLabel { get; private init; }
    public string ExitLabel { get; private init; } = "В меню";
    public bool IsTurnList => RecordedRoom != null && Screen == Screen.Review && !CanGoBack;
    public bool CanReplayTurn => IsTurnList && Current.Replay != null;

    public string RecordingAction(bool still) => CanReplayTurn && !still ? "Повторить ход" : AcceptLabel;

    private Journey(int seed)
    {
        _session = CampaignSession.Open();
        _nextSeed = _seed = seed;
        _readOnly = true;
    }

    public static string EncounterName(Dungeon room) => room.Visit?.Name ?? Dungeon.Describe(room.Route, room.Depth).Name;

    public static Journey WatchBattle(BattleRecording recording, bool closeWindow = false, bool exported = false)
    {
        var room = recording.Solo?.Opening.Room ?? (recording.Party?.Battle ?? recording.Party!.LastBattle!).Room;
        string hall = EncounterName(room);
        var view = new Journey(recording.Solo?.Seed ?? recording.Party!.Seed)
        {
            RecordedRoom = room,
            RecordingLabel = recording.Complete ? hall : $"{hall} · Бой не завершён",
            ExitLabel = closeWindow ? "Выйти" : "В меню"
        };
        var rows = recording.Solo is { } solo
            ? ReviewRows(solo, chronological: true)
            : PartyTurns(recording.Party!, recording.PartyPositions);
        view.Show(Screen.Review, $"Последний бой · №{recording.Number}", rows, index: rows.Length > 1 ? 1 : 0);
        if (exported) view._message = $"Запись боя №{recording.Number} сохранена.";
        return view;
    }

    public void Review(bool readOnly = false)
    {
        if (Run == null || Exiting) return;
        var page = Overview(Run);
        if (!readOnly) Navigate(page);
        else
        {
            _readOnly = true;
            _parents.Clear();
            Show(page.Screen, page.Title, page.Rows);
        }
    }

    private static Choice ReviewChoice(Campaign run) =>
        new("Разбор боёв", $"Встреч {run.Encounters.Count}. Сравните прогноз с итогом хода. Решения не изменятся.",
            Open: () => Overview(run));

    private static Sheet Overview(Campaign run)
    {
        var entries = run.Encounters.Reverse().Select((log, index) =>
        {
            var room = log.Room;
            var where = room.Visit is { } visit ? $"{visit.Name} · {visit.Position}" :
                $"Этаж {room.Depth} · {Dungeon.Describe(room.Route, room.Depth).Name}";
            string prayer = log.Returned ? "Молитва о возврате сработала." : Prayers.Name(log.Prayer);
            return new Choice($"{run.Encounters.Count - index}. {where}", $"{CampMenu.Scout(room)}. {prayer}",
                Open: () => new(Screen.Review, where, ReviewRows(new BattleReview(run, log))));
        });
        string progress = $"{run.Rules.Name} · Сид {run.Seed}. {run.Hero.Name} · {run.Hero.Profile.Name}. " +
            $"Побед {run.Cleared} · Врагов убито {run.Kills} · Тактов {run.ElapsedTicks} · Возвратов {run.Returns}.";
        return new(Screen.Review, "Разбор боёв", [
            .. entries, new("Итоги похода", progress), FieldGuide.Link(() => Discoveries.Empty.Include(run))]);
    }

    private static Choice[] ReviewRows(BattleReview review, bool chronological = false)
    {
        var entries = review.Turns.Select((turn, i) =>
        {
            var before = turn.Before;
            var combat = new Combat(review.Hero, before, review.Seed);
            var forecast = combat.Preview(turn.Command);
            string detail = $"Итог · {Changes(before, turn.Result.Next)}." +
                CombatCue.Summary(turn.Result.Events, before.Enemies);
            int periodic = turn.Result.Events.Where(e => e.Kind == EventKind.Ailment).Sum(e => e.Amount);
            if (periodic > 0) detail += $" Урон от состояний {periodic}.";
            string Prediction(Command command, Forecast predicted)
            {
                string hint = command.Kind == ActionKind.Guard
                    ? GuardHint(review.Hero, combat.Stats, before.Enemies, predicted.Events, party: false)
                    : PathChanges(predicted.Events);
                string targets = Targets(predicted.Events, i => before.Enemies[i].Name);
                if (targets.Length > 0) hint = hint.Length > 0 ? $"{targets} · {hint}" : targets;
                return $"Прогноз · {Changes(before, predicted.Next)}." + (hint.Length == 0 ? "" : $" {hint}.");
            }
            if (forecast != null) detail += " " + Prediction(turn.Command, forecast);
            if (review.Defeat is { } defeat && defeat.Fatal == turn)
            {
                var cause = defeat.Cause;
                string reason = cause.Kind switch
                {
                    EventKind.Collapse => "Обвал",
                    EventKind.Wave => "Волна",
                    EventKind.WoundDamage => cause.Status is { } status ? EffectName(status) : "Раны",
                    _ when (uint)cause.Subject < before.Enemies.Count => before.Enemies[cause.Subject].Name,
                    _ => "Удар врага"
                };
                detail += $" Последний удар · {reason} ({cause.Amount}).";
            }
            if (review.Returned && turn.Result.Next.Over) detail += " Сработала молитва о возврате.";
            if (chronological) detail += RecordedHealth(turn.Result.Next);
            string label = chronological ? Name(turn.Command) : $"{i + 1} · {Name(turn.Command)}";
            var recorded = new Choice(label, detail, Replay: turn, ReplayHero: review.Hero);
            var alternatives = Alternatives(review.Hero, turn, combat).ToArray();
            return Choice.Cycle(alternatives, 0, "Сравнить приём", command =>
            {
                var row = recorded with { Practice = new(review, i, command) };
                if (command == turn.Command) return row;
                string target = command.TargetsEnemy() ? $" → {before.Enemies[command.Target].Name}" : "";
                string alternative = $"Вариант · {Name(command)}{target}. " +
                    $"{Prediction(command, combat.Preview(command)!)} В повторе вы увидите исходный ход.";
                return row with { Detail = alternative };
            });
        });
        var opening = review.Opening;
        string start = $"Здоровье {opening.Life} · Барьер {opening.Barrier} · Мана {opening.Mana}. {Prayers.Name(opening.Prayer)}.";
        start += CombatCue.Summary(opening.OpeningEvents, opening.Enemies);
        if (chronological) start += EnemyHealth(opening.Room) + OpeningMoves(opening.Room, opening.OpeningEvents);
        if (opening.Over) start += review.Returned ? " Сработала молитва о возврате." : " Бой завершился до первого решения.";
        var entrance = new Choice("До первого хода", start, ReplayHero: review.Hero) { Practice = new(review, 0) };
        return chronological ? [entrance, .. entries] : [.. entries.Reverse(), entrance];
    }

    private static string RecordedHealth(Battle battle) =>
        $" Здоровье героя · {battle.Life}." + EnemyHealth(battle.Room);

    private static string EnemyHealth(Dungeon room) =>
        $" Здоровье врагов · {string.Join(", ", room.Enemies.Select(enemy => $"{enemy.Name} {enemy.Health}"))}.";

    private static string OpeningMoves(Dungeon room, IEnumerable<BattleEvent> events)
    {
        var enemies = events.Where(e => e.Kind == EventKind.EnemyMove).Select(e => room.Enemies[e.Subject].Name);
        string moves = string.Join(" → ", enemies);
        return moves.Length == 0 ? "" : $" Ходы при входе · {moves}.";
    }

    private static IEnumerable<Command> Alternatives(Character hero, PlayedTurn turn, Combat combat)
    {
        yield return turn.Command;
        foreach (var command in new[] { Command.Guard, Command.Flask })
            if (command != turn.Command && combat.Blocked(command) == null)
                yield return command;
        foreach (var id in hero.Skills.Prepend(Domain.Abilities.SkillId.Basic))
            for (int target = 0; target < turn.Before.Enemies.Count; target++)
                foreach (var kind in new[] { ActionKind.Attack, ActionKind.Interrupt, ActionKind.Empower })
                {
                    var command = new Command(kind, id, target);
                    if (command != turn.Command && combat.Blocked(command) == null) yield return command;
                }
    }
}
