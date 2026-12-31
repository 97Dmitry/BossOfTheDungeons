using BossOfTheDungeons.Application.Preferences;

namespace BossOfTheDungeons.Application.Ports;

public interface IFeedbackStore
{
    FeedbackOptions Load();
    bool TrySave(FeedbackOptions options);
}
