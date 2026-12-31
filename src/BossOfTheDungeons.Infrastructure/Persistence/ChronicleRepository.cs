using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Infrastructure.Persistence.Model;
using Microsoft.EntityFrameworkCore;

namespace BossOfTheDungeons.Infrastructure.Persistence;

internal sealed class ChronicleRepository(SaveDbContext db)
{
    // JSON is confined to compound values inside SQLite columns.
    private static readonly JsonSerializerOptions Fields = new()
    {
        MaxDepth = 8,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        IgnoreReadOnlyProperties = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { RequireStoredFields } },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    // A missing value must not inherit a constructor default meant for a new game.
    private static void RequireStoredFields(JsonTypeInfo contract)
    {
        if (contract.Kind != JsonTypeInfoKind.Object) return;
        foreach (var field in contract.Properties)
            if (field.Set != null) field.IsRequired = true;
    }

    private static InvalidDataException Corrupt() => new("Нарушена структура хроники.");

    internal RunBook Read()
    {
        var header = Projection.SingleHeader(db.Chronicles, "хроники");
        if (header == null)
        {
            if (db.Attempts.Any() || db.Records.Any() || db.Discoveries.Any()) throw Corrupt();
            return RunBook.Empty;
        }
        if (header.Slot != 1 || header.Version != RunBook.Empty.Version ||
            header.Attempts is < 0 or > RunBook.Limit || header.Records < 0 || header.Discoveries < 0)
            throw Corrupt();

        int bytes = 0;
        T Decode<T>(string text)
        {
            bytes = Projection.AddBytes(bytes, text);
            return Projection.Decode<T>(text, Fields);
        }

        var attempts = ImmutableArray.CreateBuilder<Attempt>();
        foreach (var row in db.Attempts.OrderBy(a => a.Position))
        {
            if (row.Position != attempts.Count + 1 || row.Position > header.Attempts) throw Corrupt();
            attempts.Add(new(row.Id, Decode<StartConditions>(row.Start), row.Name, Projection.Parse<Ascendancy>(row.Path),
                row.Decisions, row.Ticks, row.Cleared, row.Crowns, row.Seals, Projection.Parse<CampaignState>(row.State),
                row.Names == null ? null : Decode<GateNames>(row.Names), row.Returns, row.HostGeneration, row.Transferred));
        }
        var records = ImmutableArray.CreateBuilder<BestTime>();
        foreach (var row in db.Records.OrderBy(r => r.Position))
        {
            if (row.Position != records.Count + 1 || row.Position > header.Records) throw Corrupt();
            records.Add(new(Decode<RecordGroup>(row.Group), row.Id, row.Name, Projection.Parse<Ascendancy>(row.Path),
                row.Ticks, Decode<AtlasRoute>(row.Map), Decode<ImmutableArray<AtlasTalent>>(row.Talents)));
        }
        var discoveries = db.Discoveries.ToLookup(d => d.Category, d => d.Value);
        ImmutableHashSet<T> Set<T>(string category) where T : struct, Enum =>
            [.. discoveries[category].Select(Projection.Parse<T>)];

        var achievements = Set<Achievement>(nameof(RunBook.Achievements));
        var knowledge = new Discoveries(Set<EnemyKind>(nameof(Discoveries.Enemies)), Set<EventKind>(nameof(Discoveries.Events)),
            Set<SkillId>(nameof(Discoveries.Skills)), Set<UniqueId>(nameof(Discoveries.Items)));
        int count = achievements.Count + knowledge.Enemies.Count + knowledge.Events.Count + knowledge.Skills.Count + knowledge.Items.Count;
        if (header.Attempts != attempts.Count || header.Records != records.Count ||
            header.Discoveries != count || discoveries.Sum(group => group.Count()) != count) throw Corrupt();

        var book = new RunBook(header.Version, attempts.ToImmutable(), records.ToImmutable(), achievements, knowledge);
        return ValidateChronicle(book);
    }

    private static RunBook ValidateChronicle(RunBook book)
    {
        if (book.Version != RunBook.Empty.Version || book.Attempts.IsDefault || book.Records.IsDefault ||
            book.Attempts.Length > RunBook.Limit || book.Attempts.Any(a => a is not { Valid: true }) ||
            book.Attempts.DistinctBy(a => a.Id).Count() != book.Attempts.Length ||
            book.Records.Any(r => r is not { Valid: true }) ||
            book.Records.DistinctBy(r => r.Group).Count() != book.Records.Length ||
            !book.Achievements.All(Enum.IsDefined) || !book.Knowledge.Valid) throw Corrupt();
        return book;
    }

    internal void Write(RunBook book)
    {
        ValidateChronicle(book);
        int bytes = 0;
        string Encode<T>(T value)
        {
            var text = JsonSerializer.Serialize(value, Fields);
            bytes = Projection.AddBytes(bytes, text);
            return text;
        }

        // The archive has a separate lifetime and can be explicitly cleared
        // even when a damaged header prevents it from being read.
        db.Attempts.ExecuteDelete();
        db.Records.ExecuteDelete();
        db.Discoveries.ExecuteDelete();
        db.Chronicles.ExecuteDelete();

        db.Attempts.AddRange(book.Attempts.Select((a, i) => new AttemptRow(i + 1, a.Id, Encode(a.Start), a.Name,
            a.Path.ToString(), a.Decisions, a.Ticks, a.Cleared, a.Crowns, a.Seals, a.State.ToString(),
            a.Names is { } names ? Encode(names) : null, a.Returns, a.HostGeneration, a.Transferred)));
        db.Records.AddRange(book.Records.Select((r, i) => new BestTimeRow(i + 1, Encode(r.Group), r.Id, r.Name,
            r.Path.ToString(), r.Ticks, Encode(r.Map), Encode(r.Talents))));

        int count = 0;
        void Add<T>(string category, ImmutableHashSet<T> values) where T : struct, Enum
        {
            db.Discoveries.AddRange(values.Select(value => new DiscoveryRow(category, value.ToString())));
            count += values.Count;
        }
        Add(nameof(RunBook.Achievements), book.Achievements);
        Add(nameof(Discoveries.Enemies), book.Knowledge.Enemies);
        Add(nameof(Discoveries.Events), book.Knowledge.Events);
        Add(nameof(Discoveries.Skills), book.Knowledge.Skills);
        Add(nameof(Discoveries.Items), book.Knowledge.Items);
        db.Chronicles.Add(new(book.Version, book.Attempts.Length, book.Records.Length, count));
    }
}
