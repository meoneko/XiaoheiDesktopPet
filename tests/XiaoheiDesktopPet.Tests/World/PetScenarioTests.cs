using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Compares each scenario with the run on record. After a wanted change, delete its file and run this test
/// once: it fails, but writes the new record for review.
/// </summary>
public sealed class PetScenarioTests
{
    private const int FramesPerLine = 30;

    private static readonly string Records = Path.Combine(
        RepositoryPathLocator.FindRepoRoot(), "tests", "XiaoheiDesktopPet.Tests", "World", "Scenarios");

    public static IEnumerable<object[]> Names() => PetScenario.Names.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Names))]
    public void The_pets_move_as_on_record(string name)
    {
        var lines = new List<string>();
        PetScenario.Play(name, scenario =>
        {
            if (scenario.Frames % FramesPerLine == 0)
            {
                lines.Add(scenario.Describe());
            }
        });

        string record = Path.Combine(Records, name + ".txt");
        if (!File.Exists(record))
        {
            Directory.CreateDirectory(Records);
            File.WriteAllLines(record, lines);
            Assert.Fail($"There was no record of {name}. It is written now, so look through it.");
        }

        Assert.Equal(File.ReadAllLines(record), lines);
    }
}
