using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace XiaoheiDesktopPet.Tests;

// The built exe, run from a path with spaces and under a user profile of its own, so that it can never reach a
// pet of whoever runs the tests.
internal sealed class HookRelayProcess : IDisposable
{
    private const int HungMilliseconds = 60_000;

    private readonly TemporaryDirectory _root = new();

    public string Root => _root.Path;
    public string AppDirectory { get; }
    public string PortableData => Path.Combine(AppDirectory, "Data");
    public string Profile => Path.Combine(Root, "user profile");
    public string ProfileData => Path.Combine(Profile, "AppData", "Local", "XiaoheiDesktopPet");

    public HookRelayProcess(string appFolder = "app folder with spaces")
    {
        AppDirectory = Path.Combine(Root, appFolder);
        Directory.CreateDirectory(AppDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(ProfileData)!);
        foreach (string file in Directory.GetFiles(AppContext.BaseDirectory, "XiaoheiDesktopPet.*"))
        {
            string name = Path.GetFileName(file);
            if (!name.StartsWith("XiaoheiDesktopPet.Tests", StringComparison.Ordinal))
            {
                File.Copy(file, Path.Combine(AppDirectory, name));
            }
        }
    }

    public Process Start(params string[] arguments) => Start(Array.Empty<(string, string)>(), arguments);

    public Process StartProgram(string program, params string[] arguments)
        => Start(program, Array.Empty<(string, string)>(), arguments);

    // cmd.exe with its command line exactly as given: the argument list would escape the quotes in it.
    public Process StartShell(string commandLine)
    {
        ProcessStartInfo start = Redirected(Environment.GetEnvironmentVariable("ComSpec")!);
        start.Arguments = commandLine;
        return Process.Start(start)!;
    }

    public Process Start((string Name, string Value)[] environment, params string[] arguments)
        => Start(Path.Combine(AppDirectory, "XiaoheiDesktopPet.exe"), environment, arguments);

    private ProcessStartInfo Redirected(string program)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Root
        };
        start.Environment["USERPROFILE"] = Profile;
        return start;
    }

    private Process Start(string program, (string Name, string Value)[] environment, string[] arguments)
    {
        ProcessStartInfo start = Redirected(program);
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach ((string name, string value) in environment)
        {
            start.Environment[name] = value;
        }

        return Process.Start(start)!;
    }

    // Throws when the relay leaves before it has taken everything, as an agent would see it.
    public static void Feed(Process process, string payload, bool close = true)
    {
        Stream input = process.StandardInput.BaseStream;
        input.Write(Encoding.UTF8.GetBytes(payload));
        input.Flush();
        if (close)
        {
            process.StandardInput.Close();
        }
    }

    public static (int ExitCode, string Printed, TimeSpan Lifetime) Finish(Process process)
    {
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(HungMilliseconds))
        {
            process.Kill();
            throw new TimeoutException("The relay did not exit.");
        }

        return (process.ExitCode, output.Result + error.Result, process.ExitTime - process.StartTime);
    }

    public void Dispose() => _root.Dispose();
}
