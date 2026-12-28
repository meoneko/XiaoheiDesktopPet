using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

// A real server on a free loopback port, with the UI thread replaced by a queue.
internal sealed class CompanionHubRig : IDisposable
{
    public TemporaryDirectory DataRoot { get; } = new();
    public ConcurrentQueue<Action> UiQueue { get; } = new();
    public CompanionHub Hub { get; }
    public double Now { get; set; }
    public int Port { get; private set; }

    public string Token => File.ReadAllText(DataRoot.File(CompanionToken.FileName));

    public IReadOnlyList<CompanionSession> Sessions => Hub.Sessions.All;

    public CompanionHubRig()
    {
        Hub = new CompanionHub(DataRoot.Path, UiQueue.Enqueue, () => Now);
    }

    public static CompanionHubRig Started()
    {
        var rig = new CompanionHubRig();
        rig.Start();
        return rig;
    }

    public void Start()
    {
        // Another test or program can take a port between picking and listening.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            Port = CompanionWire.FreePort();
            Hub.Apply(isEnabled: true, Port);
            if (Hub.Status != CompanionServerStatus.PortBusy)
            {
                return;
            }
        }
    }

    public int Send(string json)
    {
        int status = CompanionWire.Send(Port, Token, json);
        RunUiQueue();
        return status;
    }

    public void RunUiQueue()
    {
        while (UiQueue.TryDequeue(out Action? action))
        {
            action();
        }
    }

    public void Dispose()
    {
        Hub.Dispose();
        DataRoot.Dispose();
    }
}
