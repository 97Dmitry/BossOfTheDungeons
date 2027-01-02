using BossOfTheDungeons.Tests.Persistence;
using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyRoomTests
{
    private const string Owner = PartyRoom.Local;
    private const string Guest = "guest";
    private static readonly JoinRequest Mage = new("Ива", CharacterClassEnum.Mage);
    private NetworkJournal? _disk;
    private PartyRoom _room;
    private RoomView _guest = null!;
    private bool _cannotRead;
    private Action<NetworkJournal>? _write;

    public PartyRoomTests()
    {
        _room = Create();
        Admit();
        Take(Owner, "ready-");
        Take(Guest, "ready-");
        Assert.NotNull(_disk);
        Assert.Equal(0, _disk.Revision);
    }

    private PartyRoom Create(bool resume = false)
    {
        var room = new PartyRoom(resume ? null : new PartyMember("Лис", CharacterClassEnum.Warrior),
            resume ? null : 2, resume ? null : 37,
            new InMemoryJournalStore(() => _cannotRead ? throw new IOException() : _disk,
            next => { if (_write == null) _disk = next; else _write(next); }),
            NetworkJournalJson.Instance, new PartyBoard());
        room.Updated += (client, view) => { if (client == Guest) _guest = view; };
        return room;
    }

    private void Admit()
    {
        Assert.True(_room.Join(Guest, Mage).Accepted);
        Take(Owner, "allow-");
    }

    private GameRequest Request(string who, string action, bool preview = false)
    {
        var view = who == Owner ? _room.HostView() : _guest;
        return view.Request(action, preview);
    }

    private GameRequest Pick(string who, string prefix)
    {
        var view = who == Owner ? _room.HostView() : _guest;
        return Request(who, Assert.Single(view.Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id);
    }

    private GameRequest Take(string who, string prefix)
    {
        var request = Pick(who, prefix);
        var reply = _room.Send(who, request);
        Assert.True(reply.Accepted, reply.Message);
        return request;
    }

    private void OpenGuestHero()
    {
        var reply = _room.Send(Guest, Request(Guest, "section-hero"));
        Assert.True(reply.Accepted, reply.Message);
        _guest = reply.State!;
    }

    [Fact]
    public void TheFirstTalentIsSuggestedByClassButTheGuestCanStillOpenTheWarriorsBranch()
    {
        OpenGuestHero();
        var suggested = Assert.Single(_guest.Choices, choice => choice.Id == "learn:Spark");
        Assert.Equal(suggested, _guest.Choices.First(choice => choice.Id.StartsWith("learn:", StringComparison.Ordinal)));
        Assert.Contains("Старт", suggested.Label);
        Assert.Contains("Пиромант", suggested.Label);
        Assert.Contains(_guest.Lines, line => line.Contains("Урон огнём"));
        Assert.Single(_guest.Choices, choice => choice.Label.StartsWith("Старт", StringComparison.Ordinal));
        var preview = _room.Send(Guest, Request(Guest, "learn:Might", preview: true));
        Assert.Contains(preview.Preview!, line => line.Contains("Сила и удары") && line.Contains("1 очко"));
        Assert.Empty(_disk!.Commits);
        Take(Guest, "learn:Might");
        var restored = _disk.Restore();
        Assert.True(restored.Heroes[1].Has(Talent.Might));
        Assert.DoesNotContain(_guest.Choices, choice => choice.Label.StartsWith("Старт", StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyTheWarriorWhoLearnedMeteorCanSkipTemperedBladeAndKeepTheShortcutAfterReload()
    {
        // Earn enough points to finish a branch and buy the neighbouring talent.
        var run = PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Warrior)], 348);
        PartyCampaignTests.Through(run, 5);
        for (int seat = 0; seat < 2; seat++)
            Assert.True(run.Play(seat, new PartyDecision.Personal(seat, new Decision.Refund())));
        foreach (var talent in new[] { Talent.Might, Talent.Edge, Talent.Crusher })
            Assert.True(run.Play(1, new PartyDecision.Personal(1, new Decision.Learn(talent))));
        _disk = PartyHistory.Journal(run);
        _room = Create(resume: true);
        Assert.True(_room.Join(Guest, new("Ива", CharacterClassEnum.Warrior)).Accepted);
        Take(Owner, "allow-");
        Take(Guest, "resume-");
        Take(Owner, "resume-");

        const string shortcut = "learn:SawEdge";
        OpenGuestHero();
        Assert.DoesNotContain(_guest.Choices, choice => choice.Id == shortcut);
        var meteor = _room.Send(Guest, Request(Guest, "learn:Meteor", preview: true));
        Assert.True(meteor.Accepted, meteor.Message);
        Assert.Contains(meteor.Preview!, line => line.Contains("Зубчатая кромка"));
        Assert.Contains(meteor.Preview!, line => line.Contains("Вдребезги"));
        Take(Guest, "learn:Meteor");

        var before = _disk;
        Take(Owner, "section-hero");
        OpenGuestHero();
        Assert.DoesNotContain(_room.HostView().Choices, choice => choice.Id == shortcut);
        Assert.False(_room.Send(Owner, Request(Owner, shortcut)).Accepted);
        Assert.False(_room.Send(Owner, Request(Owner, shortcut, preview: true)).Accepted);
        var offer = Assert.Single(_guest.Choices, choice => choice.Id == shortcut);
        var firstTwo = _guest.Choices.Where(choice => choice.Id.StartsWith("learn:", StringComparison.Ordinal)).Take(2);
        Assert.All(firstTwo, choice => Assert.Contains("Переход", choice.Label));
        Assert.Contains("Зубчатая кромка", offer.Label);
        var preview = _room.Send(Guest, Request(Guest, shortcut, preview: true));
        Assert.True(preview.Accepted, preview.Message);
        Assert.Contains(preview.Preview!, line => line.Contains("Метеор") && line.Contains("Закалённое лезвие"));
        Assert.Contains(preview.Preview!, line => line.Contains("+2 физического урона"));
        var page = PartyTerminal.PageFor(_guest, null, preview.Preview);
        int selected = Array.IndexOf(_guest.Choices, offer);
        foreach (var (width, height) in new[] { (42, 16), (75, 24), (76, 16), (120, 36) })
        {
            string text = Layout.Render(page, selected, 0, width, height, false, ascii: true).Text;
            Assert.Contains("Переход", text);
            Assert.Contains("1 очко", text);
            Assert.All(text.Split('\n'), line => Assert.True(line.Length < width));
        }
        Assert.Same(before, _disk);

        var request = Take(Guest, shortcut);
        Assert.True(_room.Send(Guest, request).Accepted);
        Assert.Equal(before.Revision + 1, _disk.Revision);
        var learned = Assert.Single(_disk.Commits[^1].Decisions);
        Assert.Equal(new PartyDecision.Personal(1, new Decision.Learn(Talent.SawEdge)), learned);
        var restored = _disk.Restore();
        Assert.Empty(restored.Heroes[0].Learned);
        var hero = restored.Heroes[1];
        Assert.Equal(hero.Level - 5, hero.Points);
        Assert.True(hero.Has(Talent.SawEdge));
        Assert.False(hero.Has(Talent.Temper));
        Assert.Contains(_guest.Choices, choice => choice.Id == "learn:SteelGrip");
        Assert.Contains(_guest.Choices, choice => choice.Id == "learn:Temper");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ThePickaxeCrossingIsPersonalAndSurvivesReopeningTheRoom(int seat)
    {
        var run = PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Warrior)], 348);
        PartyCampaignTests.Through(run, 5);
        for (int i = 0; i < 2; i++)
            Assert.True(run.Play(i, new PartyDecision.Personal(i, new Decision.Refund())));
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher, Talent.Meteor })
            Assert.True(run.Play(seat, new PartyDecision.Personal(seat, new Decision.Learn(id))));
        _disk = PartyHistory.Journal(run);
        _room = Create(resume: true);
        Assert.True(_room.Join(Guest, new("Ива", CharacterClassEnum.Warrior)).Accepted);
        Take(Owner, "allow-");
        Take(Guest, "resume-");
        Take(Owner, "resume-");
        Take(Owner, "section-hero");
        OpenGuestHero();

        const string crossing = "learn:StoneGrip";
        string buyer = seat == 0 ? Owner : Guest;
        string partner = seat == 0 ? Guest : Owner;
        var before = _disk;
        Assert.False(_room.Send(partner, Request(partner, crossing)).Accepted);
        var preview = _room.Send(buyer, Request(buyer, crossing, preview: true));
        Assert.True(preview.Accepted, preview.Message);
        Assert.Contains(preview.Preview!, line => line.Contains("Метеор") && line.Contains("Обух кирки"));
        Assert.Same(before, _disk);
        Take(buyer, crossing);
        var restored = _disk.Restore();
        Assert.True(restored.Heroes[seat].Has(Talent.StoneGrip));
        Assert.False(restored.Heroes[seat].Has(Talent.PickHead));
        Assert.Empty(restored.Heroes[1 - seat].Learned);
        Assert.Equal(run.Heroes[seat].Stats().Defense.Armor + 12, restored.Heroes[seat].Stats().Defense.Armor);
    }

    [Fact]
    public void PurchaseRetriesReuseTheBuyersReceiptWithoutChargingTwice()
    {
        var bought = Take(Guest, "skill:Cover");
        var query = Assert.IsType<GameRequest>(PartyTerminal.Parse(_guest, $"!{bought.Id:N}"));
        Assert.Equal(_guest.Sequence, query.Sequence);
        Assert.Equal(1, _room.Send(Guest, query).AppliedAt);
        Assert.False(_room.Send(Owner, query).Accepted);
        Assert.Single(_disk!.Commits);
    }

    [Fact]
    public void NoPublicFieldOrRecipientSecretsBeforeFreshApproval()
    {
        _room.Leave(Guest);
        var unknown = _room.Send("nobody", Request(Owner, "buy:0"));
        Assert.Null(unknown.State);
        Assert.False(unknown.Accepted);
        Assert.False(_room.Join("nobody", Mage with { Name = "Ива\x1b[2J" }).Accepted);
        Assert.False(_room.Join("nobody", Mage with { Edition = 99 }).Accepted);
        var reply = _room.Join("nobody", Mage);
        Assert.True(reply.Accepted);
        Assert.Null(reply.State);
        Assert.DoesNotContain(_guest.Ticket!, reply.Message);
        var allow = Pick(Owner, "allow-");
        Take(Owner, "deny-");
        Assert.False(_room.Send(Owner, allow).Accepted);
        Assert.False(_room.Send("nobody", Request(Guest, "skill:Cover")).Accepted);
    }

    [Fact]
    public async Task OnlyOneConcurrentPurchaseAtTheSameRevisionCanSucceed()
    {
        var command = Request(Guest, "skill:Cover");
        var other = Request(Owner, "skill:Cover");
        var replies = await Task.WhenAll(Task.Run(() => _room.Send(Guest, command)),
            Task.Run(() => _room.Send(Owner, other)));
        var success = Assert.Single(replies, reply => reply.Accepted);
        Assert.Equal(1, success.AppliedAt);
        var run = _disk!.Restore();
        Assert.Equal(34, run.Heroes.Sum(h => h.Gold));
        Assert.Single(run.History);
        Assert.Single(_disk.Commits);
        Assert.Equal(1, _guest.Revision);
    }

    [Fact]
    public void DuplicateAfterLaterActionsAndRestartKeepsItsOwnAppliedRevision()
    {
        var purchase = Take(Guest, "skill:Cover");
        Take(Owner, "skill:Bandage");
        _room = Create(resume: true);
        Admit();
        var copy = _room.Send(Guest, purchase);
        Assert.True(copy.Accepted);
        Assert.Equal(1, copy.AppliedAt);
        Assert.Equal(2, copy.State!.Revision);
        Assert.Equal(purchase.Id, copy.State.LastRequest);
        Assert.False(_room.Send(Guest, purchase with { Action = "skill:Bandage" }).Accepted);
        Assert.False(_room.Send(Guest, purchase with { Generation = 2 }).Accepted);
        Assert.False(_room.Send(Guest, purchase with { Attempt = Guid.NewGuid() }).Accepted);
        Assert.False(_room.Send(Guest, purchase with { Id = Guid.NewGuid() }).Accepted);
        Assert.Equal(2, _disk!.Restore().Heroes[1].Gold);
        Assert.Equal(2, _disk.Revision);
    }

    [Fact]
    public void WithdrawnVotesAndSupersededConnectionsCannotAuthorizeAnotherEntrance()
    {
        Take(Owner, "enter:shelter");
        var old = Pick(Guest, "yes-");
        Take(Owner, "no-");
        Take(Owner, "enter:treasury");
        Assert.False(_room.Send(Guest, old).Accepted);
        Take(Owner, "yes-");
        string ticket = _guest.Ticket!;
        var last = Pick(Guest, "yes-");
        var replacement = _room.Join("new", Mage with { Ticket = ticket });
        Assert.True(replacement.Accepted);
        Assert.NotEqual(ticket, replacement.State!.Ticket);
        Assert.False(_room.Send(Guest, last).Accepted);
        Assert.False(_room.Send("new", last).Accepted);
        Assert.False(_room.Join("stale", Mage with { Ticket = ticket }).Accepted);
        Assert.Empty(_disk!.Commits);
        Assert.Contains(replacement.State.Lines, s => s.Contains("Пауза"));
        _room.Leave(Guest);
        Take(Owner, "resume-");
        var resume = Assert.Single(replacement.State.Choices);
        Assert.True(_room.Send("new", Request(Owner, resume.Id)).Accepted);
        Assert.Contains(_room.HostView().Choices, c => c.Id == "enter:treasury");
    }

    [Fact]
    public async Task LastConfirmationAndCancellationHaveOnlyOneWinner()
    {
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Assert.Empty(_disk!.Commits);
        var yes = Pick(Guest, "yes-");
        var no = Pick(Owner, "no-");
        var answers = await Task.WhenAll(Task.Run(() => _room.Send(Guest, yes)),
            Task.Run(() => _room.Send(Owner, no)));
        Assert.Single(answers, reply => reply.Accepted);
        Assert.Equal(answers[0].Accepted ? 1 : 0, _disk.Revision);
        if (answers[0].Accepted)
        {
            Assert.True(_room.Send(Guest, yes).Accepted);
            Assert.Equal(3, Assert.Single(_disk.Commits).Decisions.Length);
        }
        Assert.Null(_disk.Restore().Pending);
    }

    [Fact]
    public void FailedWriteLeavesTheLastPublishedStateAndRequiresAGroupResume()
    {
        _write = _ => throw new IOException();
        var command = Request(Guest, "skill:Cover");
        Assert.False(_room.Send(Guest, command).Accepted);
        Assert.Contains("Золото 32", string.Join(' ', _guest.Lines));
        Assert.Empty(_disk!.Commits);
        Assert.False(_room.Send(Guest, command).Accepted);
        _write = null;
        Take(Owner, "resume-");
        Assert.False(_room.Send(Guest, command).Accepted);
        Take(Guest, "resume-");
        Assert.False(_room.Send(Guest, command).Accepted);
        Assert.Empty(_disk.Commits);
        Take(Guest, "skill:Cover");
        Assert.Equal(2, _disk.Restore().Heroes[1].Gold);
    }

    [Fact]
    public void UncertainSaveReplacementRequiresReadbackBeforePublishingTheRevision()
    {
        _write = next =>
        {
            Assert.Equal(0, _room.HostView().Revision);
            _disk = next;
            throw new IOException();
        };
        var command = Take(Guest, "skill:Cover");
        Assert.Equal(1, _room.HostView().Revision);
        Assert.Equal(1, _room.Send(Guest, command).AppliedAt);
        Assert.Single(_disk!.Commits);
    }

    [Fact]
    public void UnreadableStateAfterWriteStopsAdmissionAndFurtherCommands()
    {
        _write = _ => throw new IOException();
        _cannotRead = true;
        Assert.False(_room.Send(Guest, Request(Guest, "skill:Cover")).Accepted);
        _cannotRead = false;
        _write = null;
        Assert.Empty(_room.HostView().Choices);
        Assert.False(_room.Send(Owner, Request(Owner, "enter:shelter")).Accepted);
        Assert.False(_room.Join("new", Mage with { Ticket = _guest.Ticket }).Accepted);
    }

    [Fact]
    public void PrivatePreviewIsNotAnActionAndDoesNotAdvanceTheBattle()
    {
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        var enter = Take(Guest, "yes-");
        Assert.Equal(1, _room.Send(Guest, enter).AppliedAt);
        var battle = _disk!.Restore().Battle!;
        string actor = battle.ActiveSeat == 0 ? Owner : Guest;
        var request = Request(actor, "hit:basic:0", true);
        long seq = _guest.Sequence;
        Assert.False(_room.Send(actor == Owner ? Guest : Owner, request).Accepted);
        var preview = _room.Send(actor, request);
        Assert.True(preview.Accepted);
        Assert.NotEmpty(preview.Preview!);
        Assert.Equal(seq, _guest.Sequence);
        Assert.Equal(battle.Time, _disk.Restore().Battle!.Time);
        Assert.Single(_disk.Commits);
        var hit = request with { Id = Guid.NewGuid(), Preview = false };
        Assert.True(_room.Send(actor, hit).Accepted);
        Assert.True(_room.Send(actor, hit).Accepted);
        Assert.Equal(2, _disk.Revision);
    }

    [Fact]
    public void SameActionAndRevisionCannotRetargetAnOldScreenAfterAVote()
    {
        var request = Pick(Guest, "skill:Cover");
        Take(Owner, "enter:shelter");
        Take(Owner, "no-");
        Assert.Equal(request.Revision, _guest.Revision);
        Assert.NotEqual(request.Sequence, _guest.Sequence);
        Assert.Contains(_guest.Choices, choice => choice.Id == request.Action);
        Assert.False(_room.Send(Guest, request).Accepted);
        Assert.Empty(_disk!.Commits);
        var current = request with { Sequence = _guest.Sequence };
        Assert.True(_room.Send(Guest, current).Accepted);
        Assert.Equal(1, _room.Send(Guest, current).AppliedAt);
        Assert.Single(_disk.Commits);
    }

    [Fact]
    public void SharedBattleContainsPublicStateAndNeverAViewersPrivateChoicesOrPreview()
    {
        Assert.Null(_guest.Battle);
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Take(Guest, "yes-");
        var room = Assert.IsType<RoomBattle>(_guest.Battle);
        Assert.True(room.ValidFor(1));
        Assert.False(room.ValidFor(2));
        var host = Assert.IsType<RoomBattle>(_room.HostView().Battle);
        Assert.Equal(host.Heroes.Select(h => h.Class), room.Heroes.Select(h => h.Class));
        Assert.Equal(host.Enemies.Select(h => h.Health), room.Enemies.Select(h => h.Health));
        Assert.All(room.Heroes, h => Assert.True(h.Online));
        var bytes = System.Text.Json.JsonSerializer.Serialize(room);
        foreach (var field in new[] { "Inventory", "Choices", "Ticket", "Seed", "Price", "Prize", "Gold" })
            Assert.DoesNotContain(field, bytes);
        string actor = room.ActiveSeat == 0 ? Owner : Guest;
        var request = Request(actor, "hit:basic:0", true);
        Assert.True(_room.Send(actor, request).Accepted);
        Assert.Equal(bytes, System.Text.Json.JsonSerializer.Serialize(_guest.Battle));
        Assert.True(_room.Send(actor, request with { Preview = false, Id = Guid.NewGuid() }).Accepted);
        Assert.Equal(bytes, System.Text.Json.JsonSerializer.Serialize(room));
        Assert.NotEmpty(_guest.Battle!.Events);
        _room.Leave(Guest);
        var paused = _room.HostView().Battle!;
        Assert.False(paused.Heroes[1].Online);
        Assert.True(paused.Heroes[0].Online);
    }

    [Fact]
    public void TheLastVoteForTheCacheIsTheOnlyChargeEvenAfterAHostRestart()
    {
        for (int floor = 1; floor <= 2; floor++)
        {
            Take(Owner, "enter:shelter");
            Take(Owner, "yes-");
            Take(Guest, "yes-");
            while (_guest.Battle is { } battle)
            {
                string actor = battle.ActiveSeat == 0 ? Owner : Guest;
                var hits = (actor == Owner ? _room.HostView() : _guest).Choices.Where(c => c.Id.StartsWith("hit:"));
                Take(actor, hits.First().Id);
            }
        }
        var saved = _disk!;
        var balances = saved.Restore().Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        Take(Owner, "cache:open");
        Assert.Contains(_guest.Lines, l => l.Contains("Тайник у колодца"));
        Take(Guest, "yes-");
        Assert.Same(saved, _disk);
        Take(Owner, "no-");
        Assert.Same(saved, _disk);
        Take(Owner, "cache:open");
        Take(Owner, "yes-");
        var last = Take(Guest, "yes-");
        Assert.Equal(saved.Revision + 1, _disk!.Revision);
        Assert.Equal(3, _disk.Commits[^1].Decisions.Length);
        _room = Create(resume: true);
        Admit();
        Assert.Equal(_disk.Revision, _room.Send(Guest, last).AppliedAt);
        Assert.True(_disk.Restore().CacheResult!.Opened);
        Assert.Equal(balances.Select(b => (b.Gold - 6, b.Shards + 2)),
            _disk.Restore().Heroes.Select(h => (h.Gold, h.Shards)));
    }

    [Fact]
    public void TheLastStrikeSurvivesTheTransitionToCampButNotTheNextDecision()
    {
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Take(Guest, "yes-");
        while (_guest.Battle is { } battle)
        {
            Assert.Null(_guest.FinalBattle);
            Take(battle.ActiveSeat == 0 ? Owner : Guest, "hit:basic:0");
        }
        var final = Assert.IsType<RoomBattle>(_guest.FinalBattle);
        Assert.True(final.ValidFor(1));
        Assert.All(final.Enemies, e => Assert.Equal(0, e.Health));
        Assert.Contains(final.Events, e => e.Kind == EventKind.Death);
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Take(Guest, "yes-");
        Assert.Null(_guest.FinalBattle);
        Assert.NotNull(_guest.Battle);
    }

    [Fact]
    public void BattleAnimationIdentifiesTheSkillAndTheMoveThatDealtEachHit()
    {
        var run = PartyCampaign.Start([new("Ива", CharacterClassEnum.Mage), new("Лис", CharacterClassEnum.Mage)], 37);
        var battle = PartyBattle.Begin(run.Heroes, run.Scout(Route.Shelter), run.Seed, scaleLife: false);
        var actor = Assert.IsType<int>(battle.ActiveSeat);
        var forecast = Assert.IsType<PartyForecast>(battle.Preview(new(actor, Command.Attack(SkillId.FireBall))));
        var frame = RoomBattle.Capture(forecast.Next, _ => true);
        var strike = Assert.Single(frame.Events, e => e.Kind == EventKind.Strike);
        Assert.Equal(SkillId.FireBall, strike.Skill);
        Assert.Null(strike.ExecutedMove);
        Assert.False((frame with { Events = [strike with { ExecutedMove = (Move)999 }] }).ValidFor(actor));

        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Take(Guest, "yes-");
        for (int i = 0; i < 10; i++)
        {
            var scene = Assert.IsType<RoomBattle>(_guest.Battle);
            int hit = Array.FindIndex(scene.Events, e => e.Kind == EventKind.EnemyStrike);
            if (hit >= 0)
            {
                var cause = scene.Events.Take(hit).Last(e => e.Kind == EventKind.EnemyMove);
                Assert.NotNull(cause.ExecutedMove);
                Assert.Equal(cause.ExecutedMove, scene.Events[hit].ExecutedMove);
                return;
            }
            Take(scene.ActiveSeat == 0 ? Owner : Guest, "guard");
        }
        Assert.Fail("Ожидался удар врага.");
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void MixedClientsKeepTheirPartyStatusAndPreviewVisible(int width, int height)
    {
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Take(Guest, "yes-");
        var page = PartyTerminal.PageFor(_guest, null, ["Самостоятельный прогноз"]);
        Assert.NotNull(page.Draw);
        Assert.True(page.Animated);
        var frame = Layout.Render(page, 0, 0, width, height, false);
        Assert.Contains("Ход", frame.Text);
        Assert.Contains("Прогноз", frame.Text);
        if (width >= 100)
        {
            Assert.Contains("Вы · Ива", frame.Text);
            Assert.Contains("Лис", frame.Text);
            Assert.Contains("100%", frame.Text);
            Assert.Contains("█", frame.Text);
            Assert.NotEqual(Layout.Render(page, 0, 0, width, height, true).Text,
                Layout.Render(page, 0, 0, width, height, true, phase: 1).Text);
        }
        Assert.Equal(height, frame.Text.Split('\n').Length);
        Assert.All(frame.Text.Split('\n'), line => Assert.True(line.Length < width));
        Assert.DoesNotContain(_guest.Ticket!, frame.Text);
        var plain = Layout.Render(page, 0, 0, width, height, false, ascii: true);
        Assert.DoesNotContain("█", plain.Text);
    }
}
