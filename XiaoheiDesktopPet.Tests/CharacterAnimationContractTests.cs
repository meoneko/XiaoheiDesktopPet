using XiaoheiDesktopPet.Contracts;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Verifies round-trip serialization and schema fidelity for anim.json contracts.
/// </summary>
public sealed class CharacterAnimationContractTests
{
    [Fact]
    public void Anim_config_with_painted_walk_eyes_round_trips_through_json()
    {
        CharacterAnimationConfig original = new()
        {
            CharacterId = "xiaohei",
            DisplayName = "Tiểu Hắc (Ghibli)",
            BadgeColorHex = "#1E1D23",
            WalkSheet = new WalkSheetConfig
            {
                File = "walk_sheet.png",
                FrameCount = 10,
                Fps = 12,
                FrameWidth = 220,
                FrameHeight = 180,
                EyeTrackingInWalk = false
            }
        };

        string json = CharacterPackJsonSerializer.SerializeAnimation(original);
        CharacterAnimationConfig deserialized = CharacterPackJsonSerializer.DeserializeAnimation(json);

        Assert.Equal("xiaohei", deserialized.CharacterId);
        Assert.Equal("Tiểu Hắc (Ghibli)", deserialized.DisplayName);
        Assert.Equal("#1E1D23", deserialized.BadgeColorHex);
        Assert.NotNull(deserialized.WalkSheet);
        Assert.Equal("walk_sheet.png", deserialized.WalkSheet.File);
        Assert.Equal(10, deserialized.WalkSheet.FrameCount);
        Assert.Equal(12, deserialized.WalkSheet.Fps);
        Assert.Equal(220, deserialized.WalkSheet.FrameWidth);
        Assert.Equal(180, deserialized.WalkSheet.FrameHeight);
        Assert.False(deserialized.WalkSheet.EyeTrackingInWalk);
        Assert.Empty(deserialized.WalkSheet.FrameEyes);
    }

    [Fact]
    public void Anim_config_with_live_walk_eye_tracking_round_trips_frame_eyes()
    {
        CharacterAnimationConfig original = new()
        {
            CharacterId = "calico",
            DisplayName = "Mèo Tam Thể (Ghibli)",
            BadgeColorHex = "#E89B4B",
            WalkSheet = new WalkSheetConfig
            {
                File = "walk_sheet.png",
                FrameCount = 2,
                Fps = 12,
                FrameWidth = 220,
                FrameHeight = 180,
                EyeTrackingInWalk = true,
                FrameEyes =
                [
                    new WalkFrameEyeSocket
                    {
                        LeftX = 0.62,
                        LeftY = 0.38,
                        RightX = 0.78,
                        RightY = 0.38,
                        Rx = 0.055,
                        Ry = 0.062
                    },
                    new WalkFrameEyeSocket
                    {
                        LeftX = 0.63,
                        LeftY = 0.36,
                        RightX = 0.79,
                        RightY = 0.36,
                        Rx = 0.055,
                        Ry = 0.062
                    }
                ]
            }
        };

        string json = CharacterPackJsonSerializer.SerializeAnimation(original);
        CharacterAnimationConfig deserialized = CharacterPackJsonSerializer.DeserializeAnimation(json);

        Assert.NotNull(deserialized.WalkSheet);
        Assert.True(deserialized.WalkSheet.EyeTrackingInWalk);
        Assert.Equal(2, deserialized.WalkSheet.FrameEyes.Count);
        Assert.Equal(0.62, deserialized.WalkSheet.FrameEyes[0].LeftX);
        Assert.Equal(0.38, deserialized.WalkSheet.FrameEyes[0].LeftY);
        Assert.Equal(0.78, deserialized.WalkSheet.FrameEyes[0].RightX);
        Assert.Equal(0.38, deserialized.WalkSheet.FrameEyes[0].RightY);
        Assert.Equal(0.055, deserialized.WalkSheet.FrameEyes[0].Rx);
        Assert.Equal(0.062, deserialized.WalkSheet.FrameEyes[0].Ry);
        Assert.Equal(0.63, deserialized.WalkSheet.FrameEyes[1].LeftX);
        Assert.Equal(0.36, deserialized.WalkSheet.FrameEyes[1].LeftY);
    }

    [Fact]
    public void Spec_anim_json_sample_deserializes_to_expected_contract()
    {
        const string specJson = """
            {
              "characterId": "xiaohei",
              "displayName": "Tiểu Hắc (Ghibli)",
              "badgeColorHex": "#1E1D23",
              "walkSheet": {
                "file": "walk_sheet.png",
                "frameCount": 10,
                "fps": 12,
                "frameWidth": 220,
                "frameHeight": 180,
                "eyeTrackingInWalk": false,
                "frameEyes": [
                  { "leftX": 0.62, "leftY": 0.38, "rightX": 0.78, "rightY": 0.38, "rx": 0.055, "ry": 0.062 }
                ]
              }
            }
            """;

        CharacterAnimationConfig config = CharacterPackJsonSerializer.DeserializeAnimation(specJson);

        Assert.Equal("xiaohei", config.CharacterId);
        Assert.Equal("Tiểu Hắc (Ghibli)", config.DisplayName);
        Assert.Equal("#1E1D23", config.BadgeColorHex);
        Assert.NotNull(config.WalkSheet);
        Assert.Equal("walk_sheet.png", config.WalkSheet.File);
        Assert.Equal(10, config.WalkSheet.FrameCount);
        Assert.Equal(12, config.WalkSheet.Fps);
        Assert.Equal(220, config.WalkSheet.FrameWidth);
        Assert.Equal(180, config.WalkSheet.FrameHeight);
        Assert.False(config.WalkSheet.EyeTrackingInWalk);
        Assert.Single(config.WalkSheet.FrameEyes);
        Assert.Equal(0.62, config.WalkSheet.FrameEyes[0].LeftX);
        Assert.Equal(0.062, config.WalkSheet.FrameEyes[0].Ry);
        Assert.Null(config.WalkSheet.StrideWidthRatio);
        Assert.Null(config.WalkSheet.WalkTiltDegrees);
    }

    [Fact]
    public void Anim_config_with_stride_width_ratio_and_walk_tilt_round_trips_through_json()
    {
        CharacterAnimationConfig original = new()
        {
            CharacterId = "xiaohei",
            DisplayName = "Tiểu Hắc (Ghibli)",
            BadgeColorHex = "#1E1D23",
            WalkSheet = new WalkSheetConfig
            {
                File = "walk_sheet.png",
                FrameCount = 12,
                Fps = 12,
                FrameWidth = 220,
                FrameHeight = 180,
                EyeTrackingInWalk = false,
                StrideWidthRatio = 0.4825,
                WalkTiltDegrees = 0.0
            }
        };

        string json = CharacterPackJsonSerializer.SerializeAnimation(original);
        CharacterAnimationConfig deserialized = CharacterPackJsonSerializer.DeserializeAnimation(json);

        Assert.NotNull(deserialized.WalkSheet);
        Assert.Equal(0.4825, deserialized.WalkSheet.StrideWidthRatio);
        Assert.Equal(0.0, deserialized.WalkSheet.WalkTiltDegrees);
    }
}
