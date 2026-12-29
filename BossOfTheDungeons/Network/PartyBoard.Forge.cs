namespace BossOfTheDungeons.Network;

internal static partial class PartyBoard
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
                string target = plan.Replace is int replace ? $"вместо №{replace + 1}" : "в свободное место";
                string source = $"{donor + 1} {bag[donor].Name} · {bag[donor].Affixes[plan.Source]}";
                yield return Personal($"transfer:{index}:{donor}:{plan.Source}:{plan.Replace?.ToString() ?? "new"}",
                    $"Перенос · {source} {target} · {TransferPlan.Cost} оск.",
                    new Decision.Transfer(index, donor, plan.Source, plan.Replace));
            }
    }

    private static void ForgeInfo(Panel lines, PartyCampaign run, Character hero, int index)
    {
        var item = hero.Inventory.Bag[index];
        lines.Add($"Кузня · предмет {index + 1}");
        lines.AddRange(GearInfo.Describe(item));
        if (item.CanUpgrade) lines.Add($"Добавить свойство · {item.UpgradeCost} оск.");
        lines.Add($"Заменить незакреплённое свойство · {ItemGenerator.ReforgeCost} оск.");
        if (!item.HasImprint)
            lines.Add($"Перенос · {TransferPlan.Cost} оск. Вещь-донор исчезнет. Листайте сумку для выбора донора.");
        if (Sigils.Accepts(item))
            lines.Add(run.Cleared >= Sigils.UnlockFloor ? $"Одна руна · {Sigils.Cost} оск."
                : $"Руны откроются после этажа {Sigils.UnlockFloor}.");
        if (EssencePlan.Accepts(item))
        {
            EssenceScreen.Stock(lines, hero);
            for (int i = 0; i < item.Affixes.Length; i++)
                foreach (var plan in Plans(item, i).Where(p => !p.CanPay(hero)))
                {
                    string kind = plan.Temper ? "Закалка" : "Замена";
                    lines.Add($"{kind} №{i + 1} · нужно {plan.Material.Name} ×{plan.Units} и {plan.Shards} оск.");
                    Bands(lines, plan);
                }
        }
        else lines.Add($"Для эссенций нужен редкий клинок, секира, амулет или кольцо от ур. {EssencePlan.MinimumLevel}.");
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

    private static void EssencePreview(Panel lines, Character hero, EssencePlan plan)
    {
        lines.Add($"Вместо «{plan.Original.Affixes[plan.Affix]}»");
        lines.Add(plan.Temper ? "Закалка может ослабить вещь и навсегда закрывает кузню."
            : "Выбрать тип урона можно только раз на вещь.");
        Bands(lines, plan);
        // Show both ends of each possible roll without touching the random stream.
        var slot = hero.Inventory.PreferredSlot(plan.Original);
        for (int i = 0; i < plan.Bands.Length; i++)
        {
            var band = plan.Bands[i];
            Compare(plan.Preview(i, false));
            if (band.Maximum != band.Minimum) Compare(plan.Preview(i, true));
        }
        void Compare(Item result)
        {
            lines.Add($"Примерка · {Labels.SlotName(slot)} · {result.Affixes[plan.Affix]}");
            GearInfo.CompareForge(lines, hero, plan.Original, result, slot);
        }
    }
}
