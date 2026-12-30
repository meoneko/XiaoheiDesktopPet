using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class PrivacySettingsTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void The_switch_and_the_lists_are_written_to_settings_json_and_read_back()
    {
        using (SettingsStore store = OpenStore())
        {
            store.Update(s => s with
            {
                ManualShield = true,
                TerminalApps = new AppList(new[] { "cmd" }),
                ProtectedApps = new AppList(new[] { "KeePass" }),
                PasswordStyleOnlyApps = new AppList(new[] { "WINWORD" })
            });
        }

        JsonNode saved = JsonNode.Parse(File.ReadAllText(_dataRoot.File("settings.json")))!;
        Assert.True((bool)saved["manualShield"]!);
        Assert.Equal("cmd", (string)saved["terminalApps"]![0]!);
        Assert.Equal("KeePass", (string)saved["protectedApps"]![0]!);
        Assert.Equal("WINWORD", (string)saved["passwordStyleOnlyApps"]![0]!);
        Assert.Equal(1, (int)saved["schemaVersion"]!);
        using SettingsStore reopened = OpenStore();
        Assert.True(reopened.Current.ManualShield);
        Assert.Equal(new[] { "cmd" }, reopened.Current.TerminalApps.Names);
        Assert.Equal(new[] { "KeePass" }, reopened.Current.ProtectedApps.Names);
        Assert.Equal(new[] { "WINWORD" }, reopened.Current.PasswordStyleOnlyApps.Names);
    }

    [Fact]
    public void A_file_without_the_new_keys_gets_the_defaults()
    {
        File.WriteAllText(_dataRoot.File("settings.json"), "{ \"schemaVersion\": 1, \"miniCount\": 5 }");

        using SettingsStore store = OpenStore();

        Assert.False(store.Current.ManualShield);
        Assert.Equal(DefaultApps.Terminals, store.Current.TerminalApps);
        Assert.Equal(DefaultApps.Protected, store.Current.ProtectedApps);
        Assert.Equal(DefaultApps.PasswordStyleOnly, store.Current.PasswordStyleOnlyApps);
    }

    [Theory]
    [InlineData("\"KeePass\"")]
    [InlineData("7")]
    [InlineData("null")]
    [InlineData("{ \"name\": \"KeePass\" }")]
    [InlineData("[1, true, null]")]
    [InlineData("[\"\\uD800\"]")]
    public void A_list_of_the_wrong_type_falls_back_to_the_defaults(string value)
    {
        File.WriteAllText(
            _dataRoot.File("settings.json"),
            "{ \"schemaVersion\": 1, \"manualShield\": \"yes\", \"protectedApps\": " + value + " }");

        using SettingsStore store = OpenStore();

        Assert.False(store.Current.ManualShield);
        Assert.Equal(DefaultApps.Protected, store.Current.ProtectedApps);
    }

    [Fact]
    public void Readable_entries_are_kept_and_normalized()
    {
        File.WriteAllText(
            _dataRoot.File("settings.json"),
            "{ \"schemaVersion\": 1, \"protectedApps\": [\"vault.exe\", 3, \"VAULT\", \"  \"] }");

        using SettingsStore store = OpenStore();

        Assert.Equal(new[] { "vault" }, store.Current.ProtectedApps.Names);
    }

    [Fact]
    public void An_emptied_list_stays_empty()
    {
        using (SettingsStore store = OpenStore())
        {
            store.Update(s => s with { ProtectedApps = new AppList(Array.Empty<string>()) });
        }

        using SettingsStore reopened = OpenStore();
        Assert.Empty(reopened.Current.ProtectedApps.Names);
    }

    [Fact]
    public void Both_default_lists_name_the_apps_the_ticket_asks_for()
    {
        foreach (string terminal in new[] { "WindowsTerminal", "powershell", "pwsh", "cmd", "mintty", "putty" })
        {
            Assert.True(DefaultApps.Terminals.Contains(terminal), terminal);
        }

        foreach (string manager in new[] { "KeePass", "KeePassXC", "1Password", "Bitwarden" })
        {
            Assert.True(DefaultApps.Protected.Contains(manager), manager);
        }
    }

    [Fact]
    public void Apps_are_added_removed_and_restored_through_the_view_model()
    {
        using SettingsStore store = OpenStore();
        using SettingsViewModel model = OpenViewModel(store);
        AppListSetting protectedApps = model.ProtectedApps;
        int announced = 0;
        protectedApps.PropertyChanged += (_, _) => announced++;

        protectedApps.Add("  vault.exe ");
        protectedApps.Add("VAULT");
        protectedApps.Add("   ");
        Assert.Equal(DefaultApps.Protected.Add("vault"), store.Current.ProtectedApps);
        Assert.Equal(1, announced);

        protectedApps.Remove("KeePass");
        Assert.DoesNotContain("KeePass", protectedApps.Names);

        protectedApps.Restore();
        Assert.Equal(DefaultApps.Protected.Names, protectedApps.Names);
        Assert.Equal(DefaultApps.Terminals.Names, model.TerminalApps.Names);

        model.PasswordStyleOnlyApps.Add("Visio2.exe");
        Assert.True(store.Current.PasswordStyleOnlyApps.Contains("visio2"));
        model.PasswordStyleOnlyApps.Restore();
        Assert.Equal(DefaultApps.PasswordStyleOnly, store.Current.PasswordStyleOnlyApps);
    }

    [Fact]
    public void The_window_shows_the_switch_and_the_lists_under_screen_reader_names()
    {
        WithWindow((window, store) =>
        {
            CheckBox shield = SettingsWindowTree.Named<CheckBox>(window, SettingLabels.ManualShield);
            ListBox terminals = SettingsWindowTree.Named<ListBox>(window, SettingLabels.TerminalApps);
            ListBox protectedApps = SettingsWindowTree.Named<ListBox>(window, SettingLabels.ProtectedApps);
            TextBox entry = SettingsWindowTree.Named<TextBox>(window, "Tên tiến trình thêm vào: " + SettingLabels.ProtectedApps);

            shield.IsChecked = true;
            Assert.True(store.Current.ManualShield);
            Assert.Equal(DefaultApps.Terminals.Names, terminals.Items.Cast<string>());

            entry.Text = "vault.exe";
            Click(SettingsWindowTree.Named<Button>(window, "Thêm vào " + SettingLabels.ProtectedApps));
            StaThread.Pump();
            Assert.Contains("vault", protectedApps.Items.Cast<string>());
            Assert.Empty(entry.Text);

            protectedApps.SelectedItem = "vault";
            Click(SettingsWindowTree.Named<Button>(window, "Bỏ khỏi " + SettingLabels.ProtectedApps));
            StaThread.Pump();
            Assert.DoesNotContain("vault", store.Current.ProtectedApps.Names);

            store.Update(s => s with { ProtectedApps = new AppList(Array.Empty<string>()) });
            StaThread.Pump();
            Assert.Empty(protectedApps.Items);
            Click(SettingsWindowTree.Named<Button>(window, "Khôi phục mặc định: " + SettingLabels.ProtectedApps));
            Assert.Equal(DefaultApps.Protected, store.Current.ProtectedApps);
        });
    }

    [Fact]
    public void The_Office_and_graphics_list_follows_the_two_other_lists()
    {
        WithWindow((window, _) =>
        {
            string[] lists = SettingsWindowTree.Descendants(window)
                .OfType<ListBox>()
                .Select(System.Windows.Automation.AutomationProperties.GetName)
                .ToArray();

            Assert.Equal(
                new[] { SettingLabels.ProtectedApps, SettingLabels.TerminalApps, SettingLabels.PasswordStyleOnlyApps },
                lists);
        });
    }

    [Fact]
    public void The_window_says_what_the_shield_cannot_recognize_and_promises_no_guarantee()
    {
        WithWindow((window, _) =>
        {
            string text = string.Join(
                " ", SettingsWindowTree.Descendants(window).OfType<TextBlock>().Select(block => block.Text));

            Assert.Contains("VS Code", text);
            Assert.Contains("trình duyệt", text);
            Assert.Contains("sudo", text);
            Assert.Contains("ssh", text);
            Assert.Contains("quyền quản trị", text);
            Assert.Contains("không bảo đảm", text);
        });
    }

    [Fact]
    public void Password_detection_caveat_expander_is_collapsed_by_default()
    {
        WithWindow((window, _) =>
        {
            Expander caveat = SettingsWindowTree.Named<Expander>(window, SettingLabels.PasswordNoteTitle);

            Assert.False(caveat.IsExpanded);
        });
    }

    [Fact]
    public void Process_list_expanders_are_collapsed_by_default_and_update_count_badges_live()
    {
        WithWindow((window, store) =>
        {
            Expander protectedCard = SettingsWindowTree.Named<Expander>(window, SettingLabels.ProtectedApps);
            Expander terminalCard = SettingsWindowTree.Named<Expander>(window, SettingLabels.TerminalApps);
            Expander officeCard = SettingsWindowTree.Named<Expander>(window, SettingLabels.PasswordStyleOnlyApps);

            Assert.False(protectedCard.IsExpanded);
            Assert.False(terminalCard.IsExpanded);
            Assert.False(officeCard.IsExpanded);

            TextBlock protectedBadge = SettingsWindowTree.Named<TextBlock>(
                protectedCard, $"Số lượng: {SettingLabels.ProtectedApps}");
            TextBlock terminalBadge = SettingsWindowTree.Named<TextBlock>(
                terminalCard, $"Số lượng: {SettingLabels.TerminalApps}");
            TextBlock officeBadge = SettingsWindowTree.Named<TextBlock>(
                officeCard, $"Số lượng: {SettingLabels.PasswordStyleOnlyApps}");

            int initialProtected = DefaultApps.Protected.Names.Count;
            Assert.Equal(SettingLabels.AppCount(initialProtected), protectedBadge.Text);
            Assert.Equal(SettingLabels.AppCount(DefaultApps.Terminals.Names.Count), terminalBadge.Text);
            Assert.Equal(SettingLabels.AppCount(DefaultApps.PasswordStyleOnly.Names.Count), officeBadge.Text);

            TextBox entry = SettingsWindowTree.Named<TextBox>(
                protectedCard, "Tên tiến trình thêm vào: " + SettingLabels.ProtectedApps);
            entry.Text = "vault.exe";
            Click(SettingsWindowTree.Named<Button>(protectedCard, "Thêm vào " + SettingLabels.ProtectedApps));
            StaThread.Pump();
            Assert.Equal(SettingLabels.AppCount(initialProtected + 1), protectedBadge.Text);

            ListBox list = SettingsWindowTree.Named<ListBox>(protectedCard, SettingLabels.ProtectedApps);
            list.SelectedItem = "vault";
            Click(SettingsWindowTree.Named<Button>(protectedCard, "Bỏ khỏi " + SettingLabels.ProtectedApps));
            StaThread.Pump();
            Assert.Equal(SettingLabels.AppCount(initialProtected), protectedBadge.Text);

            store.Update(s => s with { ProtectedApps = new AppList(Array.Empty<string>()) });
            StaThread.Pump();
            Assert.Equal(SettingLabels.AppCount(0), protectedBadge.Text);

            Click(SettingsWindowTree.Named<Button>(
                protectedCard, "Khôi phục mặc định: " + SettingLabels.ProtectedApps));
            StaThread.Pump();
            Assert.Equal(SettingLabels.AppCount(initialProtected), protectedBadge.Text);
        });
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, new ManualDebounceScheduler());

    private static SettingsViewModel OpenViewModel(SettingsStore store)
    {
        return new SettingsViewModel(
            store,
            () => PetSkin.BuiltInSkins,
            () => PetSkin.BuiltInSkins[0],
            new FakeProcessStarter(),
            () => { });
    }

    private void WithWindow(Action<SettingsWindow, SettingsStore> assert)
    {
        StaThread.Run(() =>
        {
            using SettingsStore store = OpenStore();
            using SettingsViewModel model = OpenViewModel(store);
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            assert(window, store);
        });
    }

    private static void Click(Button button)
        => button.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
}
