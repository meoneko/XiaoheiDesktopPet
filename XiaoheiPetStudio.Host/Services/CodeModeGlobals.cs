using System;
using System.Collections.Generic;
using System.Threading;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Root globals object exposed to Roslyn Code Mode scripts (<c>Studio</c>, <c>Metrics</c>,
/// <c>Optimizer</c>, <c>Preview</c>, <c>CancellationToken</c>, and <c>Log</c>).
/// </summary>
public sealed class CodeModeGlobals
{
    private readonly List<string> _logs;

    public CodeModeGlobals(
        StudioCodeHandle studio,
        MetricsCodeHandle metrics,
        OptimizerCodeHandle optimizer,
        PreviewCodeHandle preview,
        CancellationToken cancellationToken,
        List<string> logs)
    {
        Studio = studio ?? throw new ArgumentNullException(nameof(studio));
        Metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
        Optimizer = optimizer ?? throw new ArgumentNullException(nameof(optimizer));
        Preview = preview ?? throw new ArgumentNullException(nameof(preview));
        CancellationToken = cancellationToken;
        _logs = logs ?? throw new ArgumentNullException(nameof(logs));
    }

    public StudioCodeHandle Studio { get; }
    public MetricsCodeHandle Metrics { get; }
    public OptimizerCodeHandle Optimizer { get; }
    public PreviewCodeHandle Preview { get; }
    public CancellationToken CancellationToken { get; }

    public void Log(object? message)
    {
        _logs.Add(message?.ToString() ?? string.Empty);
    }
}
