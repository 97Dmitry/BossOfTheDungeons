namespace BossOfTheDungeons.Domain.Crafting;

// Preview and execution enumerate the same small set of legal, deterministic transfers.
public sealed record TransferPlan(int Source, int? Replace, Item Result)
{
    public const int Cost = 4;

    public static IEnumerable<TransferPlan> Options(Item target, Item donor)
    {
        if (target.Sealed || donor.Sealed || target.HasImprint) yield break;
        for (int i = 0; i < donor.Affixes.Length; i++)
        {
            var source = donor.Affixes[i];
            if (source.Bound || source.Tier < target.BestTier || !Modifier.Fits(source.Stat, target)) continue;
            var imprint = source with { Bound = true };
            var same = target.Affixes.FirstOrDefault(m => m.Stat == source.Stat);
            if (same == null && target.HasSpace(source.IsPrefix))
                yield return new TransferPlan(i, null, target.Add(imprint));
            for (int j = 0; j < target.Affixes.Length; j++)
            {
                var old = target.Affixes[j];
                if (old.IsPrefix != source.IsPrefix) continue;
                if (same != null && (same != old || same.Value >= source.Value)) continue;
                yield return new TransferPlan(i, j, target with { Affixes = target.Affixes.SetItem(j, imprint) });
            }
        }
    }
}
