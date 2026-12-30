using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Executes Roslyn <c>CSharpScript</c> snippets in a fresh per-call local variable scope
/// against warm in-memory Studio Host handles (<c>Studio</c>, <c>Metrics</c>, <c>Optimizer</c>,
/// <c>Preview</c>) with local trust guardrails and configurable cancellation timeouts.
/// </summary>
public sealed class RoslynCodeModeService
{
    public const int DefaultTimeoutSeconds = 60;
    public const int MinTimeoutSeconds = 1;
    public const int MaxTimeoutSeconds = 300;

    private readonly ScriptOptions _scriptOptions;

    public RoslynCodeModeService()
    {
        _scriptOptions = BuildScriptOptions();
    }

    public CodeModeExecutionResult Execute(
        StudioHostDispatcher dispatcher,
        string code,
        int timeoutSeconds = DefaultTimeoutSeconds,
        CancellationToken hostCancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);

        if (string.IsNullOrWhiteSpace(code))
        {
            return new CodeModeExecutionResult
            {
                Status = CodeModeExecutionResult.StatusValidationError,
                TimeoutSeconds = DefaultTimeoutSeconds,
                WarmProjects = dispatcher.WarmSessionCount,
                WarmBakes = dispatcher.WarmBakeCount,
                Error = "Script 'code' cannot be empty."
            };
        }

        int effectiveTimeout = Math.Clamp(timeoutSeconds, MinTimeoutSeconds, MaxTimeoutSeconds);
        var stopwatch = Stopwatch.StartNew();

        // The line end closes a comment on the last line, where the loop guard may add a brace.
        Script<object> script = CSharpScript.Create<object>(code + "\n", _scriptOptions, typeof(CodeModeGlobals));
        Compilation compilation = script.GetCompilation();

        IReadOnlyList<string> violations = CodeModeGuardrailValidator.Validate(compilation);
        if (violations.Count > 0)
        {
            stopwatch.Stop();
            return new CodeModeExecutionResult
            {
                Status = CodeModeExecutionResult.StatusGuardrailError,
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                TimeoutSeconds = effectiveTimeout,
                WarmProjects = dispatcher.WarmSessionCount,
                WarmBakes = dispatcher.WarmBakeCount,
                Error = violations[0],
                Violations = violations
            };
        }

        ImmutableArray<Diagnostic> diagnostics = compilation.GetDiagnostics();
        List<CodeModeCompileDiagnostic> errors = diagnostics
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(ToCompileDiagnostic)
            .ToList();

        if (errors.Count > 0)
        {
            stopwatch.Stop();
            return new CodeModeExecutionResult
            {
                Status = CodeModeExecutionResult.StatusCompileError,
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                TimeoutSeconds = effectiveTimeout,
                WarmProjects = dispatcher.WarmSessionCount,
                WarmBakes = dispatcher.WarmBakeCount,
                Error = errors[0].Message,
                Diagnostics = errors
            };
        }

        var logs = new List<string>();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(hostCancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(effectiveTimeout));

        var globals = new CodeModeGlobals(
            new StudioCodeHandle(dispatcher, timeoutCts.Token),
            new MetricsCodeHandle(dispatcher, timeoutCts.Token),
            new OptimizerCodeHandle(dispatcher, timeoutCts.Token),
            new PreviewCodeHandle(dispatcher, timeoutCts.Token),
            timeoutCts.Token,
            logs);

        using var capturedOut = new StringWriter();
        using IDisposable consoleCapture = ScopedConsoleOutRouter.BeginCapture(capturedOut);

        CodeModeDeadline.Set(timeoutCts.Token);
        try
        {
            string guardedCode = CodeModeLoopGuard.Apply(compilation.SyntaxTrees.Single().GetRoot(CancellationToken.None));
            Script<object> guarded = CSharpScript.Create<object>(guardedCode, _scriptOptions, typeof(CodeModeGlobals));
            ScriptState<object> state = guarded.RunAsync(globals, timeoutCts.Token).GetAwaiter().GetResult();
            stopwatch.Stop();
            AppendCapturedStdout(capturedOut, logs);

            return new CodeModeExecutionResult
            {
                Status = CodeModeExecutionResult.StatusOk,
                ReturnValue = SanitizeReturnValue(state.ReturnValue),
                Logs = logs,
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                TimeoutSeconds = effectiveTimeout,
                TimedOut = false,
                WarmProjects = dispatcher.WarmSessionCount,
                WarmBakes = dispatcher.WarmBakeCount
            };
        }
        catch (OperationCanceledException)
            when (timeoutCts.IsCancellationRequested && !hostCancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();
            AppendCapturedStdout(capturedOut, logs);
            return new CodeModeExecutionResult
            {
                Status = CodeModeExecutionResult.StatusTimeout,
                Logs = logs,
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                TimeoutSeconds = effectiveTimeout,
                TimedOut = true,
                WarmProjects = dispatcher.WarmSessionCount,
                WarmBakes = dispatcher.WarmBakeCount,
                Error = $"Script execution exceeded timeout of {effectiveTimeout}s and was cancelled."
            };
        }
        catch (CompilationErrorException ex)
        {
            stopwatch.Stop();
            AppendCapturedStdout(capturedOut, logs);
            return new CodeModeExecutionResult
            {
                Status = CodeModeExecutionResult.StatusCompileError,
                Logs = logs,
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                TimeoutSeconds = effectiveTimeout,
                WarmProjects = dispatcher.WarmSessionCount,
                WarmBakes = dispatcher.WarmBakeCount,
                Error = ex.Message,
                Diagnostics = ex.Diagnostics.Select(ToCompileDiagnostic).ToList()
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            AppendCapturedStdout(capturedOut, logs);
            return new CodeModeExecutionResult
            {
                Status = CodeModeExecutionResult.StatusRuntimeError,
                Logs = logs,
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                TimeoutSeconds = effectiveTimeout,
                WarmProjects = dispatcher.WarmSessionCount,
                WarmBakes = dispatcher.WarmBakeCount,
                Error = ex.Message,
                ExceptionType = ex.GetType().FullName
            };
        }
        finally
        {
            CodeModeDeadline.Set(CancellationToken.None);
        }
    }

    private static ScriptOptions BuildScriptOptions()
    {
        var references = new List<Assembly>
        {
            typeof(object).Assembly,
            Assembly.Load("System.Runtime"),
            Assembly.Load("System.Collections"),
            typeof(Console).Assembly,
            typeof(Enumerable).Assembly,
            typeof(JsonSerializer).Assembly,
            typeof(CancellationToken).Assembly,
            typeof(Task).Assembly,
            typeof(SKBitmap).Assembly,
            typeof(StudioWorkspaceService).Assembly,
            typeof(WalkSheetConfig).Assembly,
            typeof(CodeModeGlobals).Assembly
        };

        return ScriptOptions.Default
            .WithReferences(references.Distinct())
            .WithImports(
                "System",
                "System.Collections.Generic",
                "System.Linq",
                "System.Threading",
                "System.Threading.Tasks",
                "XiaoheiPetStudio.Models",
                "XiaoheiPetStudio.Services",
                "XiaoheiPetStudio.Host.Models",
                "XiaoheiPetStudio.Host.Services",
                "XiaoheiDesktopPet.Contracts");
    }

    private static CodeModeCompileDiagnostic ToCompileDiagnostic(Diagnostic diagnostic)
    {
        FileLinePositionSpan span = diagnostic.Location.GetLineSpan();
        return new CodeModeCompileDiagnostic
        {
            Id = diagnostic.Id,
            Severity = diagnostic.Severity.ToString(),
            Message = diagnostic.GetMessage(),
            Line = span.StartLinePosition.Line + 1,
            Column = span.StartLinePosition.Character + 1
        };
    }

    private static void AppendCapturedStdout(StringWriter capturedOut, List<string> logs)
    {
        string text = capturedOut.ToString();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        string[] lines = text.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        foreach (string line in lines)
        {
            logs.Add(line);
        }
    }

    private static object? SanitizeReturnValue(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is SKBitmap bitmap)
        {
            return new { type = "SKBitmap", width = bitmap.Width, height = bitmap.Height };
        }

        try
        {
            return JsonSerializer.SerializeToElement(value, StudioHostDispatcher.JsonOptions);
        }
        catch
        {
            return value.ToString();
        }
    }
}
