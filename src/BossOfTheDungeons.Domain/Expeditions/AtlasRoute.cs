namespace BossOfTheDungeons.Domain.Expeditions;

public enum AtlasTalent { Supplies, Essences, Guides, Recovery, Cartography, DoubleHazard }

public readonly record struct AtlasRoute(bool Direct = false, bool Siege = false, bool RaisedAlarm = false)
{
    public const int AlarmCost = 2;
    public const int DirectRecovery = 5;
    public const int DirectBreachPower = 50;
    public const int SiegeGold = 60;
    public const int AlarmShards = 4;
    public const int MapGold = 20;
    public bool Modified => Siege || RaisedAlarm;
    public int Battles => Direct ? 2 : Atlas.Stages;
    public int StartingAlarm => RaisedAlarm ? AlarmCost : 0;
    public int RulerGold(bool cartography) => (Siege ? SiegeGold : 0) + (Modified && cartography ? MapGold : 0);
    public int RulerShards => RaisedAlarm ? AlarmShards : 0;
}
