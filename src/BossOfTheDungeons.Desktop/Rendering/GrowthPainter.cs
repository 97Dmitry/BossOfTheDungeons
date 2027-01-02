using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class GrowthPainter(BattlePainter actors, Canvas c)
{
    public bool Draw(Journey game, float time, bool still)
    {
        var option = game.Choices[game.Selected];
        if (game.Run?.Hero is not { } hero) return false;
        if (game.Screen == Screen.Talents) TalentMap.Draw(c, game);
        else if (DisciplineMap.Visible(game)) DisciplineMap.Draw(c, game, hero);
        else if (game.Screen == Screen.Path || game.Screen == Screen.Hero && hero.Path != Ascendancy.None)
        {
            var path = option.Order is Decision.Specialize pick ? pick.Path : hero.Path;
            actors.Portrait(path, time, still);
            c.Light(1200, 226, 179, Gold * .25f);
            actors.Hero(hero.Class, 1200, 316, 243, time, still);
            c.Label(Talents.Describe(path).Name, 1200, 323, 31, Gold, 375, true, true);
        }
        else if (game.Screen == Screen.Skills)
        {
            if (option.Facet is { } preview) CompareFacet(preview);
            else if (option.Order is Decision.SwitchSkills) Compare(hero);
            else if (option.Order is Decision.Attune attune) Attune(hero, attune.Aura, time, still);
            else if (option.PageSkill is { } id) Book(hero, id, option.Order is Decision.SetSkill);
            else return false;
        }
        else return false;
        return true;
    }

    private void CompareFacet(FacetPreview preview)
    {
        Column(preview.Before, 698, "Сейчас", Gold);
        Column(preview.After, 1058, "После смены", Teal);

        void Column(SkillPlan? plan, int x, string title, Color tone)
        {
            var box = new Rectangle(x, 64, 348, 306);
            c.Fill(box.X, box.Y, box.Width, box.Height, Ink * .95f);
            c.Frame(box, tone * .6f);
            int center = box.Center.X;
            c.Label(title, center, 76, 24, tone, 310, true, true);
            c.Label(Facets.Describe(plan?.Facet ?? preview.Selected).Name, center, 114, 28, Paper, 320, true, true);
            c.Fill(x + 24, 158, 300, 1, Brass);
            if (plan == null)
            {
                c.Paragraph(preview.Blocked!, x + 24, 192, 300, 23, Coral, 130);
                return;
            }
            c.Label($"Цена · {SkillPreview.Cost(plan)}", center, 177, 24, plan.Cost > preview.Mana ? Coral : Paper, 320, true);
            c.Label(SkillPreview.Strength(plan), center, 218, 27, Paper, 320, true);
            c.Label(plan.TargetDescription, center, 264, 24, Paper, 320, true);
            c.Label($"Расход · {SkillPreview.Spent(plan) ?? "нет"}", center, 309, 22,
                plan.Spends == null ? Muted : Gold, 320, true);
        }
    }

    private void Compare(Character hero)
    {
        Column(hero.ActiveSet, 698, "Сейчас", Gold);
        if (hero.ReserveSet is { } reserve) Column(reserve, 1058, "Резерв", Teal);
        else Column(hero.ActiveSet, 1058, "Копия", Teal, copy: true);

        void Column(SkillSet set, int x, string title, Color tone, bool copy = false)
        {
            var box = new Rectangle(x, 64, 348, 306);
            c.Fill(box.X, box.Y, box.Width, box.Height, Ink * .95f);
            c.Frame(box, tone * .6f);
            c.Label($"{title} · набор {(copy ? 2 : set.Number)}", box.Center.X, 74, 26, tone, 310, true, true);
            int mana = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, set.Aura).Mana;
            c.Label($"{Auras.Describe(set.Aura).Name} · Мана {mana}", box.Center.X, 107, 22, Paper, 320, true);
            for (int slot = 0; slot < hero.SkillSlots; slot++)
            {
                int y = 143 + slot * 55;
                if (slot < set.Skills.Count)
                {
                    var id = set.Skills[slot];
                    actors.BookIcon(id, new(x + 16, y, 44, 44));
                    c.Label(Skill.Get(id).Name, x + 70, y + 9, 23, Paper, 264);
                }
                else c.Label($"{slot + 1} · Свободно", x + 70, y + 9, 22, Muted, 258);
            }
        }
    }

    private void Book(Character hero, SkillId id, bool replacing)
    {
        var plan = replacing ? SkillPlan.Preview(hero, hero.Stats(), id, [], Facet.None) : SkillPlan.Build(hero, hero.Stats(), id);
        var ink = new Color(40, 27, 24);
        for (int page = 0; page < 2; page++)
        {
            int x = 739 + 314 * page;
            c.Fill(x - 9, 93, 330, 257, ink);
            c.Frame(new(x - 9, 93, 330, 257), Brass, 2);
            c.Fill(x, 84, 312, 254, new Color(52, 34, 30));
            c.Frame(new(x, 84, 312, 254), Gold);
            c.Frame(new(x + 5, 89, 302, 244), Brass);
            c.Fill(x + (page == 0 ? 293 : 3), 91, 16, 240, Ink * .35f);
        }
        c.Label(Skill.Get(id).Name, 885, 104, 24, Gold, 260, true, true);
        actors.BookIcon(id, new(817, 147, 136, 136));
        string origin = Skill.Get(id).Source != null ? "Трофейная страница" :
            hero.Profile.StartsWith(id) ? "Умение класса" : "Книга из лавки";
        c.Label(origin, 885, 295, 20, Muted, 264, true);
        c.Label(replacing ? "Без связей и грани" : "В активном наборе", 1212, 107, 25, Gold, 258, true, true);
        c.Label(hero.Knows(id) ? "Изучено" : "Не изучено", 1212, 149, 23, hero.Knows(id) ? Teal : Coral, 263, true);
        c.Fill(1092, 193, 244, 1, Brass);
        c.Label(SkillPreview.Strength(plan), 1212, 209, 31, Paper, 244, true);
        c.Label(plan.TargetDescription, 1212, 253, 23, Paper, 246, true);
        c.Label(Auras.Describe(plan.Aura).Name, 1212, 295, 21, Teal, 246, true);
    }

    private void Attune(Character hero, Aura aura, float time, bool still)
    {
        var tone = aura switch
        {
            Aura.Ward => Color.LightSkyBlue,
            Aura.Ember => Coral,
            Aura.Miasma => Color.YellowGreen,
            Aura.Resonance => Color.Violet,
            Aura.Challenge => Gold,
            _ => Muted
        };
        c.Fill(717, 77, 312, 277, Ink * .92f);
        c.Frame(new(717, 77, 312, 277), Brass);
        c.Light(872, 185, 162, tone * .42f);
        c.Label(Auras.Describe(aura).Name, 872, 290, 27, tone, 266, true, true);
        var origin = new Vector2(872, 183);
        for (int i = 0; i < 24; i++)
        {
            float a = i * MathHelper.TwoPi / 24 + time * .24f;
            c.Gem(872 + (int)(78 * MathF.Cos(a)), 183 + (int)(78 * MathF.Sin(a)), i % 6 == 0 ? 5 : 2, tone);
        }
        Vector2[] points = aura switch
        {
            Aura.Ward => [new(0, -45), new(37, -28), new(28, 16), new(0, 46), new(-28, 16), new(-37, -28), new(0, -45)],
            Aura.Ember => [new(-32, 19), new(-20, -23), new(-8, -9), new(9, -53), new(34, 12), new(0, 46), new(-32, 19)],
            Aura.Miasma => [new(-38, 6), new(-17, -29), new(20, -31), new(40, 8), new(17, 40), new(-14, 30), new(-23, 8), new(1, -8)],
            Aura.Resonance => [new(-30, -38), new(-30, 0), new(0, 23), new(0, 50), new(0, 23), new(30, 0), new(30, -38)],
            Aura.Challenge => [new(-37, -18), new(0, 40), new(37, -18), new(0, -40), new(-37, -18)],
            _ => [new(-34, 34), new(34, -34)]
        };
        for (int i = 1; i < points.Length; i++) c.Line(origin + points[i - 1], origin + points[i], 4, tone);
        c.Gem(872, 183, 8, Paper);
        c.Light(1206, 248, 188, tone * (.6f + .2f * MathF.Sin(3 * time)));
        actors.Hero(hero.Class, 1206, 350, 275, time, still);
    }
}
