using System.IO;
using XiaoheiDesktopPet.Contracts;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Verifies round-trip serialization and backward compatibility for rig.json contracts.
/// </summary>
public sealed class CharacterRigContractTests
{
    [Fact]
    public void Rig_config_round_trips_through_json_without_losing_values()
    {
        CharacterRigConfig original = new()
        {
            MainCenterX = 0.42,
            NeckPivotX = 0.43,
            NeckPivotY = 0.54,
            TailPivotX = 0.71,
            TailPivotY = 0.85,
            EarLeftPivotX = 0.19,
            EarLeftPivotY = 0.23,
            EarRightPivotX = 0.65,
            EarRightPivotY = 0.24,
            MainLeftEyeX = 0.25,
            MainLeftEyeY = 0.36,
            MainRightEyeX = 0.61,
            MainRightEyeY = 0.37,
            MainEyeRx = 0.08,
            MainEyeRy = 0.06,
            MiniCenterX = 0.51,
            MiniLeftEyeX = 0.35,
            MiniLeftEyeY = 0.48,
            MiniRightEyeX = 0.73,
            MiniRightEyeY = 0.46,
            MiniEyeRx = 0.095,
            MiniEyeRy = 0.097,
            EyelidColorHex = "#332211",
            IrisColorHex = "#445566",
            PupilColorHex = "#111111",
            BlushColorHex = "#FFAABB"
        };

        string json = CharacterPackJsonSerializer.SerializeRig(original);
        CharacterRigConfig deserialized = CharacterPackJsonSerializer.DeserializeRig(json);

        Assert.Equal(original.MainCenterX, deserialized.MainCenterX);
        Assert.Equal(original.NeckPivotX, deserialized.NeckPivotX);
        Assert.Equal(original.NeckPivotY, deserialized.NeckPivotY);
        Assert.Equal(original.TailPivotX, deserialized.TailPivotX);
        Assert.Equal(original.TailPivotY, deserialized.TailPivotY);
        Assert.Equal(original.EarLeftPivotX, deserialized.EarLeftPivotX);
        Assert.Equal(original.EarLeftPivotY, deserialized.EarLeftPivotY);
        Assert.Equal(original.EarRightPivotX, deserialized.EarRightPivotX);
        Assert.Equal(original.EarRightPivotY, deserialized.EarRightPivotY);
        Assert.Equal(original.MainLeftEyeX, deserialized.MainLeftEyeX);
        Assert.Equal(original.MainLeftEyeY, deserialized.MainLeftEyeY);
        Assert.Equal(original.MainRightEyeX, deserialized.MainRightEyeX);
        Assert.Equal(original.MainRightEyeY, deserialized.MainRightEyeY);
        Assert.Equal(original.MainEyeRx, deserialized.MainEyeRx);
        Assert.Equal(original.MainEyeRy, deserialized.MainEyeRy);
        Assert.Equal(original.MiniCenterX, deserialized.MiniCenterX);
        Assert.Equal(original.MiniLeftEyeX, deserialized.MiniLeftEyeX);
        Assert.Equal(original.MiniLeftEyeY, deserialized.MiniLeftEyeY);
        Assert.Equal(original.MiniRightEyeX, deserialized.MiniRightEyeX);
        Assert.Equal(original.MiniRightEyeY, deserialized.MiniRightEyeY);
        Assert.Equal(original.MiniEyeRx, deserialized.MiniEyeRx);
        Assert.Equal(original.MiniEyeRy, deserialized.MiniEyeRy);
        Assert.Equal(original.EyelidColorHex, deserialized.EyelidColorHex);
        Assert.Equal(original.IrisColorHex, deserialized.IrisColorHex);
        Assert.Equal(original.PupilColorHex, deserialized.PupilColorHex);
        Assert.Equal(original.BlushColorHex, deserialized.BlushColorHex);
    }

    [Fact]
    public void Existing_xiaohei_rig_json_deserializes_with_expected_coordinates()
    {
        string repoRoot = RepositoryPathLocator.FindRepoRoot();
        string rigPath = Path.Combine(repoRoot, "Assets", "Characters", "xiaohei", "rig.json");
        string json = File.ReadAllText(rigPath);

        CharacterRigConfig rig = CharacterPackJsonSerializer.DeserializeRig(json);

        Assert.Equal(0.417, rig.MainCenterX);
        Assert.Equal(0.195, rig.EarLeftPivotX);
        Assert.Equal(0.640, rig.EarRightPivotX);
        Assert.Equal("#2A272D", rig.EyelidColorHex);
        Assert.Equal("#FF8FA3", rig.BlushColorHex);
    }
}
