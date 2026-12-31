namespace BossOfTheDungeons.Application.Preferences;

public sealed record FeedbackOptions(int Music = 55, int Effects = 80, int Ambience = 45,
    bool Muted = false, bool Captions = true, bool ReduceFlashes = false, bool Shake = true)
{
    public bool Valid => Music is >= 0 and <= 100 && Effects is >= 0 and <= 100 && Ambience is >= 0 and <= 100;
}
