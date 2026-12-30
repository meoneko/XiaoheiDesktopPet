using System.IO;
using System.IO.MemoryMappedFiles;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.Companion;

// Exists exactly while a pet's server listens: Windows drops it with its last handle, so a crashed pet leaves
// none, and a relay never sends the token to whoever took the port afterwards.
public sealed class CompanionBeacon : IDisposable
{
    private const int Size = sizeof(int);

    private readonly MemoryMappedFile _memory;

    // Local, because creating shared memory under Global needs a privilege ordinary users lack.
    public static string NameFor(string dataRoot) => $@"Local\{SingleInstanceLock.KeyFor(dataRoot)}-companion";

    public CompanionBeacon(string dataRoot, int port)
    {
        _memory = MemoryMappedFile.CreateOrOpen(NameFor(dataRoot), Size);
        Write(port);
    }

    // Null when no pet on this data folder is listening.
    public static int? ReadPort(string dataRoot)
    {
        try
        {
            using var memory = MemoryMappedFile.OpenExisting(NameFor(dataRoot), MemoryMappedFileRights.Read);
            using MemoryMappedViewAccessor view = memory.CreateViewAccessor(0, Size, MemoryMappedFileAccess.Read);
            int port = view.ReadInt32(0);
            return PetSettings.IsCompanionPort(port) ? port : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Zeroed first, because a reader still holding it keeps the memory alive.
    public void Dispose()
    {
        Write(0);
        _memory.Dispose();
    }

    private void Write(int port)
    {
        using MemoryMappedViewAccessor view = _memory.CreateViewAccessor(0, Size);
        view.Write(0, port);
    }
}
