using BossOfTheDungeons.Presentation.Parties.Board;

namespace BossOfTheDungeons.Presentation.Parties;

public sealed partial class PartyTerminal
{
    private string? _notice;

    internal static Page PageFor(RoomView view, string? notice, string[]? preview)
    {
        var story = VisibleStory(view);
        // Keep the offer and its consequences above the host and receipt on a narrow screen.
        int first = story == null ? -1 : Array.FindIndex(view.Lines,
            line => line.StartsWith(story.Title + " · ", StringComparison.Ordinal));
        IEnumerable<string> lines = first > 0 ? view.Lines.Skip(first).Concat(view.Lines.Take(first)) : view.Lines;
        var options = view.Choices.Select(choice => new Option(Terminal.SafeText(choice.Label),
            Color: choice.Id.StartsWith("handoff:", StringComparison.Ordinal) ? Tone.Ember : Tone.Paper)).ToArray();
        if (options.Length == 0) options = [new("Ожидание", Color: Tone.Dim)];
        Panel Describe(int selected)
        {
            var panel = new Panel();
            if (preview != null)
            {
                panel.Title(view.IsPractice && view.Choices.Length > 0 && view.Choices[selected].PreviewOnly()
                    ? "Сравнение с записью · Esc закрыть"
                    : view.Choices.Length > 0 && view.Choices[selected].PreviewOnly()
                    ? "Примерка · без оплаты · Esc закрыть"
                    : "Прогноз · Enter принять · Esc закрыть");
                foreach (string line in preview) panel.Add(Terminal.SafeText(line), Tone.Teal);
                panel.Space();
            }
            if (view.Choices.Length > 0)
            {
                panel.Title(options[selected].Label);
                var item = view.Choices[selected];
                if (preview == null && story?.Consequence(item.Id) is { } effect)
                    panel.Add(Terminal.SafeText(effect), Tone.Teal);
                if (item.Id.StartsWith("handoff:", StringComparison.Ordinal))
                    panel.Add(HandoffWarning, Tone.Ember);
            }
            foreach (string line in lines)
            {
                string text = Terminal.SafeText(line);
                panel.Add(text, text.StartsWith("Пауза", StringComparison.Ordinal) ? Tone.Ember :
                    text.StartsWith("Ход", StringComparison.Ordinal) ? Tone.Teal : Tone.Paper);
            }
            if (view.LastRequest != null)
                panel.Hint($"Ваш запрос {view.LastRequest:N} · принят · ревизия {view.LastAppliedAt}");
            return panel;
        }
        var status = view.Lines.FirstOrDefault(line => line.StartsWith("Заявка ", StringComparison.Ordinal)
            || line.StartsWith("Передано", StringComparison.Ordinal) || line.StartsWith("Пауза", StringComparison.Ordinal))
            ?? view.Lines.FirstOrDefault(line => line.StartsWith("Ход ·", StringComparison.Ordinal)
            || line.StartsWith("Предлагает", StringComparison.Ordinal));
        var header = new Panel();
        var battle = view.Battle is { } current && current.ValidFor(view.Seat) ? current : null;
        if (battle?.Brace is { } pair)
        {
            header.Add($"Щит к щиту · ход Г{pair.Seat + 1} · по {pair.Cost} маны", Tone.Gold);
            header.Add($"Г{pair.Seat + 1} +{pair.ActorBarrier} Б · {battle.Heroes[pair.Seat].Name}", Tone.Teal);
            header.Add($"Г{pair.Partner + 1} +{pair.PartnerBarrier} Б · {battle.Heroes[pair.Partner].Name} · ждём", Tone.Teal);
        }
        else if (status != null) header.Add(Terminal.SafeText(status), Tone.Teal);
        if (battle?.DeclinedBy != null)
            header.Add("Отказ · мана и ход сохранены", Tone.Ember);
        else if (SettledNote(view) is { } note) header.Add(note);
        return new($"Отряд · место {view.Seat + 1} · ревизия {view.Revision}", options, Describe)
        {
            Header = header,
            Aside = story == null ? null : _ => Illustrations.Memento(story.Chapter, story.Mood),
            Tag = view.IsPractice ? "ПРОБА · БЕЗ СОХРАНЕНИЯ" :
                view.Mod == null ? $"ПОКОЛЕНИЕ {view.Generation}" : Terminal.SafeText(view.HallTitle ?? "МАСТЕРСКАЯ"),
            Draw = battle == null ? null : stage => PartyScene.Draw(stage, battle, view.Seat, view.Mod != null),
            Animated = view.Battle != null,
            Notice = notice == null ? null : Terminal.SafeText(notice),
            Footer = view.Choices.Any(choice => CanPreview(view, choice))
                ? "↑↓ Enter  ? прогноз  F поиск  [ ]  Q" : "↑↓ Enter выбрать  F поиск  [ ]  Q"
        };
    }

    private async Task<bool> Screen(Func<GameRequest, Task<Reply>> send)
    {
        await Task.Yield();
        // Keep the pairing code visible until admission. The alternate screen
        // belongs to this loop only. A network callback never paints a frame.
        var reader = _updates.Reader;
        Terminal? screen = null;
        int selected = 0, scroll = 0;
        string[]? preview = null;
        bool fresh = false;
        RoomView? shown = null;
        Key editing = Key.Ignore;
        string text = "";
        string? confirmation = null;
        try
        {
            while (true)
            {
                while (screen == null && !reader.TryPeek(out _))
                {
                    if (Console.KeyAvailable && Input.Parse(Console.ReadKey(true).KeyChar.ToString()).Key == Key.Quit)
                        return true;
                    await Task.Delay(40, stop);
                }
                while (reader.TryRead(out var update))
                {
                    if (update == null) return false;
                    if (update.Seat < 0)
                    {
                        screen?.Dispose();
                        screen = null;
                        foreach (var line in update.Lines) Print(line);
                        return true;
                    }
                    if (Current != null && update.Sequence <= Current.Sequence) continue;
                    fresh = screen != null;
                    confirmation = null;
                    editing = Key.Ignore;
                    Accept(update);
                    selected = scroll = 0;
                    preview = null;
                    if (fresh) _notice = "Состояние изменилось. Проверьте выбор.";
                }
                if (Current == null) continue;
                screen ??= new Terminal(false, ascii, still);
                var filter = editing == Key.F ? text : _filter;
                var view = filter.Length == 0 ? Current : Current with
                {
                    Choices = [.. Current.Choices.Where(c => c.Label.Contains(filter, StringComparison.OrdinalIgnoreCase))]
                };
                var notice = editing switch
                {
                    Key.R => $"Запрос {text}_",
                    Key.F => $"Поиск {text}_",
                    _ => _notice ?? (filter.Length > 0 ? $"Поиск · {filter} · Esc сбросить" : null)
                };
                var page = PageFor(view, notice, preview);
                if (!ReferenceEquals(shown, Current) && BattleReel.Room(shown, Current) is { } reel)
                    page = page with { Reel = reel, PlayImpact = true };
                shown = Current;
                if (editing != Key.Ignore) page = page with { Footer = "Enter подтвердить · Esc отменить" };
                var input = screen.ReadUntil(page, selected, scroll, editing != Key.Ignore, () => reader.TryPeek(out _));
                if (input.Key == Key.Quit) return true;
                if (reader.TryPeek(out _)) continue;
                if (editing != Key.Ignore)
                {
                    switch (input.Key)
                    {
                        case Key.Back: editing = Key.Ignore; break;
                        case Key.Text when text.Length < 36: text += input.Text; break;
                        case Key.Erase when text.Length > 0: text = text[..^1]; break;
                        case Key.Pick:
                            if (editing == Key.F) _filter = text.Trim();
                            else if (Parse(view, "!" + text) is { } query)
                            {
                                var receipt = await send(query);
                                _notice = receipt.Message;
                            }
                            else _notice = "Введите 32 знака номера запроса.";
                            editing = Key.Ignore;
                            break;
                    }
                    continue;
                }
                int count = page.Options.Count;
                switch (input.Key)
                {
                    case Key.ScrollUp: scroll = Math.Max(0, Math.Min(input.MaxScroll, scroll) - 2); continue;
                    case Key.ScrollDown: scroll = Math.Min(input.MaxScroll, scroll + 2); continue;
                    case Key.F or Key.R:
                        editing = input.Key;
                        text = editing == Key.F ? _filter : "";
                        selected = 0;
                        break;
                    case Key.First: selected = 0; break;
                    case Key.Last: selected = count - 1; break;
                    case Key.Up: selected = (selected + count - 1) % count; break;
                    case Key.Down: selected = (selected + 1) % count; break;
                    case Key.Right: selected = Math.Min(count - 1, selected + 8); break;
                    case Key.Left: selected = Math.Max(0, selected - 8); break;
                    case Key.Back when preview != null || confirmation != null: break;
                    case Key.Back when _filter.Length > 0: _filter = ""; selected = 0; break;
                    case Key.Back:
                    case Key.Pick:
                    case Key.Help:
                        int index = input.Key == Key.Back ? Array.FindIndex(view.Choices, c => c.Id == "section-back")
                            : input.Index ?? selected;
                        if ((uint)index >= view.Choices.Length) continue;
                        selected = index;
                        if (input.Key == Key.Help && !CanPreview(view, view.Choices[index]))
                        {
                            _notice = "Для этого действия нет прогноза.";
                            continue;
                        }
                        var choice = view.Choices[index];
                        bool inspect = PartyBoard.NeedsTrainingReview(choice.Id) && confirmation != choice.Id;
                        if (fresh && input.Key == Key.Pick && !inspect)
                        {
                            fresh = false;
                            _notice = "Проверьте выбор · Enter подтвердить";
                            continue;
                        }
                        var request = view.Request(choice.Id, inspect || input.Key == Key.Help || choice.PreviewOnly());
                        if (TakeOver(request)) return true;
                        if (!request.Preview && request.Action.StartsWith("handoff:", StringComparison.Ordinal)
                            && confirmation != request.Action)
                        {
                            confirmation = request.Action;
                            _notice = "Передать хост? Enter · да, Esc · нет";
                            continue;
                        }
                        confirmation = null;
                        fresh = false;
                        if (!request.Preview) _unanswered = request;
                        var reply = await send(request);
                        _unanswered = null;
                        if (reply.Id != request.Id && reply.Accepted) continue;
                        _notice = reply.Message;
                        scroll = 0;
                        if (reply.State is { } next && next.Sequence > view.Sequence)
                        {
                            Accept(next);
                            selected = 0;
                            fresh = true;
                        }
                        preview = request.Preview && Current.Sequence == view.Sequence && !reader.TryPeek(out _)
                            ? reply.Preview : null;
                        if (request.Preview && reply.Accepted && preview is { Length: > 0 } && PartyBoard.NeedsTrainingReview(choice.Id))
                            confirmation = choice.Id;
                        continue;
                    default: continue;
                }
                confirmation = null;
                _notice = null;
                fresh = false;
                scroll = 0;
                preview = null;
            }
        }
        finally { screen?.Dispose(); }
    }
}
