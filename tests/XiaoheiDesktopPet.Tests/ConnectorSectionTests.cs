using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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

public sealed class ConnectorSectionTests : IDisposable
{
    private readonly ClaudeCodeRig _rig = new();
    private readonly SettingsStore _settings;
    private readonly CompanionHub _hub;
    private string? _copied;
    private Exception? _clipboardError;

    public ConnectorSectionTests()
    {
        string data = _rig.Root.File("data");
        _settings = new SettingsStore(data, new ManualDebounceScheduler());
        _hub = new CompanionHub(data, _ => { }, () => 0);
    }

    public void Dispose()
    {
        _hub.Dispose();
        _settings.Dispose();
        _rig.Dispose();
    }

    private ConnectorViewModel Model() => new(_rig.Connector(), _settings, _hub, text =>
    {
        if (_clipboardError != null)
        {
            throw _clipboardError;
        }

        _copied = text;
    });

    [Fact]
    public async Task Nothing_is_claimed_before_the_file_has_been_read()
    {
        _rig.Connector().Connect();
        using ConnectorViewModel model = Model();

        Assert.Equal(ConnectorLabels.Checking, model.StateText);
        Assert.False(model.CanConnect);
        Assert.False(model.CanDisconnect);

        await model.RefreshAsync();

        Assert.Equal(ConnectorLabels.Connected, model.StateText);
        Assert.False(model.CanConnect);
        Assert.True(model.CanDisconnect);
    }

    [Fact]
    public async Task The_state_is_read_again_each_time()
    {
        using ConnectorViewModel model = Model();
        await model.RefreshAsync();
        Assert.Equal(ConnectorLabels.NotConnected, model.StateText);

        _rig.Connector().Connect();
        await model.RefreshAsync();

        Assert.Equal(ConnectorLabels.Connected, model.StateText);
    }

    [Fact]
    public async Task Connecting_turns_the_server_on_and_names_the_backup()
    {
        _rig.Write("{}");
        using ConnectorViewModel model = Model();
        await model.RefreshAsync();
        Assert.False(_settings.Current.CompanionServer);

        await model.ConnectAsync();

        Assert.True(_settings.Current.CompanionServer);
        Assert.Equal(ConnectorLabels.Connected, model.StateText);
        Assert.Contains(_rig.Backups().Single(), model.Message);

        await model.DisconnectAsync();

        Assert.Equal(ConnectorLabels.NotConnected, model.StateText);
        Assert.Equal("{}", _rig.Text);
        Assert.True(_settings.Current.CompanionServer);
    }

    [Fact]
    public async Task A_refused_file_gets_a_message_and_the_copy_stays()
    {
        _rig.Write("{ // mine\n}");
        using ConnectorViewModel model = Model();
        await model.RefreshAsync();
        Assert.Equal(ConnectorLabels.Problem(ConfigOutcome.Invalid), model.StateText);
        Assert.True(model.CanConnect);

        await model.ConnectAsync();

        Assert.StartsWith(ConnectorLabels.Refused(ConfigOutcome.Invalid), model.Message);
        Assert.EndsWith(ConnectorLabels.CanStillCopy, model.Message);
        Assert.False(_settings.Current.CompanionServer);
        Assert.Equal("{ // mine\n}", _rig.Text);
        await model.CopyAsync();
        Assert.Equal(_rig.Connector().Snippet(), _copied);
        Assert.Equal(ConnectorLabels.Copied, model.Message);
    }

    [Fact]
    public async Task A_locked_clipboard_is_said_and_not_thrown()
    {
        _clipboardError = new COMException("locked", unchecked((int)0x800401D0));
        using ConnectorViewModel model = Model();

        await model.CopyAsync();

        Assert.Equal(ConnectorLabels.ClipboardBusy, model.Message);
    }

    [Fact]
    public async Task A_busy_port_shows_in_the_row_once_connected()
    {
        using var taken = new FakeCompanionListener();
        using ConnectorViewModel model = Model();
        _hub.Apply(isEnabled: true, taken.Port);
        await model.RefreshAsync();
        Assert.Null(model.ServerText);

        await model.ConnectAsync();

        Assert.Equal(SettingLabels.CompanionPortBusy(taken.Port), model.ServerText);
        _hub.Apply(isEnabled: false, taken.Port);
        Assert.Equal(ConnectorLabels.ServerOff, model.ServerText);
    }

    [Fact]
    public async Task The_notes_say_what_the_user_needs_before_connecting()
    {
        _rig.Install("2.1.332");
        _rig.Write("{\"disableAllHooks\": true}");
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.Equal(_rig.ConfigPath, model.FilePath);
        Assert.Contains(ConnectorLabels.WhatConnectingDoes, model.Notes);
        Assert.Contains(ConnectorLabels.DisconnectBeforeMoving, model.Notes);
        Assert.Contains(ConnectorLabels.HooksDisabled, model.Notes);
        Assert.Contains(ConnectorLabels.NoInterrupt(new Version(2, 1, 332)), model.Notes);
    }

    [Fact]
    public async Task Run_through_the_dotnet_host_there_is_nothing_to_install_or_copy()
    {
        _rig.Exe = @"C:\Program Files\dotnet\dotnet.exe";
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.False(model.CanConnect);
        Assert.False(model.CanCopy);
        Assert.Contains(ConnectorLabels.NotThePetProgram, model.Notes);
    }

    [Fact]
    public async Task With_no_known_config_file_every_button_is_off()
    {
        var connector = new ClaudeCodeConnector(null, _rig.Exe, _rig.InstallDirectory, _rig.Time);
        using var model = new ConnectorViewModel(connector, _settings, _hub, _ => { });

        await model.RefreshAsync();

        Assert.Equal(ConnectorLabels.Problem(ConfigOutcome.Unsupported), model.StateText);
        Assert.False(model.CanConnect);
        Assert.False(model.CanDisconnect);
    }

    [Fact]
    public async Task A_claude_too_old_offers_no_connect()
    {
        _rig.Install("2.0.1");
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.False(model.CanConnect);
        Assert.False(model.CanCopy);
        Assert.Contains(ConnectorLabels.TooOld(new Version(2, 0, 1)), model.Notes);
    }

    [Fact]
    public async Task The_button_says_what_it_will_repair()
    {
        _rig.Connector().Connect();
        _rig.Exe = _rig.Root.File(Path.Combine("moved", "XiaoheiDesktopPet.exe"));
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.Equal(ConnectorLabels.Repair, model.ConnectText);
        Assert.True(model.CanConnect);
        Assert.Equal(ConnectorLabels.OtherFolder, model.StateText);
        Assert.Contains(model.Notes, note => note.StartsWith(ConnectorLabels.OtherPet(string.Empty)));
        await model.ConnectAsync();
        Assert.Equal(ConnectorLabels.Connected, model.StateText);
    }

    [Fact]
    public void The_window_has_the_row_with_named_buttons()
    {
        _rig.Write("{}");
        StaThread.Run(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using var model = new SettingsViewModel(
                _settings, () => new[] { new PetSkin() }, () => new PetSkin(), new FakeProcessStarter(), () => { });
            using var progress = new ProgressStore(_settings.DataRoot, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            using var claude = Model();
            var window = new SettingsWindow(model, typing, IdleCompanion.For(_settings), claude);
            Wait(claude.RefreshAsync());

            Button connect = SettingsWindowTree.Named<Button>(window, ConnectorLabels.Connect);
            Button disconnect = SettingsWindowTree.Named<Button>(window, ConnectorLabels.Disconnect);
            SettingsWindowTree.Named<Button>(window, ConnectorLabels.Copy);
            Assert.False(disconnect.IsEnabled);
            Assert.Contains(
                SettingsWindowTree.Descendants(window).OfType<TextBlock>(), t => t.Text == ConnectorLabels.Reports);
            string[] names = SettingsWindowTree.Descendants(window)
                .OfType<FrameworkElement>()
                .Where(element => element is ButtonBase or TextBox)
                .Select(AutomationProperties.GetName)
                .ToArray();
            Assert.All(names, name => Assert.False(string.IsNullOrWhiteSpace(name)));
            Assert.Equal(_rig.ConfigPath, SettingsWindowTree.Named<TextBox>(window, ConnectorLabels.FileName).Text);

            connect.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Wait(claude.Pending);

            Assert.True(disconnect.IsEnabled);
            Assert.False(connect.IsEnabled);
            Assert.Contains(
                SettingsWindowTree.Descendants(window).OfType<TextBlock>(), t => t.Text == ConnectorLabels.Connected);
        });
    }

    [Fact]
    public void Config_details_start_collapsed_while_status_and_messages_remain_visible()
    {
        _rig.Write("{ // invalid json\n}");
        StaThread.Run(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using ConnectorViewModel model = Model();
            var section = new ConnectorSectionView(model);
            Wait(model.RefreshAsync());

            Expander details = SettingsWindowTree.Named<Expander>(section, "Chi tiết cấu hình");
            Assert.False(details.IsExpanded);

            var detailsContent = (DependencyObject)details.Content;
            Assert.Equal(_rig.ConfigPath, SettingsWindowTree.Named<TextBox>(detailsContent, ConnectorLabels.FileName).Text);
            Assert.NotNull(SettingsWindowTree.Named<Button>(detailsContent, ConnectorLabels.Copy));

            Button connect = SettingsWindowTree.Named<Button>(section, ConnectorLabels.Connect);
            connect.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Wait(model.Pending);

            TextBlock message = SettingsWindowTree.Descendants(section).OfType<TextBlock>()
                .Single(t => t.Text == model.Message);
            Assert.Equal(Visibility.Visible, message.Visibility);
            Assert.DoesNotContain(message, SettingsWindowTree.Descendants(detailsContent));
        });
    }

    private static void Wait(Task task)
    {
        while (!task.IsCompleted)
        {
            StaThread.Pump();
            Thread.Sleep(5);
        }

        task.GetAwaiter().GetResult();
    }
}
