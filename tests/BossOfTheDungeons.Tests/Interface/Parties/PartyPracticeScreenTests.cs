using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PartyPracticeScreenTests
{
    private sealed class MotionTerminal(params string[] commands) : ITerminal
    {
        private readonly ScriptedTerminal _script = new(commands) { Width = 120, Height = 36 };
        public IReadOnlyList<string> Frames => _script.Frames;
        public int Remaining => _script.Remaining;
        public List<(int Frame, BattleReel Reel)> Impacts { get; } = [];

        public Input Read(Page page, int selected, int scroll, bool editing = false)
        {
            if (page.PlayImpact && page.Reel is { } reel) Impacts.Add((Frames.Count, reel));
            return _script.Read(page, selected, scroll, editing);
        }
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, false)]
    [InlineData(120, 36, false)]
    public void ThePartnerCanDeclineThenAcceptTheShieldAndUndoTheWholeMove(int width, int height, bool ascii)
    {
        var party = PartyReplayTests.Fight(3);
        int actor = party.Battle!.ActiveSeat!.Value;
        int partner = (actor + 1) % 3;
        Assert.True(party.Play(actor, new PartyDecision.Brace(actor, partner)));
        Assert.True(party.Play(partner, new PartyDecision.Confirm(partner, party.Pending!.Number)));
        var recording = BattleRecording.Capture(new SavedRun(PartyHistory.Journal(party)));
        var original = recording.Party!.History.ToArray();
        var terminal = new ScriptedTerminal("s", "t", "f", "0", "", "2", "", "", "u", "0", "g", "c", "0", "0", "q")
        { Width = width, Height = height, Ascii = ascii };

        ConsoleGame.Watch(recording, new Menu(terminal));

        var frames = terminal.Frames;
        var dot = ascii ? '.' : '·';
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("T проба хода", frames[1]);
        Assert.Contains("G доиграть", frames[1]);
        Assert.Contains($"Ход {dot} Герой {actor + 1}", frames[2]);
        Assert.Contains("Щит к щиту", frames[3]);
        Assert.Contains("по 1 м.", frames[3]);
        Assert.Equal(frames[2], frames[4]);
        Assert.Contains($"Ответ {dot} Герой {partner + 1}", frames[5]);
        Assert.Contains("Отказаться", frames[5]);
        Assert.Equal(frames[2], frames[6]);
        Assert.Equal(frames[5], frames[7]);
        Assert.Contains($"Ход {dot} Герой {party.Battle.ActiveSeat + 1}", frames[8]);
        Assert.Equal(frames[2], frames[9]);
        Assert.Equal(frames[1], frames[10]);
        Assert.Contains($"Ход {dot} Герой {party.Battle.ActiveSeat + 1}", frames[11]);
        Assert.Contains("Сравнение с записью", frames[12]);
        Assert.Equal(frames[11], frames[13]);
        Assert.Equal(frames[1], frames[14]);
        Assert.Equal(original, recording.Party.History);
        Assert.All(frames, frame => Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width)));
    }

    [Fact]
    public void CoverProtectsThePartnerWithoutRequestingASharedShieldVote()
    {
        var recording = BattleRecordingFile.Read(BattleExamples.PathTo("brace"));
        var terminal = new MotionTerminal("w", "t", "s", "s", "f", "0", "", "e", "s", "0", "u", "0", "q");

        ConsoleGame.Watch(recording, new Menu(terminal));

        var frames = terminal.Frames;
        Assert.Contains("Прикрытие → Герой 2", frames[4]);
        Assert.Contains("Цель · Герой 2", frames[5]);
        Assert.Contains("Барьер +", frames[5]);
        Assert.Contains("Ход · Герой 2", frames[7]);
        Assert.Contains("Прикрытие · барьер +", frames[9]);
        var (frame, reel) = Assert.Single(terminal.Impacts);
        Assert.Equal(7, frame);
        Assert.Equal((BattleReel.Action.Aid, SkillId.Cover, 1), (reel[0].Kind, reel[0].Skill, reel[0].Seat));
        Assert.Equal(frames[4], frames[11]);
        Assert.Equal(frames[1], frames[12]);
    }

    [Fact]
    public void TheMageCanRefuseTheSparkThenReturnAndSeeTheVipersDamageOnASmallScreen()
    {
        var recording = BattleRecordingFile.Read(BattleExamples.PathTo("spark"));
        var terminal = new ScriptedTerminal("w", "t", "", "", "2", "", "", "", "0", "g", "0", "q")
        { Width = 42, Height = 16 };

        ConsoleGame.Watch(recording, new Menu(terminal));

        var frames = terminal.Frames;
        Assert.Contains("Искра жизни · Герой 3 · +22 Ж", frames[2]);
        Assert.Contains("Ответ · Герой 3", frames[4]);
        Assert.Equal(frames[2], frames[5]);
        Assert.Contains("Искра жизни · Герой 3 · +22 Ж", frames[8]);
        Assert.Contains("Ход · Герой 3  Ж 14/90", frames[8]);
        Assert.Contains("Ход · Герой 3  Ж 14/90", frames[10]);
        Assert.Equal(frames[1], frames[11]);
    }

    [Fact]
    public void ReplayingTheLastRescueVoteAsksBothTheRescuerAndTheFallenHeroAgain()
    {
        var store = ExampleSave.Open("revival.json");
        var bytes = store.Journal!.ToArray();
        var source = store.ReadForReview()!.Party!;
        var history = source.History.ToArray();
        var terminal = new MotionTerminal("r", "s", "s", "t", "f", "0", "", "", "u", "", "", "", "e", "s", "0", "u", "0", "q");

        PartyReview.Open(source, new Menu(terminal));

        var frames = terminal.Frames;
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Ход · Герой 1 Ива", frames[4]);
        Assert.Contains("Искра жизни · −1", frames[5]);
        Assert.Contains("Ответ · Герой 1 Ива", frames[7]);
        Assert.Contains("Ответ · Герой 3 Огонь", frames[8]);
        Assert.Equal(frames[4], frames[9]);
        Assert.Equal(frames[7], frames[10]);
        Assert.Equal(frames[8], frames[11]);
        var (frame, reel) = Assert.Single(terminal.Impacts);
        Assert.Equal(12, frame);
        Assert.Equal((BattleReel.Action.Raise, 2), (reel[0].Kind, reel[0].Seat));
        Assert.Contains("Искра жизни +", frames[14]);
        Assert.Equal(frames[4], frames[16]);
        Assert.Equal(frames[3], frames[17]);
        Assert.Equal(history, source.History);
        Assert.Equal(bytes, store.Journal);
        Assert.Null(store.Chronicle);
    }

    [Fact]
    public void AWinCanBeUndoneAndReplayedFromTheLastRecordedBlow()
    {
        var recording = BattleRecording.Capture(ExampleSave.Open("party.json").ReadForReview()!);
        var terminal = new ScriptedTerminal("w", "t", "", "u", "", "t", "0", "q")
        { Width = 120, Height = 36 };

        ConsoleGame.Watch(recording, new Menu(terminal));

        var frames = terminal.Frames;
        Assert.DoesNotContain("G доиграть", frames[1]);
        Assert.Contains("Итог пробы", frames[3]);
        Assert.Contains("Победа", frames[3]);
        Assert.Equal(frames[2], frames[4]);
        Assert.Equal(frames[3], frames[5]);
        Assert.Equal(frames[2], frames[6]);
        Assert.Equal(frames[1], frames[7]);
        Assert.True(recording.Party!.LastBattle!.Won);
    }

    [Fact]
    public void TheRosterAndCampPurchasesCannotStartAPracticeFight()
    {
        var source = ExampleSave.Open("party.json").ReadForReview()!.Party!;
        var terminal = new ScriptedTerminal("1", "0", "t", "g", "s", "t", "g", "q");

        PartyReview.Open(source, new Menu(terminal));

        var frames = terminal.Frames;
        Assert.All(frames.Skip(2), frame => Assert.DoesNotContain("T проба хода", frame));
        Assert.Equal(frames[2], frames[4]);
        Assert.Equal(frames[5], frames[7]);
    }
}
