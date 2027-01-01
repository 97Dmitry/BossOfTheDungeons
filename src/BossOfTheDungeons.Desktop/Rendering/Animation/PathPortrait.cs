using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal enum PortraitMotion { Blink, Bow, Glance, Raise, Cast }

internal readonly record struct PathPortrait(string Sheet, int Row, Color Accent, PortraitMotion Gesture)
{
    public static PathPortrait For(Ascendancy path) => path switch
    {
        Ascendancy.Berserker => new("PathWarrior", 0, Coral, PortraitMotion.Blink),
        Ascendancy.Guardian => new("PathWarrior", 1, Gold, PortraitMotion.Raise),
        Ascendancy.Inquisitor => new("PathWarrior", 2, Gold, PortraitMotion.Bow),
        Ascendancy.Assassin => new("PathShadow", 0, Color.MediumPurple, PortraitMotion.Blink),
        Ascendancy.Raider => new("PathShadow", 1, Color.Violet, PortraitMotion.Raise),
        Ascendancy.Trickster => new("PathShadow", 2, Teal, PortraitMotion.Glance),
        Ascendancy.Elementalist => new("PathMage", 0, Color.Orange, PortraitMotion.Cast),
        Ascendancy.Necromancer => new("PathMage", 1, Color.Aquamarine, PortraitMotion.Raise),
        Ascendancy.Occultist => new("PathMage", 2, Color.Orchid, PortraitMotion.Cast),
        Ascendancy.Alchemist => new("PathShadowMage", 0, Color.YellowGreen, PortraitMotion.Raise),
        Ascendancy.EclipseWeaver => new("PathShadowMage", 1, Color.Orange, PortraitMotion.Cast),
        Ascendancy.VoidCaller => new("PathShadowMage", 2, Color.MediumPurple, PortraitMotion.Cast),
        Ascendancy.Breaker => new("PathRogue", 0, Paper, PortraitMotion.Glance),
        Ascendancy.Corsair => new("PathRogue", 1, Gold, PortraitMotion.Blink),
        Ascendancy.Swashbuckler => new("PathRogue", 2, Gold, PortraitMotion.Raise),
        Ascendancy.Pickpocket => new("PathThief", 0, Gold, PortraitMotion.Glance),
        Ascendancy.Arsonist => new("PathThief", 1, Color.Orange, PortraitMotion.Cast),
        Ascendancy.Acrobat => new("PathThief", 2, Teal, PortraitMotion.Blink),
        Ascendancy.Templar => new("PathPaladin", 0, Gold, PortraitMotion.Blink),
        Ascendancy.Justicar => new("PathPaladin", 1, Gold, PortraitMotion.Bow),
        Ascendancy.Cantor => new("PathPaladin", 2, Gold, PortraitMotion.Raise),
        Ascendancy.Marksman => new("PathRanger", 0, Teal, PortraitMotion.Raise),
        Ascendancy.Falconer => new("PathRanger", 1, Gold, PortraitMotion.Glance),
        Ascendancy.Trapper => new("PathRanger", 2, Teal, PortraitMotion.Blink),
        _ => throw new ArgumentOutOfRangeException(nameof(path))
    };

    public Rectangle Source(int width, int height, float seconds, bool still)
    {
        int frame = still ? 0 : FrameAt(seconds);
        // Leave the painted boundary and the bilinear filter footprint outside the crop.
        const int inset = 4;
        int left = width * frame / 4, top = height * Row / 3;
        return new(left + inset, top + inset,
            width * (frame + 1) / 4 - left - 2 * inset, height * (Row + 1) / 3 - top - 2 * inset);
    }

    // A blink or bow is complete in four drawings. A raised shield must travel back down.
    private int FrameAt(float seconds) => Gesture switch
    {
        PortraitMotion.Blink => (seconds % 3.8f) switch { < 1.65f => 0, < 1.73f => 1, < 1.83f => 2, _ => 3 },
        PortraitMotion.Bow => (seconds % 4.5f) switch { < 1.4f => 0, < 1.62f => 1, < 2.14f => 2, _ => 3 },
        PortraitMotion.Glance => ReturnTrip(seconds, 1.25f, .14f, .87f),
        PortraitMotion.Raise => ReturnTrip(seconds, 1.35f, .19f, .72f),
        PortraitMotion.Cast => ReturnTrip(seconds, .7f, .16f, .48f),
        _ => throw new ArgumentOutOfRangeException(nameof(Gesture))
    };

    private static int ReturnTrip(float seconds, float rest, float step, float hold)
    {
        float t = seconds % (rest + 4 * step + hold) - rest;
        if (t < 0) return 0;
        if (t < step) return 1;
        if (t < 2 * step) return 2;
        if (t < 2 * step + hold) return 3;
        return t < 3 * step + hold ? 2 : 1;
    }
}
