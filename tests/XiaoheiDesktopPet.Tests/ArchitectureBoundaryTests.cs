using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Verifies one-way layering and zero-SkiaSharp boundaries across solution projects.
/// </summary>
public sealed class ArchitectureBoundaryTests
{
    [Fact]
    public void Desktop_pet_project_has_zero_skiasharp_or_third_party_package_references()
    {
        string repoRoot = RepositoryPathLocator.FindRepoRoot();
        string csprojPath = Path.Combine(repoRoot, "src", "XiaoheiDesktopPet", "XiaoheiDesktopPet.csproj");
        XDocument projectDoc = XDocument.Load(csprojPath);

        string[] packageRefs = projectDoc
            .Descendants("PackageReference")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .ToArray();

        string[] projectRefs = projectDoc
            .Descendants("ProjectReference")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .ToArray();

        Assert.Empty(packageRefs);
        Assert.DoesNotContain(
            projectRefs,
            reference => reference.Contains("XiaoheiPetStudio", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            projectRefs,
            reference => reference.Contains("XiaoheiDesktopPet.Contracts", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Only_the_desk_stage_project_references_webview2()
    {
        string repoRoot = RepositoryPathLocator.FindRepoRoot();

        string[] referencing = Directory
            .EnumerateFiles(repoRoot, "*.csproj", SearchOption.AllDirectories)
            // Git worktrees under .claude hold copies of every project.
            .Where(path => !Path.GetRelativePath(repoRoot, path).StartsWith('.'))
            .Where(path => XDocument.Load(path).Descendants("PackageReference").Any(reference =>
                ((string?)reference.Attribute("Include") ?? string.Empty)
                    .StartsWith("Microsoft.Web.WebView2", StringComparison.OrdinalIgnoreCase)))
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .ToArray();

        Assert.Equal(new[] { "XiaoheiDesktopPet.DeskStage" }, referencing);
    }

    [Fact]
    public void Shared_contracts_project_has_zero_external_or_wpf_dependencies()
    {
        string repoRoot = RepositoryPathLocator.FindRepoRoot();
        string csprojPath = Path.Combine(
            repoRoot,
            "src",
            "XiaoheiDesktopPet.Contracts",
            "XiaoheiDesktopPet.Contracts.csproj");
        XDocument projectDoc = XDocument.Load(csprojPath);

        string targetFramework = projectDoc.Descendants("TargetFramework").FirstOrDefault()?.Value ?? string.Empty;
        string useWpf = projectDoc.Descendants("UseWPF").FirstOrDefault()?.Value ?? string.Empty;

        Assert.Equal("net10.0", targetFramework);
        Assert.False(string.Equals(useWpf, "true", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(projectDoc.Descendants("PackageReference"));
        Assert.Empty(projectDoc.Descendants("ProjectReference"));
    }

    [Fact]
    public void Studio_core_project_targets_net100_with_skiasharp_only_and_zero_wpf()
    {
        string repoRoot = RepositoryPathLocator.FindRepoRoot();
        string csprojPath = Path.Combine(
            repoRoot,
            "src",
            "XiaoheiPetStudio.Core",
            "XiaoheiPetStudio.Core.csproj");
        XDocument projectDoc = XDocument.Load(csprojPath);

        string targetFramework = projectDoc.Descendants("TargetFramework").FirstOrDefault()?.Value ?? string.Empty;
        string useWpf = projectDoc.Descendants("UseWPF").FirstOrDefault()?.Value ?? string.Empty;

        string[] packageRefs = projectDoc
            .Descendants("PackageReference")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .ToArray();

        string[] projectRefs = projectDoc
            .Descendants("ProjectReference")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .ToArray();

        Assert.Equal("net10.0", targetFramework);
        Assert.False(string.Equals(useWpf, "true", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(new[] { "SkiaSharp" }, packageRefs);
        Assert.Single(projectRefs);
        Assert.Contains("XiaoheiDesktopPet.Contracts", projectRefs[0], StringComparison.OrdinalIgnoreCase);
    }
}
