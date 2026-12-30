using System.IO;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// The page is built with Node.js, which the .NET build and tests do not need.
internal sealed class BuiltPageFactAttribute : FactAttribute
{
    public BuiltPageFactAttribute()
    {
        if (!File.Exists(Path.Combine(DeskStageFiles.Built, "index.html")))
        {
            Skip = "The Desk Stage page is not built (npm ci and npm run build in src/DeskStage.Web).";
        }
    }
}
