using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.PGlite;
using BossOfTheDungeons.Storage.Json;

namespace BossOfTheDungeons.Storage.PGlite;

internal sealed class ChronicleRepository(PGliteConnection db)
{
    private static readonly string ReadChronicle = SaveDatabase.Script("read_chronicle");

    internal RunBook Read()
    {
        string? document = db.Scalar(ReadChronicle);
        if (document == null) return RunBook.Empty;
        if (document == "invalid") throw new InvalidDataException("Нарушена структура хроники.");
        using var input = Projection.Input(document);
        return RunBookJson.Read(input);
    }

    internal void Write(RunBook book) =>
        db.Scalar("SELECT save_chronicle($1)", Projection.Encode(book.Write));
}
