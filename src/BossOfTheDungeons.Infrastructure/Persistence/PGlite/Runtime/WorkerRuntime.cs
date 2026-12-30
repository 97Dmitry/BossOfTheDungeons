using System.Security.AccessControl;
using System.Security.Principal;

namespace BossOfTheDungeons.Infrastructure.Persistence.PGlite;

// Each worker has its own extraction directory. Never execute a cached copy
// from a previous game session or load scripts from the save directory.
internal sealed class WorkerRuntime : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-pglite-");
    public string Executable { get; }
    public string Script { get; }

    public WorkerRuntime()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var owner = WindowsIdentity.GetCurrent();
                var acl = new DirectorySecurity();
                acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
                acl.AddAccessRule(new FileSystemAccessRule(owner.User!, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None, AccessControlType.Allow));
                _directory.SetAccessControl(acl);
            }

            Script = Extract("worker.cjs");
            Extract("index.cjs");
            Extract("pglite.data");
            Extract("pglite.wasm");
            Extract("initdb.wasm");

            if (typeof(WorkerRuntime).Assembly.GetManifestResourceInfo("PGlite.node") == null)
                Executable = "node";
            else
            {
                Executable = Extract("node", OperatingSystem.IsWindows() ? "node.exe" : "node");
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(Executable, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private string Extract(string resource, string? name = null)
    {
        using var source = typeof(WorkerRuntime).Assembly.GetManifestResourceStream("PGlite." + resource)
            ?? throw new IOException("Отсутствует компонент PGlite. Проверьте сборку игры.");
        string path = Path.Combine(_directory.FullName, name ?? resource);
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        source.CopyTo(file);
        return path;
    }

    public void Dispose()
    {
        if (_directory.Exists) _directory.Delete(recursive: true);
    }
}
