using XiaoheiDesktopPet.Connectors;

namespace XiaoheiDesktopPet.SettingsUi;

// What a row says that only its own tool and kind of connection can. The defaults are those of hooks.
public sealed record ConnectorTexts(
    string Title,
    string NotFound,
    string Reports,
    string HooksDisabled,
    Func<ConfigOutcome, string> Problem,
    Func<ConfigOutcome, string> Refused,
    // Asked only once the tool has been found.
    Func<ConnectorSnapshot, IEnumerable<string>> Notes)
{
    public string Heading { get; init; } = ConnectorLabels.HooksHeading;
    public string Connected { get; init; } = ConnectorLabels.Connected;
    public string NotConnected { get; init; } = ConnectorLabels.NotConnected;
    public string ConnectText { get; init; } = ConnectorLabels.Connect;
    public string UpdateText { get; init; } = ConnectorLabels.Update;
    public string DisconnectText { get; init; } = ConnectorLabels.Disconnect;
    public string CopyText { get; init; } = ConnectorLabels.Copy;
    public string FileLabel { get; init; } = ConnectorLabels.FileName;
    // A file that cannot be read leaves only the copy button.
    public bool CopyOnlyWhenUnreadable { get; init; }
    // Shown above the buttons.
    public string? Warning { get; init; }
    public string ServerOff { get; init; } = ConnectorLabels.ServerOff;
    public string Copied { get; init; } = ConnectorLabels.Copied;
    public Func<string?, string> ConnectedNow { get; init; } = ConnectorLabels.ConnectedNow;
    public Func<string?, string> DisconnectedNow { get; init; } = ConnectorLabels.Disconnected;

    public IReadOnlyList<string> ClosingNotes { get; init; } =
        new[] { ConnectorLabels.WhatConnectingDoes, ConnectorLabels.DisconnectBeforeMoving };

    public static ConnectorTexts For(ToolConnector connector) => connector switch
    {
        ClaudeCodeConnector => ConnectorLabels.ClaudeCode,
        AntigravityConnector => AntigravityLabels.Texts,
        ClaudeCodeMcpConnector => McpLabels.ClaudeCode,
        AntigravityMcpConnector => McpLabels.Antigravity,
        _ => throw new ArgumentOutOfRangeException(nameof(connector), connector, "No texts for this tool.")
    };
}
