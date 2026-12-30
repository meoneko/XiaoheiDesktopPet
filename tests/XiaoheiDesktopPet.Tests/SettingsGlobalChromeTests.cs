using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.Theme;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SettingsGlobalChromeTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void AntiCheat_infobar_appears_when_enabled_and_quick_disable_turns_it_off()
    {
        WithWindow((window, _, store, _) =>
        {
            Button quickDisable = SettingsWindowTree.Named<Button>(window, SettingLabels.QuickDisableSafeMode);
            Assert.Equal(Visibility.Collapsed, BannerFor(quickDisable).Visibility);

            store.Update(s => s with { AntiCheatSafeMode = true });
            StaThread.Pump();

            Assert.Equal(Visibility.Visible, BannerFor(quickDisable).Visibility);

            var invoke = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(quickDisable)
                .GetPattern(PatternInterface.Invoke)!;
            invoke.Invoke();
            StaThread.Pump();

            Assert.False(store.Current.AntiCheatSafeMode);
            Assert.Equal(Visibility.Collapsed, BannerFor(quickDisable).Visibility);
        });
    }

    [Fact]
    public void Save_warning_renders_in_global_infobar_with_screen_reader_visibility()
    {
        WithWindow(
            (window, _, _, _) =>
            {
                Border banner = SettingsWindowTree.Descendants(window)
                    .OfType<Border>()
                    .Single(border => border.Name == "SaveWarningInfoBar");
                Assert.Equal(Visibility.Visible, banner.Visibility);

                TextBlock message = SettingsWindowTree.Descendants(banner).OfType<TextBlock>().Single();
                string expected = SettingLabels.LoadNotice(FileLoadOutcome.NewerVersion)!;
                Assert.Equal(expected, message.Text);
                Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(message));
                Assert.Equal(expected, UIElementAutomationPeer.CreatePeerForElement(message).GetName());
            },
            seed: root => System.IO.File.WriteAllText(root.File("settings.json"), "{ \"schemaVersion\": 999 }"));
    }

    [Fact]
    public void Sidebar_status_dots_update_live_for_privacy_anticheat_and_companion_server()
    {
        StaThread.Run(() =>
        {
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => new[] { new PetSkin() },
                () => new PetSkin(),
                new FakeProcessStarter(),
                () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()),
                progress.LoadOutcome);
            using var hub = new CompanionHub(store.DataRoot, _ => { }, () => 0);
            using var companion = new CompanionViewModel(store, hub);
            var window = new SettingsWindow(model, typing, companion);
            StaThread.Pump();

            Ellipse privacyDot = SettingsWindowTree.Named<Ellipse>(window, SettingLabels.PrivacyStatusDotName);
            Ellipse aiDot = SettingsWindowTree.Named<Ellipse>(window, SettingLabels.CompanionStatusDotName);

            Assert.Equal(Visibility.Collapsed, privacyDot.Visibility);
            Assert.Equal(Visibility.Collapsed, aiDot.Visibility);

            store.Update(s => s with { ManualShield = true });
            StaThread.Pump();
            Assert.Equal(Visibility.Visible, privacyDot.Visibility);

            store.Update(s => s with { ManualShield = false, AntiCheatSafeMode = true });
            StaThread.Pump();
            Assert.Equal(Visibility.Visible, privacyDot.Visibility);

            store.Update(s => s with { AntiCheatSafeMode = false });
            StaThread.Pump();
            Assert.Equal(Visibility.Collapsed, privacyDot.Visibility);

            int freePort = FindFreePort();
            hub.Apply(true, freePort);
            StaThread.Pump();
            Assert.Equal(Visibility.Visible, aiDot.Visibility);
            Assert.Equal(window.FindResource(FluentThemeKeys.SuccessBrush), aiDot.Fill);

            using var blocker = new TcpListener(IPAddress.Loopback, 0);
            blocker.Start();
            int busyPort = ((IPEndPoint)blocker.LocalEndpoint).Port;
            hub.Apply(true, busyPort);
            StaThread.Pump();
            Assert.Equal(Visibility.Visible, aiDot.Visibility);
            Assert.Equal(window.FindResource(FluentThemeKeys.DangerBrush), aiDot.Fill);

            hub.Apply(false, freePort);
            StaThread.Pump();
            Assert.Equal(Visibility.Collapsed, aiDot.Visibility);
        });
    }

    [Fact]
    public void Quick_search_filters_switches_page_expands_registered_expander_and_moves_focus()
    {
        WithWindow((window, _, _, _) =>
        {
            TextBox searchBox = SettingsWindowTree.Named<TextBox>(window, SettingLabels.SearchInputName);

            searchBox.Text = "am luong";
            StaThread.Pump();

            Button soundHit = SettingsWindowTree.Descendants(window)
                .OfType<Button>()
                .First(button => AutomationProperties.GetName(button).Contains("Âm lượng", StringComparison.OrdinalIgnoreCase));

            var invokeSound = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(soundHit)
                .GetPattern(PatternInterface.Invoke)!;
            invokeSound.Invoke();
            StaThread.Pump();

            UIElement soundPage = SettingsWindowTree.Named<FrameworkElement>(window, "Trang: Âm thanh");
            Assert.Equal(Visibility.Visible, soundPage.Visibility);

            var expanderContent = new CheckBox { Content = "Tùy chọn nâng cao", IsTabStop = true };
            var collapsedExpander = new Expander
            {
                Header = "Chi tiết mật khẩu",
                IsExpanded = false,
                Content = expanderContent
            };
            var privacyPage = SettingsWindowTree.Named<StackPanel>(window, "Trang: Riêng tư & An toàn");
            privacyPage.Children.Add(collapsedExpander);
            window.RegisterSearchEntry(new SettingsSearchEntry(
                "Chi tiết mật khẩu nâng cao",
                SettingLabels.CategoryPrivacyAndSafety,
                SettingsCategory.PrivacyAndSafety,
                "mat khau chi tiet expander",
                () => expanderContent,
                () => collapsedExpander));

            searchBox.Text = "mat khau chi tiet";
            StaThread.Pump();

            Button privacyHit = SettingsWindowTree.Descendants(window)
                .OfType<Button>()
                .First(button => AutomationProperties.GetName(button)
                    .Contains("Chi tiết mật khẩu nâng cao", StringComparison.Ordinal));
            var invokePrivacy = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(privacyHit)
                .GetPattern(PatternInterface.Invoke)!;
            invokePrivacy.Invoke();
            StaThread.Pump();

            Assert.Equal(Visibility.Visible, privacyPage.Visibility);
            Assert.True(collapsedExpander.IsExpanded);
            Assert.True(
                expanderContent.IsKeyboardFocusWithin
                || expanderContent.IsFocused
                || FocusManager.GetFocusedElement(window) == expanderContent);

            Button clearSearch = SettingsWindowTree.Named<Button>(window, SettingLabels.SearchClear);
            var invokeClear = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(clearSearch)
                .GetPattern(PatternInterface.Invoke)!;
            invokeClear.Invoke();
            StaThread.Pump();

            Assert.Equal(string.Empty, searchBox.Text);
            Border resultsPanel = SettingsWindowTree.Descendants(window)
                .OfType<Border>()
                .Single(border => border.Name == "SearchResultsPopup");
            Assert.Equal(Visibility.Collapsed, resultsPanel.Visibility);
        });
    }

    [Fact]
    public void Quick_search_auto_expands_built_in_collapsed_expanders()
    {
        WithWindow((window, _, _, _) =>
        {
            TextBox searchBox = SettingsWindowTree.Named<TextBox>(window, SettingLabels.SearchInputName);

            Expander terminalExpander = SettingsWindowTree.Named<Expander>(window, SettingLabels.TerminalApps);
            Assert.False(terminalExpander.IsExpanded);
            InvokeSearchResult(window, searchBox, "Terminal", SettingLabels.TerminalApps);
            Assert.True(terminalExpander.IsExpanded);

            Expander passwordExpander = SettingsWindowTree.Named<Expander>(window, SettingLabels.PasswordNoteTitle);
            Assert.False(passwordExpander.IsExpanded);
            InvokeSearchResult(window, searchBox, "mat khau", SettingLabels.PasswordNoteTitle);
            Assert.True(passwordExpander.IsExpanded);

            Expander portExpander = SettingsWindowTree.Named<Expander>(window, "Cấu hình cổng & bảo mật");
            Assert.False(portExpander.IsExpanded);
            InvokeSearchResult(window, searchBox, "port", "Cấu hình cổng & bảo mật");
            Assert.True(portExpander.IsExpanded);
        });
    }

    private static void InvokeSearchResult(SettingsWindow window, TextBox searchBox, string query, string expectedTitle)
    {
        searchBox.Text = query;
        StaThread.Pump();

        Button hit = SettingsWindowTree.Descendants(window)
            .OfType<Button>()
            .First(button => AutomationProperties.GetName(button).Contains(expectedTitle, StringComparison.Ordinal));
        var invoke = (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(hit)
            .GetPattern(PatternInterface.Invoke)!;
        invoke.Invoke();
        StaThread.Pump();
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static FrameworkElement BannerFor(DependencyObject child)
    {
        DependencyObject? current = child;
        while (current != null)
        {
            if (current is Border border && border.Name == "AntiCheatInfoBar")
            {
                return border;
            }

            current = LogicalTreeHelper.GetParent(current);
        }

        throw new InvalidOperationException("AntiCheatInfoBar border was not found in logical ancestors.");
    }

    private void WithWindow(
        Action<SettingsWindow, SettingsViewModel, SettingsStore, CompanionViewModel> assert,
        Action<TemporaryDirectory>? seed = null)
    {
        StaThread.Run(() =>
        {
            seed?.Invoke(_dataRoot);
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => new[] { new PetSkin() },
                () => new PetSkin(),
                new FakeProcessStarter(),
                () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()),
                progress.LoadOutcome);
            using CompanionViewModel companion = IdleCompanion.For(store);
            var window = new SettingsWindow(model, typing, companion);
            StaThread.Pump();

            assert(window, model, store, companion);
        });
    }
}
