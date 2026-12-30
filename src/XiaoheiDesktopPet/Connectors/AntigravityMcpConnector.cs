using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Connectors;

public sealed class AntigravityMcpConnector : McpConnector
{
    private const string ConfigName = "mcp_config.json";
    private const string UrlName = "serverUrl";

    private readonly IReadOnlyList<string> _installTraces;

    public AntigravityMcpConnector(
        string? configDirectory,
        IReadOnlyList<string> installTraces,
        string dataRoot,
        Func<int> port,
        TimeProvider time,
        Func<string, string?>? linkTarget = null)
        : base(configDirectory, ConfigName, dataRoot, port, time, linkTarget)
    {
        _installTraces = installTraces;
    }

    public static AntigravityMcpConnector ForThisUser(string dataRoot, Func<int> port)
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new AntigravityMcpConnector(
            AntigravityConnector.ConfigDirectoryFrom(profile),
            AntigravityConnector.InstallTraces(profile),
            dataRoot,
            port,
            TimeProvider.System);
    }

    private protected override IReadOnlyList<string> UrlKeys { get; } = new[] { UrlName, "url" };

    // There is nothing in an empty file to lose.
    private protected override bool TreatsBlankAsEmpty => true;

    private protected override JsonObject NewEntry(string url, JsonObject headers)
        => new() { [UrlName] = url, ["headers"] = headers };

    private protected override bool IsDisabled(JsonElement entry)
        => entry.TryGetProperty("disabled", out JsonElement disabled) && (disabled.ValueKind == JsonValueKind.True);

    protected override (bool IsPresent, Version? Version) Find() => (_installTraces.Any(Path.Exists), null);
}
