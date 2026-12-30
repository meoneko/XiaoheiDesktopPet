using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class McpSectionTests : IDisposable
{
    private readonly McpRig _rig = new(McpRig.Claude);
    private readonly SettingsStore _settings;
    private readonly CompanionHub _hub;
    private string? _copied;

    public McpSectionTests()
    {
        _settings = new SettingsStore(_rig.Root.File("settings"), new ManualDebounceScheduler());
        _hub = new CompanionHub(_rig.DataRoot, _ => { }, () => 0);
    }

    public void Dispose()
    {
        _hub.Dispose();
        _settings.Dispose();
        _rig.Dispose();
    }

    private ConnectorViewModel Model() => new(_rig.Connector(), _settings, _hub, text => _copied = text);

    private ConnectorViewModel HooksModel() => new(
        new ClaudeCodeConnector(_rig.ClaudeDirectory, _rig.Root.File("XiaoheiDesktopPet.exe"), "", _rig.Time),
        _settings,
        _hub,
        _ => { });

    [Fact]
    public async Task Adding_turns_the_server_on_and_the_token_is_never_said()
    {
        _rig.Write("{}");
        using ConnectorViewModel model = Model();
        await model.RefreshAsync();
        Assert.Equal(McpLabels.NotConnected, model.StateText);
        Assert.Equal(McpLabels.TokenWarning, model.Warning);

        await model.ConnectAsync();

        Assert.True(_settings.Current.CompanionServer);
        Assert.Equal(McpLabels.Connected, model.StateText);
        Assert.Equal(McpLabels.ConnectedNow(_rig.Backups().Single()), model.Message);
        AssertSaysNoToken(model);
        await model.DisconnectAsync();
        Assert.Equal(McpLabels.NotConnected, model.StateText);
        AssertSaysNoToken(model);
    }

    [Fact]
    public async Task Copying_puts_the_entry_with_its_token_on_the_clipboard_only()
    {
        using ConnectorViewModel model = Model();
        await model.RefreshAsync();

        await model.CopyAsync();

        bool isThere = _copied!.Contains(McpRig.Token);
        Assert.True(isThere);
        Assert.Equal(McpLabels.Copied, model.Message);
        AssertSaysNoToken(model);
    }

    [Fact]
    public async Task Changing_the_port_marks_the_open_row_out_of_date()
    {
        _rig.Connector().Connect();
        using ConnectorViewModel model = new(
            new ClaudeCodeMcpConnector(
                _rig.Home, _rig.ClaudeDirectory, "", _rig.DataRoot, () => _settings.Current.CompanionPort, _rig.Time),
            _settings,
            _hub,
            _ => { });
        await model.RefreshAsync();
        Assert.Equal(McpLabels.Connected, model.StateText);
        var told = new TaskCompletionSource();
        model.PropertyChanged += (_, _) =>
        {
            if (model.StateText == McpLabels.OutOfDate)
            {
                told.TrySetResult();
            }
        };

        _settings.Update(settings => settings with { CompanionPort = 30000 });

        await told.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(McpLabels.Update, model.ConnectText);
        Assert.True(model.CanConnect);
        Assert.Contains(McpLabels.OldPort, model.Notes);
    }

    [Fact]
    public async Task An_entry_that_is_not_ours_offers_neither_add_nor_remove()
    {
        _rig.Write("{\"mcpServers\": {\"xiaohei-desktop-pet\": {\"command\": \"x\"}}}");
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.Equal(McpLabels.NameTaken, model.StateText);
        Assert.False(model.CanConnect);
        Assert.False(model.CanDisconnect);
        Assert.True(model.CanCopy);
    }

    [Fact]
    public async Task A_file_that_cannot_be_edited_says_that_copying_still_works()
    {
        _rig.Write("{ // mine\n}");
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.True(model.CanCopy);
        Assert.False(model.CanConnect);
        Assert.False(model.CanDisconnect);
        Assert.Contains(ConnectorLabels.CanStillCopy, model.Notes);
    }

    [Fact]
    public void Each_tool_is_one_section_with_both_parts_and_names_that_tell_them_apart()
    {
        StaThread.Run(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using var model = new SettingsViewModel(
                _settings, () => new[] { new PetSkin() }, () => new PetSkin(), new FakeProcessStarter(), () => { });
            using var progress = new ProgressStore(_settings.DataRoot, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            using ConnectorViewModel hooks = HooksModel();
            using ConnectorViewModel mcp = Model();
            var window = new SettingsWindow(model, typing, IdleCompanion.For(_settings), hooks, mcp);

            GroupBox section = SettingsWindowTree.Descendants(window)
                .OfType<GroupBox>()
                .Single(box => (string)box.Header == ConnectorLabels.Title);
            string[] buttons = SettingsWindowTree.Descendants(section)
                .OfType<Button>()
                .Select(AutomationProperties.GetName)
                .ToArray();

            Assert.Equal(
                new[]
                {
                    ConnectorLabels.Connect, ConnectorLabels.Disconnect, ConnectorLabels.Copy,
                    McpLabels.Connect, McpLabels.Disconnect, McpLabels.Copy
                },
                buttons);
            Assert.Single(
                SettingsWindowTree.Descendants(window).OfType<TextBlock>(), t => t.Text == McpLabels.Intro);
        });
    }

    [Fact]
    public void Copied_secrets_ask_to_stay_out_of_clipboard_history_and_sync()
    {
        StaThread.Run(() =>
        {
            DataObject data = SecretClipboard.DataFor("secret");

            Assert.Equal("secret", data.GetText());
            foreach (string format in SecretClipboard.KeepOut)
            {
                var value = Assert.IsType<MemoryStream>(data.GetData(format));
                Assert.Equal(new byte[sizeof(int)], value.ToArray());
            }
        });
    }

    private void AssertSaysNoToken(ConnectorViewModel model)
    {
        string[] said = model.Notes
            .Append(model.StateText)
            .Append(model.Message)
            .Append(model.ServerText)
            .Append(model.FilePath)
            .Append(model.Warning)
            .OfType<string>()
            .ToArray();
        // Not DoesNotContain, which would print the text.
        bool isSaid = said.Any(text => text.Contains(McpRig.Token, StringComparison.OrdinalIgnoreCase));
        Assert.False(isSaid);
    }
}
