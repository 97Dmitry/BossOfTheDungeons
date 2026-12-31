namespace BossOfTheDungeons.Tests.Interface;

// Each read consumes exactly one input, so an unexpected extra prompt fails the script.
internal sealed class ScriptedTerminal(params string[] inputs) : ITerminal
{
    private readonly Queue<string> _lines = new(inputs);
    public bool Ascii { get; init; }
    public int Width { get; init; } = 100;
    public int Height { get; init; } = 25;
    public List<string> Frames { get; } = [];
    public int Remaining => _lines.Count;

    public Input Read(Page page, int selected, int scroll, bool editing = false)
    {
        var frame = Layout.Render(page, selected, scroll, Width, Height, false, ascii: Ascii);
        Frames.Add(frame.Text);
        if (!_lines.TryDequeue(out var line))
            throw new InvalidOperationException(
                $"На экране {Frames.Count} ({Width}×{Height}) закончились команды сценария.\n{frame.Text}");
        return editing ? new Input(Key.Pick, Text: line) : Input.Parse(line).On(frame);
    }
}
