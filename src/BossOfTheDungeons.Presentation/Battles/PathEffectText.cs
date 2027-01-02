namespace BossOfTheDungeons.Presentation.Battles;

// These amounts explain a hit or a resource change already present in the turn.
public static class PathEffectText
{
    public static string Describe(Discipline source, int amount, Status? status)
    {
        string change = source switch
        {
            Discipline.Intercept or Discipline.StandFirm when amount == 0 => "перехват потрачен",
            Discipline.Intercept or Discipline.StandFirm or Discipline.ShieldRim => $"урон −{amount}",
            Discipline.Relief or Discipline.LightningRod => $"мана +{amount}",
            Discipline.Aftershock or Discipline.IronRim => $"отражение +{amount}",
            Discipline.ShieldHook => "блок снят",
            Discipline.Thunderclap => $"шок +{amount} т.",
            _ => PathTalents.Bonus(source) switch
            {
                PathBonus.Damage or PathBonus.MissingLife or PathBonus.Armour or PathBonus.WoundPower or
                    PathBonus.ManaCost => $"урон +{amount}",
                PathBonus.Mana => $"мана +{amount}",
                PathBonus.Ward => $"барьер +{amount}",
                PathBonus.Leech or PathBonus.Heal => $"здоровье +{amount}",
                PathBonus.Slow => $"инициатива −{amount}% на 2 т.",
                PathBonus.Fracture => $"излом на {amount} т.",
                PathBonus.Shock => $"шок на {amount} т.",
                PathBonus.Burn when status == Status.Poison => $"яд силой {amount} вместо поджога",
                PathBonus.Burn => $"поджог силой {amount}",
                PathBonus.Poison => $"яд силой {amount}",
                PathBonus.Bleed => $"кровотечение силой {amount}",
                PathBonus.Extend => $"продлено ран · {amount}",
                _ => throw new ArgumentOutOfRangeException(nameof(source))
            }
        };
        return $"{PathTalents.Describe(source).Name} · {change}";
    }

    // The enemy has not chosen its response when the player inspects Guard.
    public static string? OnGuard(Character hero, bool hasShield, bool party)
    {
        if (hero.Has(Discipline.Antidote))
            return "Противоядие · до двух доз яда на барьер, если удар последнего врага заденет здоровье";
        if (hero.Path != Ascendancy.Guardian) return null;
        Discipline source;
        string condition;
        if (hero.Has(Discipline.Intercept))
        {
            source = hero.Has(Discipline.StandFirm) ? Discipline.StandFirm : Discipline.Intercept;
            condition = party ? "перехват первого удара по вам или союзнику без защиты" : "первый удар";
            condition += source == Discipline.StandFirm ? " −50%" : " −25%";
            if (hero.Has(Discipline.Relief)) condition += " · до +2 маны";
        }
        else if (hero.Has(Discipline.ShieldRim))
        {
            source = hero.Has(Discipline.IronRim) ? Discipline.IronRim : Discipline.ShieldRim;
            condition = !hasShield ? "нужен щит" : source == Discipline.IronRim ? "броня усилит отражение" : "щит ослабит удары";
        }
        else if (hero.Has(Discipline.Aftershock))
        {
            source = hero.Has(Discipline.LightningRod) ? Discipline.LightningRod : Discipline.Aftershock;
            condition = source == Discipline.LightningRod ? "удар врага под шоком вернёт ману" : "шок усилит отражение";
        }
        else return null;
        return $"{PathTalents.Describe(source).Name} · {condition}";
    }
}
