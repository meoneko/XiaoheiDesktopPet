using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiPetStudio.Host.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Model Context Protocol (MCP) JSON-RPC 2.0 stdio server exposing <c>project</c>, <c>preview</c>,
/// and <c>export</c> tools backed by warm <see cref="StudioHostDispatcher"/> memory.
/// </summary>
public sealed class McpStdioServer
{
    private const string ProtocolVersion = "2024-11-05";
    private const int JsonRpcParseError = -32700;
    private const int JsonRpcInvalidRequest = -32600;
    private const int JsonRpcMethodNotFound = -32601;
    private const int JsonRpcInvalidParams = -32602;
    private const int JsonRpcInternalError = -32603;

    // MCP speaks UTF-8, while the console of Windows uses the code page of the system.
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly StudioHostDispatcher _dispatcher;
    private readonly TextReader _input;
    private readonly TextWriter _output;

    public McpStdioServer(
        StudioHostDispatcher dispatcher,
        TextReader? input = null,
        TextWriter? output = null)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _input = input ?? new StreamReader(Console.OpenStandardInput(), Utf8WithoutBom);
        _output = output ?? new StreamWriter(Console.OpenStandardOutput(), Utf8WithoutBom);
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            string? line = await _input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string? responseJson = ProcessMessage(line, cancellationToken);
            if (responseJson is not null)
            {
                await _output.WriteLineAsync(responseJson.AsMemory(), cancellationToken).ConfigureAwait(false);
                await _output.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public string? ProcessMessage(string jsonLine, CancellationToken cancellationToken = default)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(jsonLine);
        }
        catch (JsonException ex)
        {
            return SerializeError(0, JsonRpcParseError, $"Invalid JSON: {ex.Message}");
        }

        using (doc)
        {
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return SerializeError(0, JsonRpcInvalidRequest, "A message must be a JSON object.");
            }

            bool hasId = root.TryGetProperty("id", out JsonElement idElement);
            string method = root.TryGetProperty("method", out JsonElement methodElement)
                && (methodElement.ValueKind == JsonValueKind.String)
                ? methodElement.GetString() ?? string.Empty
                : string.Empty;

            if (!hasId || method.StartsWith("notifications/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            object idValue = ExtractId(idElement);

            try
            {
                return method switch
                {
                    "initialize" => SerializeResult(idValue, BuildInitializeResult()),
                    "ping" => SerializeResult(idValue, new { }),
                    "tools/list" => SerializeResult(idValue, new { tools = BuildToolDefinitions() }),
                    "tools/call" => HandleToolsCall(idValue, root, cancellationToken),
                    _ => SerializeError(idValue, JsonRpcMethodNotFound, $"Method not found: {method}")
                };
            }
            catch (Exception ex)
            {
                return SerializeError(idValue, JsonRpcInternalError, ex.Message);
            }
        }
    }

    private string HandleToolsCall(object idValue, JsonElement root, CancellationToken cancellationToken)
    {
        if (!root.TryGetProperty("params", out JsonElement paramsEl) || (paramsEl.ValueKind != JsonValueKind.Object))
        {
            return SerializeError(idValue, JsonRpcInvalidParams, "Missing 'params' object.");
        }

        string toolName = paramsEl.TryGetProperty("name", out JsonElement nameEl)
            ? nameEl.GetString() ?? string.Empty
            : string.Empty;

        JsonElement? arguments = paramsEl.TryGetProperty("arguments", out JsonElement argsEl)
            ? argsEl.Clone()
            : null;

        HostCommandResponse response = _dispatcher.Execute(new HostCommandRequest
        {
            Command = toolName,
            Arguments = arguments
        }, cancellationToken);

        string textBody = response.Payload.HasValue
            ? JsonSerializer.Serialize(response.Payload.Value, StudioHostDispatcher.JsonOptions)
            : JsonSerializer.Serialize(
                new { error = response.Error ?? "Command failed." },
                StudioHostDispatcher.JsonOptions);

        var content = new List<object>
        {
            new { type = "text", text = textBody }
        };

        if (response.Success
            && !string.IsNullOrWhiteSpace(response.InlineImagePath)
            && File.Exists(response.InlineImagePath))
        {
            byte[] pngBytes = File.ReadAllBytes(response.InlineImagePath);
            content.Add(new
            {
                type = "image",
                data = Convert.ToBase64String(pngBytes),
                mimeType = "image/png"
            });
        }

        return SerializeResult(idValue, new
        {
            content,
            isError = !response.Success
        });
    }

    private static object BuildInitializeResult()
    {
        return new
        {
            protocolVersion = ProtocolVersion,
            capabilities = new
            {
                tools = new { listChanged = false }
            },
            serverInfo = new
            {
                name = "xiaohei-pet-studio-host",
                version = "1.0.0"
            }
        };
    }

    private static object[] BuildToolDefinitions()
    {
        return new object[]
        {
            new
            {
                name = "project",
                description = "Create, open, inspect, import artwork into, save, or close a Studio Project workspace.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        action = new
                        {
                            type = "string",
                            description = "create | open | status | import-raw | import-walk | "
                                + "import-part | save | close | list-runs"
                        },
                        projectPath = new { type = "string", description = "Path to the Studio Project directory." },
                        characterId = new { type = "string" },
                        displayName = new { type = "string" },
                        badgeColorHex = new { type = "string" },
                        rawImagePath = new { type = "string" },
                        imagePath = new { type = "string" },
                        part = new { type = "string", description = "CharacterPartKind for import-part." },
                        requiresBackgroundRemoval = new { type = "boolean" },
                        reload = new { type = "boolean" }
                    },
                    required = new[] { "action", "projectPath" }
                }
            },
            new
            {
                name = "cleanup_split",
                description = "Tune background cleanup, split boundaries, joint overlap/feather ratios, "
                    + "and inspect seamGap/haloPixelCount diagnostics.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        projectPath = new { type = "string" },
                        backgroundColorTolerance = new { type = "integer" },
                        antiHaloPasses = new { type = "integer" },
                        antiHaloColorTolerance = new { type = "integer" },
                        alphaCutoff = new { type = "integer" },
                        skipBackgroundRemoval = new { type = "boolean" },
                        cropToContentBounds = new { type = "boolean" },
                        earBottomY = new { type = "number" },
                        headBottomY = new { type = "number" },
                        leftEarRightX = new { type = "number" },
                        rightEarLeftX = new { type = "number" },
                        tailSplitX = new { type = "number" },
                        jointOverlapRatio = new { type = "number" },
                        jointFeatherRatio = new { type = "number" },
                        enableAutoSplit = new { type = "boolean" },
                        autoEstimate = new { type = "boolean" },
                        includeImage = new { type = "boolean" }
                    },
                    required = new[] { "projectPath" }
                }
            },
            new
            {
                name = "rig",
                description = "Update articulated pivots, main/mini eye sockets, eye palette, "
                    + "sclera fill, and special poses, returning diagnostics.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        projectPath = new { type = "string" },
                        mainCenterX = new { type = "number" },
                        neckPivotX = new { type = "number" },
                        neckPivotY = new { type = "number" },
                        tailPivotX = new { type = "number" },
                        tailPivotY = new { type = "number" },
                        earLeftPivotX = new { type = "number" },
                        earLeftPivotY = new { type = "number" },
                        earRightPivotX = new { type = "number" },
                        earRightPivotY = new { type = "number" },
                        mainLeftEyeX = new { type = "number" },
                        mainLeftEyeY = new { type = "number" },
                        mainRightEyeX = new { type = "number" },
                        mainRightEyeY = new { type = "number" },
                        mainEyeRx = new { type = "number" },
                        mainEyeRy = new { type = "number" },
                        miniCenterX = new { type = "number" },
                        miniLeftEyeX = new { type = "number" },
                        miniLeftEyeY = new { type = "number" },
                        miniRightEyeX = new { type = "number" },
                        miniRightEyeY = new { type = "number" },
                        miniEyeRx = new { type = "number" },
                        miniEyeRy = new { type = "number" },
                        eyelidColorHex = new { type = "string" },
                        irisColorHex = new { type = "string" },
                        pupilColorHex = new { type = "string" },
                        blushColorHex = new { type = "string" },
                        fillEyeSocketsSclera = new { type = "boolean" },
                        scleraColorHex = new { type = "string" },
                        mainSleepImagePath = new { type = "string" },
                        mainFlyImagePath = new { type = "string" },
                        miniBaseImagePath = new { type = "string" },
                        miniSleepImagePath = new { type = "string" },
                        miniFlyImagePath = new { type = "string" },
                        miniHappyImagePath = new { type = "string" },
                        requiresBackgroundRemoval = new { type = "boolean" },
                        includeImage = new { type = "boolean" }
                    },
                    required = new[] { "projectPath" }
                }
            },
            new
            {
                name = "walk_bake",
                description = "Bake a Walk Cycle via C2 mesh deformation (mode='mesh') or 3-step pre-normalized "
                    + "Grid Sheet in-between synthesis (mode='grid'), returning smoothness/pair diagnostics "
                    + "and a Diagnostic Overlay.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        projectPath = new { type = "string" },
                        mode = new { type = "string", description = "mesh | grid" },
                        frames = new { type = "integer" },
                        sourceFrames = new { type = "integer" },
                        targetFrames = new { type = "integer" },
                        fps = new { type = "integer" },
                        width = new { type = "integer" },
                        height = new { type = "integer" },
                        interpolator = new { type = "string", description = "LandmarkMeshWarp | FlowMeshWarp" },
                        autoFallbackToSource = new { type = "boolean" },
                        maxGhostingScore = new { type = "number" },
                        maxEdgeSharpnessDrop = new { type = "number" },
                        maxOcclusionRatio = new { type = "number" },
                        landmarks = new
                        {
                            type = "array",
                            description = "Optional per-keyframe normalized landmarks for Grid Sheet synthesis "
                                + "(head, tail, frontLeftLeg, frontRightLeg, backLeftLeg, backRightLeg, anchor)."
                        },
                        dutyFactor = new { type = "number" },
                        frontLeftPhaseOffset = new { type = "number" },
                        backRightPhaseOffset = new { type = "number" },
                        frontRightPhaseOffset = new { type = "number" },
                        backLeftPhaseOffset = new { type = "number" },
                        legStrideAmplitudeX = new { type = "number" },
                        legLiftAmplitudeY = new { type = "number" },
                        headBobAmplitudeX = new { type = "number" },
                        headBobAmplitudeY = new { type = "number" },
                        tailSwayAmplitudeX = new { type = "number" },
                        tailSwayAmplitudeY = new { type = "number" },
                        legInfluenceSigma = new { type = "number" },
                        tailInfluenceSigma = new { type = "number" },
                        headInfluenceSigma = new { type = "number" },
                        gridColumns = new { type = "integer" },
                        gridRows = new { type = "integer" },
                        anchorX = new { type = "number" },
                        anchorY = new { type = "number" },
                        headX = new { type = "number" },
                        headY = new { type = "number" },
                        tailX = new { type = "number" },
                        tailY = new { type = "number" },
                        frontLeftLegX = new { type = "number" },
                        frontLeftLegY = new { type = "number" },
                        frontRightLegX = new { type = "number" },
                        frontRightLegY = new { type = "number" },
                        backLeftLegX = new { type = "number" },
                        backLeftLegY = new { type = "number" },
                        backRightLegX = new { type = "number" },
                        backRightLegY = new { type = "number" },
                        requiresBackgroundRemoval = new { type = "boolean" },
                        eyeTrackingInWalk = new { type = "boolean" },
                        walkLeftEyeX = new { type = "number" },
                        walkLeftEyeY = new { type = "number" },
                        walkRightEyeX = new { type = "number" },
                        walkRightEyeY = new { type = "number" },
                        walkEyeRx = new { type = "number" },
                        walkEyeRy = new { type = "number" },
                        includeImage = new { type = "boolean" }
                    },
                    required = new[] { "projectPath" }
                }
            },
            new
            {
                name = "walk_optimize",
                description = "Run deterministic seeded pure-C# LHS + CMA-ES two-tier optimization over Gait Profile "
                    + "space using a style-weighted Optimization Objective and Fidelity Penalty, generating "
                    + "a comparative top-K Run Artifact.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        projectPath = new { type = "string" },
                        style = new { type = "string", description = "balanced | grounded | ghibli" },
                        seed = new { type = "integer" },
                        lhsSamples = new { type = "integer" },
                        generations = new { type = "integer" },
                        populationSize = new { type = "integer" },
                        topK = new { type = "integer" },
                        persist = new { type = "boolean" },
                        includeImage = new { type = "boolean" },
                        label = new { type = "string" },
                        frames = new { type = "integer" },
                        fps = new { type = "integer" },
                        width = new { type = "integer" },
                        height = new { type = "integer" },
                        footSlideWeight = new { type = "number" },
                        jerkWeight = new { type = "number" },
                        ldljWeight = new { type = "number" },
                        contactKinkWeight = new { type = "number" },
                        bodyAnchorJitterWeight = new { type = "number" },
                        baselineJitterWeight = new { type = "number" },
                        loopSeamWeight = new { type = "number" },
                        flickerScoreWeight = new { type = "number" },
                        maskIoUPenaltyWeight = new { type = "number" },
                        fidelityPenaltyWeight = new { type = "number" },
                        minimumMotionRatio = new { type = "number" }
                    },
                    required = new[] { "projectPath" }
                }
            },
            new
            {
                name = "preview",
                description = "Render a Run Artifact (Dark + Light Contact Sheet, GIF, metrics JSON) for any state.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        projectPath = new { type = "string" },
                        state = new { type = "string", description = "Idle | Walk | Happy | Sleep | Fly | MiniCompanion" },
                        frames = new { type = "integer" },
                        fps = new { type = "integer" },
                        width = new { type = "integer" },
                        height = new { type = "integer" },
                        label = new { type = "string" },
                        pin = new { type = "boolean" },
                        includeImage = new { type = "boolean", description = "Opt-in to attach the Contact Sheet PNG inline." }
                    },
                    required = new[] { "projectPath" }
                }
            },
            new
            {
                name = "export",
                description = "Atomically export a Character Pack (PNG assets, rig.json, anim.json) from a Studio Project.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        projectPath = new { type = "string" },
                        outputRoot = new
                        {
                            type = "string",
                            description = "Target runtime characters root directory (e.g. Assets/Characters)."
                        },
                        characterId = new { type = "string" },
                        displayName = new { type = "string" },
                        badgeColorHex = new { type = "string" }
                    },
                    required = new[] { "projectPath", "outputRoot" }
                }
            },
            new
            {
                name = "execute_code",
                description = "Execute a C# script via Roslyn Code Mode against warm in-memory handles "
                    + "(Studio, Metrics, Optimizer, Preview) with fresh per-call local scope, blocked direct "
                    + "System.IO/Process access, and configurable timeout.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        code = new
                        {
                            type = "string",
                            description = "C# script body to execute."
                        },
                        timeoutSeconds = new
                        {
                            type = "integer",
                            description = "Execution timeout in seconds (default 60, max 300)."
                        }
                    },
                    required = new[] { "code" }
                }
            }
        };
    }

    private static object ExtractId(JsonElement idElement)
    {
        return idElement.ValueKind switch
        {
            JsonValueKind.Number when idElement.TryGetInt64(out long longVal) => longVal,
            JsonValueKind.String => idElement.GetString() ?? string.Empty,
            _ => idElement.ToString()
        };
    }

    private static string SerializeResult(object id, object result)
    {
        return JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id,
            result
        }, StudioHostDispatcher.JsonOptions);
    }

    private static string SerializeError(object id, int code, string message)
    {
        return JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id,
            error = new { code, message }
        }, StudioHostDispatcher.JsonOptions);
    }
}
