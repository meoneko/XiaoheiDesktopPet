using Xunit;

namespace XiaoheiDesktopPet.Tests;

// These block on real sockets. Beside other tests on a busy machine they hold every thread the server needs, and
// the pool adds none while the processor is full.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CompanionSockets
{
    public const string Name = "Companion sockets";
}
