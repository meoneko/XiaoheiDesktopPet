using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class ConfigFileTests : IDisposable
{
    private readonly TemporaryDirectory _root = new();
    private readonly FakeTimeProvider _time = new();

    private string Target => _root.File("config.json");

    public void Dispose()
    {
        foreach (string file in Directory.GetFiles(_root.Path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        _root.Dispose();
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private ConfigWrite Change(string content, Action? beforeReplace = null, Func<string, string?>? linkTarget = null)
        => new ConfigFile(Target, _time, linkTarget, beforeReplace).Change(_ => Bytes(content));

    private string[] Names(string? folder = null)
        => Directory.GetFiles(folder ?? _root.Path).Select(file => Path.GetFileName(file)).Order().ToArray();

    [Fact]
    public void Each_change_keeps_the_old_content_in_a_backup_of_its_own()
    {
        File.WriteAllText(Target, "one");

        ConfigWrite first = Change("two");
        ConfigWrite second = Change("three");

        Assert.Equal(ConfigOutcome.Changed, second.Outcome);
        Assert.Equal("one", File.ReadAllText(first.BackupPath!));
        Assert.Equal("two", File.ReadAllText(second.BackupPath!));
        Assert.Equal("three", File.ReadAllText(Target));
        Assert.Equal("config.json.20260310-090000.bak", Path.GetFileName(first.BackupPath));
        Assert.Equal("config.json.20260310-090000-2.bak", Path.GetFileName(second.BackupPath));
        Assert.Equal(new[] { second.BackupPath, first.BackupPath }, new ConfigFile(Target, _time).Backups());
    }

    [Fact]
    public void The_same_content_is_not_written_again()
    {
        File.WriteAllText(Target, "one");

        Assert.Equal(ConfigOutcome.Unchanged, Change("one").Outcome);

        Assert.Equal(new[] { "config.json" }, Names());
    }

    [Fact]
    public void A_read_only_file_is_left_alone()
    {
        File.WriteAllText(Target, "one");
        File.SetAttributes(Target, FileAttributes.ReadOnly);

        Assert.Equal(ConfigOutcome.ReadOnly, Change("two").Outcome);

        Assert.Equal("one", File.ReadAllText(Target));
        Assert.Equal(new[] { "config.json" }, Names());
    }

    [Theory]
    [InlineData(FileShare.None)]
    [InlineData(FileShare.Read)]
    [InlineData(FileShare.ReadWrite)]
    public void A_file_another_program_holds_is_left_alone(FileShare share)
    {
        File.WriteAllText(Target, "one");

        using (new FileStream(Target, FileMode.Open, FileAccess.Read, share))
        {
            Assert.Equal(ConfigOutcome.Unavailable, Change("two").Outcome);
        }

        Assert.Equal("one", File.ReadAllText(Target));
        Assert.Equal(new[] { "config.json" }, Names());
    }

    [Fact]
    public void A_file_its_owner_is_writing_can_be_read_without_getting_in_the_way()
    {
        File.WriteAllText(Target, "one");

        using (new FileStream(Target, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
        {
            Assert.Equal(Bytes("one"), new ConfigFile(Target, _time).Read());
        }
    }

    [Fact]
    public void A_folder_that_takes_no_new_file_leaves_the_config_alone()
    {
        File.WriteAllText(Target, "one");
        var folder = new DirectoryInfo(_root.Path);
        var deny = new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
        DirectorySecurity security = folder.GetAccessControl();
        security.AddAccessRule(deny);
        folder.SetAccessControl(security);
        try
        {
            Assert.Equal(ConfigOutcome.Unavailable, Change("two").Outcome);
        }
        finally
        {
            security.RemoveAccessRule(deny);
            folder.SetAccessControl(security);
        }

        Assert.Equal("one", File.ReadAllText(Target));
        Assert.Equal(new[] { "config.json" }, Names());
    }

    [Fact]
    public void A_change_made_while_the_new_content_was_worked_out_wins()
    {
        File.WriteAllText(Target, "one");

        ConfigWrite write = new ConfigFile(Target, _time).Change(_ =>
        {
            File.WriteAllText(Target, "theirs");
            return Bytes("ours");
        });

        Assert.Equal(ConfigOutcome.ChangedMeanwhile, write.Outcome);
        Assert.Equal("theirs", File.ReadAllText(Target));
        Assert.Equal(new[] { "config.json" }, Names());
    }

    [Fact]
    public void A_change_made_just_before_the_swap_is_put_back()
    {
        File.WriteAllText(Target, "one");

        ConfigWrite write = Change("ours", beforeReplace: () => File.WriteAllText(Target, "theirs"));

        Assert.Equal(ConfigOutcome.ChangedMeanwhile, write.Outcome);
        Assert.Equal("theirs", File.ReadAllText(Target));
        Assert.Equal(new[] { "config.json" }, Names());
    }

    [Fact]
    public void A_writer_still_holding_the_old_file_gets_it_back()
    {
        File.WriteAllText(Target, "one");
        FileStream? theirs = null;

        ConfigWrite write = Change("ours", beforeReplace: () =>
        {
            theirs = new FileStream(Target, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            theirs.Write(Bytes("theirs"));
            theirs.Flush();
        });
        theirs!.Dispose();

        Assert.Equal(ConfigOutcome.ChangedMeanwhile, write.Outcome);
        Assert.Equal("theirs", File.ReadAllText(Target));
    }

    [Fact]
    public void The_file_written_beside_is_no_more_open_than_the_original()
    {
        File.WriteAllText(Target, "one");
        KeepToOwner(Target);
        string? beside = null;

        Change("two", beforeReplace: () => beside = Permissions(Directory.GetFiles(_root.Path, "*.tmp").Single()));

        // Protected like the original and with the same rules; Windows flags only the original as inherited.
        Assert.StartsWith("D:P", beside);
        Assert.Equal(Rules(Permissions(Target)), Rules(beside!));
    }

    private static string Rules(string permissions) => permissions[permissions.IndexOf('(')..];

    [Fact]
    public void A_file_that_appeared_meanwhile_is_not_overwritten()
    {
        ConfigWrite write = Change("ours", beforeReplace: () => File.WriteAllText(Target, "theirs"));

        Assert.Equal(ConfigOutcome.ChangedMeanwhile, write.Outcome);
        Assert.Equal("theirs", File.ReadAllText(Target));
        Assert.Equal(new[] { "config.json" }, Names());
    }

    [Fact]
    public void The_file_and_its_backup_keep_the_permissions()
    {
        File.WriteAllText(Target, "one");
        KeepToOwner(Target);
        string expected = Permissions(Target);

        ConfigWrite write = Change("two");

        Assert.Equal(expected, Permissions(Target));
        Assert.Equal(expected, Permissions(write.BackupPath!));
    }

    private static void KeepToOwner(string path)
    {
        var file = new FileInfo(path);
        FileSecurity own = file.GetAccessControl();
        own.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        own.AddAccessRule(new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl, AccessControlType.Allow));
        file.SetAccessControl(own);
    }

    private static string Permissions(string path)
        => new FileInfo(path).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access);

    [Fact]
    public void A_file_with_a_second_hard_link_is_left_alone()
    {
        File.WriteAllText(Target, "one");
        Assert.True(CreateHardLink(_root.File("other name"), Target, IntPtr.Zero));

        Assert.Equal(ConfigOutcome.HardLinked, Change("two").Outcome);

        Assert.Equal("one", File.ReadAllText(_root.File("other name")));
        Assert.Equal(new[] { "config.json", "other name" }, Names());
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool CreateHardLink(string name, string existing, IntPtr attributes);

    [Fact]
    public void A_folder_that_is_a_junction_stays_one()
    {
        string real = _root.File("real");
        string junction = _root.File("junction");
        Directory.CreateDirectory(real);
        File.WriteAllText(Path.Combine(real, "config.json"), "one");
        using (Process mklink = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{real}\"")
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true
        })!)
        {
            mklink.WaitForExit();
        }

        ConfigWrite write = new ConfigFile(Path.Combine(junction, "config.json"), _time).Change(_ => Bytes("two"));

        Assert.Equal(ConfigOutcome.Changed, write.Outcome);
        Assert.True(new DirectoryInfo(junction).Attributes.HasFlag(FileAttributes.ReparsePoint));
        Assert.Equal("two", File.ReadAllText(Path.Combine(real, "config.json")));
        Assert.Equal(2, Names(real).Length);
        Directory.Delete(junction);
    }

    [Fact]
    public void A_link_is_followed_and_the_file_behind_it_is_the_one_changed()
    {
        string folder = _root.File("dotfiles");
        Directory.CreateDirectory(folder);
        string real = Path.Combine(folder, "real.json");
        File.WriteAllText(real, "one");
        File.WriteAllText(Target, "the link itself");

        ConfigWrite write = Change("two", linkTarget: _ => real);

        Assert.Equal("two", File.ReadAllText(real));
        Assert.Equal("the link itself", File.ReadAllText(Target));
        Assert.Equal(folder, Path.GetDirectoryName(write.BackupPath));
    }

    [Fact]
    public void A_link_to_nothing_is_left_alone()
    {
        ConfigWrite write = Change("two", linkTarget: _ => _root.File("gone.json"));

        Assert.Equal(ConfigOutcome.Unavailable, write.Outcome);
        Assert.Empty(Names());
    }

    [SymlinkFact]
    public void A_symbolic_link_stays_a_link()
    {
        string real = _root.File("real.json");
        File.WriteAllText(real, "one");
        File.CreateSymbolicLink(Target, real);

        Assert.Equal(ConfigOutcome.Changed, Change("two").Outcome);

        Assert.Equal(real, new FileInfo(Target).LinkTarget);
        Assert.Equal("two", File.ReadAllText(real));
    }
}
