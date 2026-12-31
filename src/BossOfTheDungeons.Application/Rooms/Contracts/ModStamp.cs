using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Application.Rooms.Contracts;

// The invitation carries only the identity of the compiled pack. Never send
// a path or fetch files from another player to resolve a mismatch.
public sealed record ModStamp(string Id, int Schema, string Checksum)
{
    public static ModStamp From(HallPack pack) => new(pack.Id, pack.Schema, pack.Checksum);

    public static string? Difference(ModStamp? expected, ModStamp? actual)
    {
        if (expected == null && actual == null) return null;
        if (expected != null && !expected.Valid() || actual != null && !actual.Valid())
            return "Некорректные данные набора мастерской.";
        if (expected == actual) return null;
        if (expected == null) return "У хоста обычный поход. Подключитесь без --mod.";
        if (actual == null)
            return $"Нужен набор «{expected.Id}», схема {expected.Schema}. Укажите --mod и путь к своей копии. SHA-256 {expected.Checksum}";
        if (expected.Id != actual.Id)
            return $"Разные наборы. У хоста «{expected.Id}», у гостя «{actual.Id}».";
        if (expected.Schema != actual.Schema)
            return $"Разные схемы набора «{expected.Id}». У хоста {expected.Schema}, у гостя {actual.Schema}.";
        return $"Контрольные суммы набора «{expected.Id}» не совпадают. SHA-256 хоста {expected.Checksum}, гостя {actual.Checksum}.";
    }

    private bool Valid() => Schema > 0 && Id is { Length: >= 1 and <= 32 } && char.IsAsciiLetterLower(Id[0]) &&
        Id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-') &&
        Checksum is { Length: 64 } && Checksum.All(char.IsAsciiHexDigit);
}
