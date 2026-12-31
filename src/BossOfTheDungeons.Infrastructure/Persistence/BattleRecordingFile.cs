using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;

namespace BossOfTheDungeons.Infrastructure.Persistence;

public static class BattleRecordingFile
{
    public static BattleRecording Read(string path)
    {
        using var file = File.OpenRead(RecordingPath(path));
        var bytes = new byte[Projection.CheckSize(file.Length)];
        file.ReadExactly(bytes);
        return BattleRecordingJson.Decode(bytes);
    }

    public static BattleRecording Export(string savePath, string destination, int? number = null)
    {
        string path = RecordingPath(destination);
        if (Path.Exists(path)) throw new IOException("Файл уже существует. Выберите другое имя для записи боя.");
        var saved = new SaveStore(savePath).ReadForReview()
            ?? throw new InvalidDataException("Сохранённый поход не найден.");
        var recording = BattleRecording.Capture(saved, number);
        var bytes = BattleRecordingJson.Encode(recording);

        // Publish only a complete file, even if another export chose the same name.
        string parent = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(parent);
        string temporary = Path.Combine(parent, $".botd-{Guid.NewGuid():N}.tmp");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var stream = new FileStream(temporary, options);
        try
        {
            using (stream) stream.Write(bytes);
            File.Move(temporary, path, overwrite: false);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
        return recording;
    }

    private static string RecordingPath(string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".botd", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Укажите файл записи боя с расширением .botd.");
        return Path.GetFullPath(path);
    }
}
