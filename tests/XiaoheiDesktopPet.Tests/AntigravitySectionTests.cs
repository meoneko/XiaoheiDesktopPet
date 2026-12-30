using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Threading;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class AntigravitySectionTests : IDisposable
{
    private readonly AntigravityRig _rig = new();
    private readonly SettingsStore _settings;
    private readonly CompanionHub _hub;

    public AntigravitySectionTests()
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

    private ConnectorViewModel Model() => new(_rig.Connector(), _settings, _hub, _ => { });

    [Fact]
    public async Task The_row_says_before_connecting_that_approval_cannot_be_reported()
    {
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.Equal("Antigravity", model.Title);
        Assert.Contains("Không hỗ trợ báo chờ duyệt", model.Reports);
        Assert.Equal(_rig.ConfigPath, model.FilePath);
        Assert.Equal(ConnectorLabels.NotConnected, model.StateText);
        Assert.Contains(AntigravityLabels.SharedFile, model.Notes);
        Assert.Contains(AntigravityLabels.WhileWaiting, model.Notes);
        Assert.Contains(ConnectorLabels.WhatConnectingDoes, model.Notes);
        // The test rig's folder has a space in its name.
        Assert.Contains(AntigravityLabels.QuotedPath, model.Notes);
        Assert.True(model.CanConnect);
        Assert.True(model.CanCopy);
    }

    [Fact]
    public async Task Connecting_and_disconnecting_work_as_in_the_other_row()
    {
        _rig.Write("{}");
        using ConnectorViewModel model = Model();
        await model.RefreshAsync();

        await model.ConnectAsync();

        Assert.True(_settings.Current.CompanionServer);
        Assert.Equal(ConnectorLabels.Connected, model.StateText);
        Assert.Contains(_rig.Backups().Single(), model.Message);

        await model.DisconnectAsync();

        Assert.Equal(ConnectorLabels.NotConnected, model.StateText);
        Assert.Equal("{}", _rig.Text);
    }

    [Fact]
    public async Task An_unsafe_path_offers_neither_connect_nor_copy()
    {
        _rig.Exe = @"C:\100%\XiaoheiDesktopPet.exe";
        using ConnectorViewModel model = Model();

        await model.RefreshAsync();

        Assert.False(model.CanConnect);
        Assert.False(model.CanCopy);
        Assert.Contains(ConnectorLabels.UnsafePath, model.Notes);
        Assert.DoesNotContain(ConnectorLabels.NotThePetProgram, model.Notes);
    }

    [Fact]
    public async Task A_refused_file_gets_a_message_and_the_copy_stays()
    {
        _rig.Write("[]");
        using ConnectorViewModel model = Model();
        await model.RefreshAsync();

        await model.ConnectAsync();

        Assert.StartsWith(ConnectorLabels.Refused(ConfigOutcome.UnexpectedShape), model.Message);
        Assert.EndsWith(ConnectorLabels.CanStillCopy, model.Message);
    }

    [Fact]
    public async Task A_tool_on_a_slow_disk_does_not_hold_up_the_other_row()
    {
        using var claude = new ClaudeCodeRig();
        using var release = new ManualResetEventSlim();
        var slow = new AntigravityConnector(
            _rig.ConfigDirectory, _rig.Exe, new[] { _rig.Program }, _rig.Time, _ =>
            {
                release.Wait();
                return null;
            });
        using var slowRow = new ConnectorViewModel(slow, _settings, _hub, _ => { });
        using var fastRow = new ConnectorViewModel(claude.Connector(), _settings, _hub, _ => { });

        Task waiting = slowRow.RefreshAsync();
        await fastRow.RefreshAsync();

        Assert.Equal(ConnectorLabels.NotConnected, fastRow.StateText);
        Assert.Equal(ConnectorLabels.Checking, slowRow.StateText);
        release.Set();
        await waiting;
        Assert.Equal(ConnectorLabels.NotConnected, slowRow.StateText);
    }

    [Fact]
    public void The_window_has_one_row_for_each_tool_in_order()
    {
        StaThread.Run(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using var claude = new ClaudeCodeRig();
            using var model = new SettingsViewModel(
                _settings, () => new[] { new PetSkin() }, () => new PetSkin(), new FakeProcessStarter(), () => { });
            using var progress = new ProgressStore(_settings.DataRoot, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            using var claudeRow = new ConnectorViewModel(claude.Connector(), _settings, _hub, _ => { });
            using var antigravityRow = Model();
            var window = new SettingsWindow(model, typing, IdleCompanion.For(_settings), claudeRow, antigravityRow);

            string[] toolHeaders = SettingsWindowTree.Descendants(window)
                .OfType<GroupBox>()
                .Select(box => (string)box.Header)
                .Where(header => header is "Claude Code" or "Antigravity")
                .ToArray();

            Assert.Equal(new[] { "Claude Code", "Antigravity" }, toolHeaders);
        });
    }
}
