using System.Runtime.InteropServices;

namespace BossOfTheDungeons.Desktop;

// Use the SDL instance already loaded by DesktopGL, including on Linux where its
// runtime package ships the versioned soname. SDL owns the clipboard allocation.
internal static class Clipboard
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetText();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SetText([MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Free(IntPtr value);

    private static readonly IntPtr Library = Load();

    private static IntPtr Load()
    {
        string file = OperatingSystem.IsWindows() ? "SDL2.dll" :
            OperatingSystem.IsMacOS() ? "libSDL2.dylib" : "libSDL2-2.0.so.0";
        return NativeLibrary.TryLoad(file, typeof(Clipboard).Assembly, DllImportSearchPath.SafeDirectories, out var handle)
            ? handle : IntPtr.Zero;
    }

    private static T Function<T>(string symbol) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(Library, symbol));

    public static string Read()
    {
        if (Library == IntPtr.Zero) return "";
        IntPtr value = Function<GetText>("SDL_GetClipboardText")();
        if (value == IntPtr.Zero) return "";
        try { return Marshal.PtrToStringUTF8(value) ?? ""; }
        finally { Function<Free>("SDL_free")(value); }
    }

    public static bool Write(string text) => Library != IntPtr.Zero && Function<SetText>("SDL_SetClipboardText")(text) == 0;
}
