namespace BossOfTheDungeons.Presentation.Rendering;

internal enum Tone
{
    Night, Slate, Raised, Rust, Edge, Copper, Paper, Dim, Gold, Teal, Red, Green, Blue, Violet,
    Ember, Wine, Mist, Steel, Coal, Grotto, Patina, Indigo, Cobalt
}

internal readonly record struct Line(string Text, Tone Color = Tone.Paper, string? Compact = null, bool Center = false)
{
    public string Fit(int width) => Text.Length <= width ? Text : Compact ?? Text;
}

internal sealed class Panel : List<Line>
{
    public void Add(string text, Tone color = Tone.Paper, string? compact = null) =>
        Add(new Line(text, color, compact));

    public void Space() => Add("");
    public void Title(string text) => Add(text, Tone.Gold);
    public void Hint(string text) => Add(text, Tone.Dim);
    public void Center(string text, Tone color) => Add(new Line(text, color, Center: true));
}

internal sealed record Option(string Label, string Value = "", Tone Color = Tone.Paper, string? Blocked = null,
    string? Marker = null);

internal sealed record Page(string Title, IReadOnlyList<Option> Options, Func<int, Panel> Details)
{
    public string? CompactTitle { get; init; }
    public string Tag { get; init; } = "BOSS OF THE DUNGEONS";
    public Panel Header { get; init; } = [];
    // Supplemental content only. Narrow terminals show just the menu and details.
    public Func<int, Portrait?>? Aside { get; init; }
    public string? Adjust { get; init; }
    public string? Footer { get; init; }
    public string? Notice { get; init; }
    public bool CanHelp { get; init; } = true;
    public bool FreeText { get; init; }
    public Action<Layout>? Draw { get; init; }
    public bool Animated { get; init; }
    public bool PlayImpact { get; init; }
    public BattleReel? Reel { get; init; }
    public int Segment { get; init; }
    public bool Horizontal { get; init; }
    public IReadOnlyList<Key> Shortcuts { get; init; } = [];
}
