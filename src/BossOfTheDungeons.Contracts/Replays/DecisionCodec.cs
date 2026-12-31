using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Parties;

namespace BossOfTheDungeons.Contracts.Replays;

// This contract is shared by the local journal and the authoritative verifier.
// The remote payload contains decisions alone, no identity, equipment or score.
public static class DecisionCodec
{
    public static byte[] Encode(IReadOnlyList<Decision> decisions) =>
        JsonSerializer.SerializeToUtf8Bytes(decisions, Options);

    public static Decision[] Decode(byte[] payload)
    {
        try
        {
            return JsonSerializer.Deserialize<Decision[]>(payload, Options)
                ?? throw new InvalidDataException("Пустой журнал.");
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Неверный формат решений.", error);
        }
    }

    public static JsonSerializerOptions Options { get; } = Configure();

    private static JsonSerializerOptions Configure()
    {
        var options = new JsonSerializerOptions
        {
            MaxDepth = 8,
            AllowDuplicateProperties = false,
            RespectRequiredConstructorParameters = true,
            RespectNullableAnnotations = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ConfigureDecisions, ConfigureParty } }
        };
        options.MakeReadOnly();
        return options;
    }

    private static void ConfigureDecisions(JsonTypeInfo contract)
    {
        // Persist only inputs. A missing flag must not silently change a route or an attack.
        if (typeof(Decision).IsAssignableFrom(contract.Type))
            foreach (var property in contract.Properties.Where(p => p.Name == nameof(Decision.ChosenPrayer)).ToArray())
                contract.Properties.Remove(property);
        if (contract.Type == typeof(Command) || contract.Type == typeof(AtlasRoute) || typeof(Decision.Encounter).IsAssignableFrom(contract.Type))
        {
            foreach (var property in contract.Properties.ToArray())
                if (property.Set == null) contract.Properties.Remove(property);
                else property.IsRequired = true;
        }
        if (contract.Type != typeof(Decision)) return;
        contract.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = "action",
            DerivedTypes =
            {
                new(typeof(Decision.Enter), "enter"),
                new(typeof(Decision.Act), "act"),
                new(typeof(Decision.EnterEcho), "echo"),
                new(typeof(Decision.OpenAtlas), "atlas"),
                new(typeof(Decision.Venture), "venture"),
                new(typeof(Decision.LearnAtlas), "learnAtlas"),
                new(typeof(Decision.RefundAtlas), "refundAtlas"),
                new(typeof(Decision.Trial), "trial"),
                new(typeof(Decision.Extract), "extract"),
                new(typeof(Decision.Carry), "keepsake"),
                new(typeof(Decision.Sign), "contract"),
                new(typeof(Decision.Rest), "rest"),
                new(typeof(Decision.Cache), "cache"),
                new(typeof(Decision.Bargain), "bargain"),
                new(typeof(Decision.Testimony), "testimony"),
                new(typeof(Decision.Infuse), "infuse"),
                new(typeof(Decision.Learn), "learn"),
                new(typeof(Decision.Refund), "refund"),
                new(typeof(Decision.Specialize), "specialize"),
                new(typeof(Decision.Train), "train"),
                new(typeof(Decision.RefundPath), "refundPath"),
                new(typeof(Decision.Inscribe), "inscribe"),
                new(typeof(Decision.SwitchSkills), "switchSkills"),
                new(typeof(Decision.SetSkill), "skill"),
                new(typeof(Decision.Shape), "facet"),
                new(typeof(Decision.Attune), "aura"),
                new(typeof(Decision.Link), "link"),
                new(typeof(Decision.Unlink), "unlink"),
                new(typeof(Decision.Buy), "buy"),
                new(typeof(Decision.BuySkill), "buySkill"),
                new(typeof(Decision.BuyPrayer), "buyPrayer"),
                new(typeof(Decision.BuyRescue), "buyRescue"),
                new(typeof(Decision.Trade), "trade"),
                new(typeof(Decision.Equip), "equip"),
                new(typeof(Decision.Unequip), "unequip"),
                new(typeof(Decision.Forge), "forge"),
                new(typeof(Decision.Refine), "refine"),
                new(typeof(Decision.Temper), "temper"),
                new(typeof(Decision.Transfer), "transfer")
            }
        };
    }

    private static void ConfigureParty(JsonTypeInfo contract)
    {
        if (contract.Type != typeof(PartyDecision)) return;
        contract.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = "party",
            DerivedTypes =
            {
                new(typeof(PartyDecision.Personal), "personal"),
                new(typeof(PartyDecision.Act), "act"),
                new(typeof(PartyDecision.Propose), "propose"),
                new(typeof(PartyDecision.Confirm), "confirm"),
                new(typeof(PartyDecision.Decline), "decline"),
                new(typeof(PartyDecision.PassLead), "lead"),
                new(typeof(PartyDecision.OfferGift), "gift"),
                new(typeof(PartyDecision.Revive), "revive"),
                new(typeof(PartyDecision.Brace), "brace")
            }
        };
    }
}
