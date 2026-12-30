namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    // Keep the absolute target while paging through potential donors. The
    // room clears the selection on a committed change to the inventory.
    private static int? ForgeTarget(Character hero, string section) =>
        section.StartsWith("forge.", StringComparison.Ordinal) && int.TryParse(section.AsSpan(6), out int index) &&
        (uint)index < hero.Inventory.Bag.Count && !hero.Inventory.Bag[index].Sealed ? index : null;

    private static IEnumerable<EssencePlan> Plans(Item item, int affix)
    {
        foreach (var essence in Essence.All)
            if (EssencePlan.Create(item, affix, essence.Type) is { } plan) yield return plan;
        if (EssencePlan.Create(item, affix, null) is { } temper) yield return temper;
    }

    // Fittings are queries, not PartyDecisions. Resolve a key against the
    // current seat and section instead of trusting item/slot data from a client.
    private sealed record Fitting(MenuChoice Choice, EssencePlan Plan, Slot Slot);

    private static IEnumerable<Fitting> FittingOptions(PartyCampaign run, int seat, string? section)
    {
        if (section == null || !CanBrowse(run, seat)) yield break;
        var hero = run.Heroes[seat];
        if (ForgeTarget(hero, section) is not int index) yield break;
        var item = hero.Inventory.Bag[index];
        var slots = Inventory.Slots(item);
        for (int i = 0; i < item.Affixes.Length; i++)
            foreach (var plan in Plans(item, i))
            {
                string kind = plan.Temper ? "Закалка" : "Замена";
                string target = plan.Temper ? "temper" : plan.Material.Type.ToString();
                foreach (var slot in slots)
                {
                    var choice = new MenuChoice($"fit:{index}:{i}:{target}:{slot}",
                        $"Примерка · {Labels.SlotName(slot)} · {kind} №{i + 1} · {plan.Material.Name}");
                    yield return new(choice, plan, slot);
                }
            }
    }

    public IReadOnlyList<MenuChoice> Fittings(PartyCampaign run, int seat, string? section) =>
        [.. FittingOptions(run, seat, section).Select(f => f.Choice)];

    public string[]? FittingPreview(PartyCampaign run, int seat, string? section, string id)
    {
        if (FittingOptions(run, seat, section).FirstOrDefault(f => f.Choice.Id == id) is not { } fitting)
            return null;
        var hero = run.Heroes[seat];
        var plan = fitting.Plan;
        var lines = new Panel
        {
            fitting.Choice.Label,
            $"{plan.Material.Name} · {hero.EssenceCount(plan.Material.Type)}/{plan.Units} · осколки {hero.Shards}/{plan.Shards}",
            plan.CanPay(hero) ? "Для ковки выберите «Изменить» или «Закалить»." : "Не хватает эссенций или осколков."
        };
        EssencePreview(lines, hero, plan, fitting.Slot);
        return Text(lines);
    }

    private static IEnumerable<BoardChoice> Workshop(PartyCampaign run, int seat, int index, int page)
    {
        var hero = run.Heroes[seat];
        var bag = hero.Inventory.Bag;
        var item = bag[index];
        BoardChoice Personal(string id, string label, Decision action) => new(id, label, new PartyDecision.Personal(seat, action));
        if (item.CanUpgrade && hero.Shards >= item.UpgradeCost)
            yield return Personal($"forge:{index}", $"Добавить свойство · {item.UpgradeCost} оск.", new Decision.Forge(index));
        for (int i = 0; i < item.Affixes.Length; i++)
        {
            if (item.Affixes[i].Bound) continue;
            if (hero.Shards >= ItemGenerator.ReforgeCost)
                yield return Personal($"reforge:{index}:{i}", $"Заменить №{i + 1} · {item.Affixes[i]} · {ItemGenerator.ReforgeCost} оск.",
                    new Decision.Forge(index, i));
            foreach (var plan in Plans(item, i).Where(p => p.CanPay(hero)))
            {
                string kind = plan.Temper ? "Закалить" : "Изменить";
                yield return Personal(plan.Temper ? $"temper:{index}:{i}" : $"refine:{index}:{i}:{plan.Material.Type}",
                    $"{kind} №{i + 1} · {plan.Material.Name} ×{plan.Units} · {plan.Shards} оск.", plan.Order(index));
            }
        }
        if (run.Cleared >= Sigils.UnlockFloor && Sigils.Accepts(item) && hero.Shards >= Sigils.Cost)
            foreach (var rune in Sigils.All.Where(r => r != item.Sigil))
                yield return Personal($"rune:{index}:{rune}", $"Руна · {Sigils.Describe(rune).Name} · {Sigils.Cost} оск.",
                    new Decision.Inscribe(index, rune));
        if (item.HasImprint || hero.Shards < TransferPlan.Cost) yield break;

        foreach (int donor in BagIndices(hero, page).Where(i => i != index))
            foreach (var plan in TransferPlan.Options(item, bag[donor]))
            {
                string target = plan.Replace is int replace ? $"вместо №{replace + 1}" : "в свободную ячейку";
                string source = $"{donor + 1} {bag[donor].Name} · {bag[donor].Affixes[plan.Source]}";
                yield return Personal($"transfer:{index}:{donor}:{plan.Source}:{plan.Replace?.ToString() ?? "new"}",
                    $"Перенос · {source} {target} · {TransferPlan.Cost} оск.",
                    new Decision.Transfer(index, donor, plan.Source, plan.Replace));
            }
    }

    private static void ForgeInfo(Panel lines, PartyCampaign run, Character hero, int index)
    {
        var item = hero.Inventory.Bag[index];
        lines.Add($"Кузня · предмет №{index + 1}");
        lines.AddRange(GearInfo.Describe(item));
        if (item.CanUpgrade) lines.Add($"Добавить свойство · {item.UpgradeCost} оск.");
        lines.Add($"Случайная замена незакреплённого свойства · {ItemGenerator.ReforgeCost} оск.");
        if (!item.HasImprint)
            lines.Add($"Перенос · {TransferPlan.Cost} оск. Донор исчезнет, а свойство закрепится навсегда. Выберите донора в сумке.");
        if (Sigils.Accepts(item))
            lines.Add(run.Cleared >= Sigils.UnlockFloor ? $"Нанести руну · {Sigils.Cost} оск. Новая руна заменит прежнюю."
                : $"Руны откроются после этажа {Sigils.UnlockFloor}.");
        if (EssencePlan.Accepts(item))
        {
            EssenceScreen.Stock(lines, hero);
            lines.Add("Выберите «Примерка», чтобы бесплатно сравнить результат в нужной ячейке.");
            for (int i = 0; i < item.Affixes.Length; i++)
                foreach (var plan in Plans(item, i).Where(p => !p.CanPay(hero)))
                {
                    string kind = plan.Temper ? "Закалка" : "Замена";
                    lines.Add($"{kind} №{i + 1} · нужно {plan.Material.Name} ×{plan.Units} и {plan.Shards} оск.");
                    Bands(lines, plan);
                }
        }
        else lines.Add($"Эссенции подходят для редких клинков, секир, амулетов и колец с уровня {EssencePlan.MinimumLevel}.");
    }

    private static void Bands(Panel lines, EssencePlan plan)
    {
        for (int i = 0; i < plan.Bands.Length; i++)
        {
            var band = plan.Bands[i];
            var low = plan.Preview(i, false).Affixes[plan.Affix];
            string high = band.Minimum == band.Maximum ? "" : $" … {plan.Preview(i, true).Affixes[plan.Affix]}";
            lines.Add($"{band.Chance}% · {GearInfo.Tier(band.Tier)} · {low}{high}");
        }
    }

    private static void EssencePreview(Panel lines, Character hero, EssencePlan plan, Slot? selected = null)
    {
        lines.Add($"Вместо «{plan.Original.Affixes[plan.Affix]}»");
        lines.Add(plan.Temper ? "Закалка необратима. Вещь может стать слабее. Кузня больше не примет её."
            : "Изменить тип урона этой вещи за эссенцию можно только один раз.");
        Bands(lines, plan);
        // Show both ends of each possible roll without touching the random stream.
        foreach (var slot in Inventory.Slots(plan.Original))
        {
            if (selected != null && selected != slot) continue;
            for (int i = 0; i < plan.Bands.Length; i++)
            {
                var band = plan.Bands[i];
                Compare(plan.Preview(i, false), slot);
                if (band.Maximum != band.Minimum) Compare(plan.Preview(i, true), slot);
            }
        }

        void Compare(Item result, Slot slot)
        {
            lines.Add($"Примерка · {Labels.SlotName(slot)} · {result.Affixes[plan.Affix]}");
            GearInfo.CompareForge(lines, hero, plan.Original, result, slot);
        }
    }
}
