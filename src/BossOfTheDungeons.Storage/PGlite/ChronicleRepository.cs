using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.PGlite;
using BossOfTheDungeons.Storage.Json;

namespace BossOfTheDungeons.Storage.PGlite;

internal sealed class ChronicleRepository(PGliteConnection db)
{
    internal RunBook Read()
    {
        string? document = db.Scalar("SELECT document::text FROM run_book");
        if (document == null) return RunBook.Empty;
        using var input = Projection.Input(document);
        return RunBookJson.Read(input);
    }

    internal void Write(RunBook book) =>
        db.Scalar("SELECT save_chronicle($1)", Projection.Encode(book.Write));
}
