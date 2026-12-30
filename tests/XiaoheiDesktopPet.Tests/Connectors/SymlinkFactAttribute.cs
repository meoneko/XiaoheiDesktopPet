using System;
using System.IO;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// A link to a file needs Developer Mode or an elevated process; without either the test is reported as skipped.
internal sealed class SymlinkFactAttribute : FactAttribute
{
    public SymlinkFactAttribute()
    {
        using var folder = new TemporaryDirectory();
        try
        {
            File.CreateSymbolicLink(folder.File("link"), folder.File("target"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Skip = "This machine does not let the tests create a link to a file.";
        }
    }
}
