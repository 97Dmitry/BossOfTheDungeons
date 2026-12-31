using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Presentation.Parties;

namespace BossOfTheDungeons.Presentation.Campaigns;

public static class ConsoleGame
{
    public static string SafeText(string text) => Terminal.SafeText(text);

    public static void Review(SavedRun saved, bool plain, bool ascii, bool still)
    {
        using var terminal = new Terminal(plain, ascii, still);
        var menu = new Menu(terminal);
        if (saved.Party is { } party) PartyReview.Open(party, menu);
        else Chronicle.ReadOnly(saved.Solo!, menu);
    }

    public static void Watch(BattleRecording recording, bool plain, bool ascii, bool still)
    {
        using var terminal = new Terminal(plain, ascii, still);
        Watch(recording, new Menu(terminal));
    }

    internal static void Watch(BattleRecording recording, Menu menu)
    {
        string status = recording.Complete ? "завершён" : "не завершён";
        string title = $"Последний бой · №{recording.Number} · {status}";
        if (recording.Party is { } party) PartyReview.Watch(party, recording.PartyPositions, title, menu);
        else Chronicle.ShowTurns(recording.Solo!, menu, recordingTitle: title);
    }

    public static (int ExitCode, bool? CreateNetworkGame, bool Workshop) Play(ICampaignStore? store, int? seed,
        bool plain, bool ascii, bool still)
    {
        using var terminal = new Terminal(plain, ascii, still);
        var menu = new Menu(terminal);
        var game = new Game(menu, store, seed);
        int result = game.Run();
        if (result != 0) Console.Error.WriteLine(menu.Warning);
        return (result, game.NetworkHost, game.Workshop);
    }
}
