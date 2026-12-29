using System.Collections.Generic;
using System.Drawing;
using System.IO;
using XiaoheiDesktopPet.DeskStage;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskStagePageTests
{
    private const string Policy =
        "default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob:; connect-src 'self' data: blob:; media-src 'self' blob:; font-src 'self'";

    [Theory]
    [InlineData("https://deskstage.example/index.html", true)]
    [InlineData("https://DeskStage.example/assets/x.js", true)]
    [InlineData("https://deskstage.example:443/", true)]
    [InlineData("http://deskstage.example/index.html", false)]
    [InlineData("https://deskstage.example:8443/", false)]
    [InlineData("https://deskstage.example.evil.test/", false)]
    [InlineData("https://evil.test/https://deskstage.example/", false)]
    [InlineData("https://someone@deskstage.example/", false)]
    [InlineData("file:///C:/index.html", false)]
    [InlineData("about:blank", false)]
    [InlineData("data:text/html,hi", false)]
    [InlineData("", false)]
    public void Only_the_page_of_the_desk_stage_is_its_own_origin(string source, bool isOwn)
    {
        Assert.Equal(isOwn, DeskPage.IsOwnOrigin(source));
    }

    [Theory]
    [InlineData(96, 420, 440)]
    [InlineData(144, 630, 660)]
    [InlineData(120, 525, 550)]
    public void The_window_has_the_layout_size_at_the_scale_of_its_monitor(int dpi, int width, int height)
    {
        Assert.Equal(new Size(width, height), DeskPlacement.SizeAt(dpi));
    }

    [Fact]
    public void The_window_starts_at_the_bottom_right_above_the_taskbar()
    {
        var workArea = new Rectangle(0, 0, 2880, 1740);

        Assert.Equal(new Rectangle(2250, 1080, 630, 660), DeskPlacement.BottomRight(workArea, 144));
    }

    [Fact]
    public void Without_the_built_page_the_stage_says_its_files_are_missing()
    {
        using var folder = new TemporaryDirectory();
        var failures = new List<DeskStageFailure>();
        var stage = new DeskStageWindow(folder.File("data"), folder.File("no-page"), _ => { });

        stage.Open(() => Assert.Fail("It has nothing to show."), failures.Add);
        stage.Close();

        Assert.Equal(new[] { DeskStageFailure.PageMissing }, failures);
        Assert.False(Directory.Exists(folder.File("data")));
    }

    [Fact]
    public void The_page_carries_the_content_security_policy_of_the_spec()
    {
        string page = File.ReadAllText(
            Path.Combine(RepositoryPathLocator.FindRepoRoot(), "DeskStage", "index.html"));

        Assert.Contains($"<meta http-equiv=\"Content-Security-Policy\" content=\"{Policy}\"", page);
    }
}
