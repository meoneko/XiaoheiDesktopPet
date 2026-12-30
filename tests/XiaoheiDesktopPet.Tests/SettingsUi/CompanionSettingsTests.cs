using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class CompanionSettingsTests : IDisposable
{
    private readonly CompanionHubRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void The_switch_and_the_port_are_remembered()
    {
        using (SettingsStore store = OpenStore())
        {
            store.Update(s => s with { CompanionServer = true, CompanionPort = 30123 });
        }

        JsonNode saved = JsonNode.Parse(File.ReadAllText(_rig.DataRoot.File("settings.json")))!;
        Assert.True((bool)saved["companionServer"]!);
        Assert.Equal(30123, (int)saved["companionPort"]!);
        using SettingsStore reopened = OpenStore();
        Assert.True(reopened.Current.CompanionServer);
        Assert.Equal(30123, reopened.Current.CompanionPort);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1023")]
    [InlineData("65536")]
    [InlineData("\"8080\"")]
    public void A_stored_port_that_cannot_be_used_falls_back_to_the_default(string port)
    {
        File.WriteAllText(_rig.DataRoot.File("settings.json"), $"{{\"schemaVersion\": 1, \"companionPort\": {port}}}");

        using SettingsStore store = OpenStore();

        Assert.Equal(PetSettings.DefaultCompanionPort, store.Current.CompanionPort);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("80")]
    [InlineData("70000")]
    [InlineData("30000.5")]
    [InlineData("-30000")]
    public void A_port_that_is_not_one_is_explained_and_not_applied(string typed)
    {
        using SettingsStore store = OpenStore();
        using var model = new CompanionViewModel(store, _rig.Hub);

        model.PortText = typed;
        model.ApplyPort();

        Assert.Equal(SettingLabels.CompanionPortInvalid, model.PortError);
        Assert.Equal(PetSettings.DefaultCompanionPort, store.Current.CompanionPort);
        Assert.Equal(typed, model.PortText);
    }

    [Fact]
    public void A_typed_port_applies_only_when_asked_to()
    {
        using SettingsStore store = OpenStore();
        using var model = new CompanionViewModel(store, _rig.Hub);
        model.PortText = "abc";
        model.ApplyPort();

        model.PortText = " 30123 ";
        Assert.Equal(PetSettings.DefaultCompanionPort, store.Current.CompanionPort);
        model.ApplyPort();

        Assert.Equal(30123, store.Current.CompanionPort);
        Assert.Equal("30123", model.PortText);
        Assert.Null(model.PortError);
    }

    [Fact]
    public void The_section_says_whether_the_server_runs_and_how_many_sessions_it_has()
    {
        using SettingsStore store = OpenStore();
        using var model = new CompanionViewModel(store, _rig.Hub);
        Assert.Equal(SettingLabels.CompanionOff, model.StatusText);
        int port = CompanionWire.FreePort();
        var other = new TcpListener(IPAddress.Loopback, port);
        other.Start();

        _rig.Hub.Apply(isEnabled: true, port);
        Assert.Equal(SettingLabels.CompanionPortBusy(port), model.StatusText);
        other.Stop();
        store.Update(s => s with { CompanionServer = true, CompanionPort = port });
        model.ApplyPort();
        Assert.Equal(SettingLabels.CompanionRunning(port), model.StatusText);

        CompanionWire.Send(port, _rig.Token, CompanionWire.Event());
        _rig.RunUiQueue();
        Assert.Equal(SettingLabels.CompanionSessionCount(1), model.SessionCountText);
    }

    [Fact]
    public void Events_that_leave_the_status_as_it_was_do_not_announce_it_again()
    {
        using SettingsStore store = OpenStore();
        using var model = new CompanionViewModel(store, _rig.Hub);
        _rig.Start();
        var announced = new List<string?>();
        model.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        _rig.Send(CompanionWire.Event());

        Assert.Equal(new[] { nameof(CompanionViewModel.SessionCountText) }, announced);
    }

    [Fact]
    public void The_window_has_the_switch_the_port_box_and_the_status_and_never_the_token()
    {
        StaThread.Run(() =>
        {
            using SettingsStore store = OpenStore();
            using var model = new SettingsViewModel(
                store, () => new[] { new PetSkin() }, () => new PetSkin(), new FakeProcessStarter(), () => { });
            using var progress = new ProgressStore(_rig.DataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            using var companion = new CompanionViewModel(store, _rig.Hub);
            int chosen = CompanionWire.FreePort();
            var window = new SettingsWindow(model, typing, companion);
            StaThread.Pump();

            CheckBox enabled = SettingsWindowTree.Named<CheckBox>(window, SettingLabels.CompanionSwitch);
            TextBox port = SettingsWindowTree.Named<TextBox>(window, SettingLabels.CompanionPort);
            Assert.False(enabled.IsChecked);
            enabled.IsChecked = true;
            Assert.True(store.Current.CompanionServer);
            Assert.Equal("27420", port.Text);
            Button apply = SettingsWindowTree.Named<Button>(window, SettingLabels.CompanionApplyPort);
            var click = new RoutedEventArgs(Button.ClickEvent);
            port.Text = "abc";
            apply.RaiseEvent(click);
            TextBlock error = SettingsWindowTree.Descendants(window).OfType<TextBlock>()
                .Single(t => t.Text == SettingLabels.CompanionPortInvalid);
            Assert.Equal(Visibility.Visible, error.Visibility);

            port.Text = chosen.ToString();
            Assert.Equal(PetSettings.DefaultCompanionPort, store.Current.CompanionPort);
            apply.RaiseEvent(click);
            StaThread.Pump();
            Assert.Equal(chosen, store.Current.CompanionPort);
            Assert.Equal(Visibility.Collapsed, error.Visibility);

            string token = _rig.Token;
            string[] texts = SettingsWindowTree.Descendants(window).OfType<TextBlock>().Select(t => t.Text)
                .Concat(SettingsWindowTree.Descendants(window).OfType<TextBox>().Select(t => t.Text))
                .ToArray();
            Assert.Contains(SettingLabels.CompanionRunning(chosen), texts);
            Assert.DoesNotContain(texts, text => text.Contains(token));

            // A window that is never shown, only so that a key event has somewhere to come from.
            using var keys = new HwndSource(new HwndSourceParameters { WindowStyle = 0 });
            int typed = CompanionWire.FreePort();
            port.Text = typed.ToString();
            port.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, keys, 0, Key.Enter)
            {
                RoutedEvent = UIElement.KeyDownEvent
            });
            Assert.Equal(typed, store.Current.CompanionPort);
        });
    }

    [Fact]
    public void The_finished_chime_switch_is_on_until_turned_off_and_is_remembered()
    {
        using (SettingsStore store = OpenStore())
        {
            Assert.True(store.Current.CompanionFinishedChime);
            using var model = new CompanionViewModel(store, _rig.Hub);
            var announced = new List<string?>();
            model.PropertyChanged += (_, e) => announced.Add(e.PropertyName);
            model.PlaysFinishedChime = false;

            Assert.False(store.Current.CompanionFinishedChime);
            Assert.Contains(nameof(CompanionViewModel.PlaysFinishedChime), announced);
            store.TrySaveNow();
        }

        using SettingsStore reopened = OpenStore();
        Assert.False(reopened.Current.CompanionFinishedChime);
        Assert.Contains("\"companionFinishedChime\": false", File.ReadAllText(_rig.DataRoot.File("settings.json")));
    }

    [Fact]
    public void The_section_offers_the_switch_and_says_which_tools_can_raise_the_approval_chime()
    {
        StaThread.Run(() =>
        {
            using SettingsStore store = OpenStore();
            using var model = new CompanionViewModel(store, _rig.Hub);
            var section = new CompanionSectionView(model);
            StaThread.Pump();

            CheckBox chime = SettingsWindowTree.Named<CheckBox>(section, SettingLabels.CompanionFinishedChime);
            Assert.True(chime.IsChecked);
            chime.IsChecked = false;
            Assert.False(store.Current.CompanionFinishedChime);
            Assert.Contains(
                SettingsWindowTree.Descendants(section).OfType<TextBlock>(),
                text => text.Text == SettingLabels.CompanionChimeNote);
        });
    }

    [Fact]
    public void Port_and_security_details_start_collapsed_inside_an_expander()
    {
        StaThread.Run(() =>
        {
            using SettingsStore store = OpenStore();
            using var model = new CompanionViewModel(store, _rig.Hub);
            var section = new CompanionSectionView(model);
            StaThread.Pump();

            Expander portExpander = SettingsWindowTree.Named<Expander>(section, "Cấu hình cổng & bảo mật");
            Assert.False(portExpander.IsExpanded);

            TextBox portBox = SettingsWindowTree.Named<TextBox>((DependencyObject)portExpander.Content, SettingLabels.CompanionPort);
            Button apply = SettingsWindowTree.Named<Button>((DependencyObject)portExpander.Content, SettingLabels.CompanionApplyPort);
            Assert.Equal("27420", portBox.Text);
            Assert.NotNull(apply);
        });
    }

    private SettingsStore OpenStore() => new(_rig.DataRoot.Path, new ManualDebounceScheduler());
}
