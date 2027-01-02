namespace BossOfTheDungeons.Presentation.Heroes;

public sealed record PathPreview(string Name, string Effect, string Branch, string Advice, string? Warning,
    string? Exclusion, string? Blocked)
{
    public const string Price = "Цена · 1 очко подкласса.";

    public static PathPreview Inspect(Character hero, Discipline id)
    {
        var branch = PathTalents.Branches(hero.Path).Single(b => b.Nodes.Contains(id));
        var node = PathTalents.Describe(id);
        var other = PathTalents.Excludes(id);
        string? exclusion = other == Discipline.None || hero.Has(id) || hero.Has(other) ? null :
            $"Выбор закроет «{PathTalents.Describe(other).Name}» до сброса.";
        return new(node.Name, node.Effect, branch.Name, branch.Advice, TalentPreview.Caution(hero, id),
            exclusion, PathTalents.Blocked(hero, id));
    }

    public string? Confirmation => Blocked == null && Exclusion != null
        ? $"Изучить «{Name}» за 1 очко? {Exclusion}" : null;

    internal void Append(Panel panel)
    {
        if (Exclusion != null) panel.Add(Exclusion, Tone.Red);
        panel.Add(Effect);
        if (Warning != null) panel.Add(Warning, Tone.Red);
        if (Blocked == null) panel.Add(Price, Tone.Teal);
        if (Advice.Length > 0) panel.Hint(Advice);
    }

    public string Detail
    {
        get
        {
            var panel = new Panel();
            Append(panel);
            return string.Join(" ", panel.Select(line => line.Text));
        }
    }
}

public sealed record PathRefund(string Question, string[] Losses, string Result, string? Blocked)
{
    public string Detail => Losses.Length == 0 ? $"Сброс талантов подкласса стоит {PathTalents.RefundPrice} золота." :
        $"{Question} Вы забудете {string.Join(", ", Losses.Select(name => $"«{name}»"))}. {Result}";

    internal void Append(Panel panel)
    {
        panel.Add(Question);
        foreach (var name in Losses) panel.Add($"Утрата: {name}", Tone.Red);
        panel.Add(Result);
    }

    public static PathRefund Inspect(Character hero)
    {
        const int price = PathTalents.RefundPrice;
        int count = hero.Disciplines.Count;
        string? blocked = count == 0 ? "Вы ещё не изучили таланты подкласса." :
            hero.Gold < price ? $"Нужно {price} золота. У вас {hero.Gold}." : null;
        string result = blocked == null
            ? $"Останется {hero.Gold - price} золота. Свободных очков подкласса будет {hero.PathPoints + count}. "
            : "";
        string points = count switch { 0 => "0 очков", 1 => "1 очко", _ => $"{count} очка" };
        return new($"Вернуть {points} за {price} золота?",
            [.. PathTalents.For(hero.Path).Where(hero.Has).Select(id => PathTalents.Describe(id).Name)],
            result + "Класс, подкласс, общие таланты и снаряжение сохранятся.", blocked);
    }
}
