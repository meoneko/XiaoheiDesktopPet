using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;
using XiaoheiPetStudio.Host.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Parses CLI arguments for <see cref="XiaoheiPetStudio.Host"/> into dual-mode execution options
/// and 1-to-1 command requests matching MCP tool schemas.
/// </summary>
public static class CliCommandParser
{
    public static CliParseResult Parse(string[] args)
    {
        if ((args is null) || (args.Length == 0))
        {
            return new CliParseResult { Mode = HostExecutionMode.Help };
        }

        bool noDaemon = false;
        string pipeName = CliParseResult.DefaultPipeName;
        int idleSeconds = CliParseResult.DefaultIdleSeconds;
        bool isMcp = false;
        bool isDaemon = false;
        bool isHelp = false;

        var positional = new List<string>();
        var properties = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < args.Length; i++)
        {
            string token = args[i];
            switch (token.ToLowerInvariant())
            {
                case "--help":
                case "-h":
                    isHelp = true;
                    break;
                case "mcp":
                case "--mcp":
                    isMcp = true;
                    break;
                case "--daemon":
                    isDaemon = true;
                    break;
                case "--no-daemon":
                    noDaemon = true;
                    break;
                case "--pipe":
                    if (!TryReadValue(args, ref i, out string? pipeVal))
                    {
                        return Error("Missing value for --pipe.");
                    }

                    pipeName = pipeVal;
                    break;
                case "--idle-seconds":
                    if (!TryReadValue(args, ref i, out string? idleVal)
                        || !int.TryParse(idleVal, out int parsedIdle)
                        || (parsedIdle <= 0))
                    {
                        return Error("Invalid positive integer for --idle-seconds.");
                    }

                    idleSeconds = parsedIdle;
                    break;
                case "--project":
                    if (!TryReadValue(args, ref i, out string? projVal))
                    {
                        return Error("Missing value for --project.");
                    }

                    properties["projectPath"] = projVal;
                    break;
                case "--action":
                    if (!TryReadValue(args, ref i, out string? actVal))
                    {
                        return Error("Missing value for --action.");
                    }

                    properties["action"] = actVal;
                    break;
                case "--id":
                case "--character-id":
                    if (!TryReadValue(args, ref i, out string? idVal))
                    {
                        return Error("Missing value for --character-id.");
                    }

                    properties["characterId"] = idVal;
                    break;
                case "--name":
                case "--display-name":
                    if (!TryReadValue(args, ref i, out string? nameVal))
                    {
                        return Error("Missing value for --display-name.");
                    }

                    properties["displayName"] = nameVal;
                    break;
                case "--badge":
                    if (!TryReadValue(args, ref i, out string? badgeVal))
                    {
                        return Error("Missing value for --badge.");
                    }

                    properties["badgeColorHex"] = badgeVal;
                    break;
                case "--raw-image":
                    if (!TryReadValue(args, ref i, out string? rawVal))
                    {
                        return Error("Missing value for --raw-image.");
                    }

                    properties["rawImagePath"] = rawVal;
                    break;
                case "--image":
                    if (!TryReadValue(args, ref i, out string? imgVal))
                    {
                        return Error("Missing value for --image.");
                    }

                    properties["imagePath"] = imgVal;
                    break;
                case "--part":
                    if (!TryReadValue(args, ref i, out string? partVal))
                    {
                        return Error("Missing value for --part.");
                    }

                    properties["part"] = partVal;
                    break;
                case "--skip-bg-removal":
                    properties["requiresBackgroundRemoval"] = false;
                    properties["skipBackgroundRemoval"] = true;
                    break;
                case "--remove-bg":
                    properties["requiresBackgroundRemoval"] = true;
                    properties["skipBackgroundRemoval"] = false;
                    break;
                case "--persist":
                    properties["persist"] = true;
                    break;
                case "--no-persist":
                    properties["persist"] = false;
                    break;
                case "--crop":
                    properties["cropToContentBounds"] = true;
                    break;
                case "--no-crop":
                    properties["cropToContentBounds"] = false;
                    break;
                case "--reload":
                    properties["reload"] = true;
                    break;
                case "--state":
                    if (!TryReadValue(args, ref i, out string? stateVal))
                    {
                        return Error("Missing value for --state.");
                    }

                    properties["state"] = stateVal;
                    break;
                case "--frames":
                    if (!TryReadValue(args, ref i, out string? framesVal) || !int.TryParse(framesVal, out int frames))
                    {
                        return Error("Invalid integer for --frames.");
                    }

                    properties["frames"] = frames;
                    break;
                case "--fps":
                    if (!TryReadValue(args, ref i, out string? fpsVal) || !int.TryParse(fpsVal, out int fps))
                    {
                        return Error("Invalid integer for --fps.");
                    }

                    properties["fps"] = fps;
                    break;
                case "--width":
                    if (!TryReadValue(args, ref i, out string? widthVal) || !int.TryParse(widthVal, out int width))
                    {
                        return Error("Invalid integer for --width.");
                    }

                    properties["width"] = width;
                    break;
                case "--height":
                    if (!TryReadValue(args, ref i, out string? heightVal) || !int.TryParse(heightVal, out int height))
                    {
                        return Error("Invalid integer for --height.");
                    }

                    properties["height"] = height;
                    break;
                case "--label":
                    if (!TryReadValue(args, ref i, out string? labelVal))
                    {
                        return Error("Missing value for --label.");
                    }

                    properties["label"] = labelVal;
                    break;
                case "--pin":
                    properties["pin"] = true;
                    break;
                case "--include-image":
                    properties["includeImage"] = true;
                    break;
                case "--auto-estimate":
                    properties["autoEstimate"] = true;
                    break;
                case "--enable-auto-split":
                    properties["enableAutoSplit"] = true;
                    break;
                case "--disable-auto-split":
                    properties["enableAutoSplit"] = false;
                    break;
                case "--fill-sclera":
                    properties["fillEyeSocketsSclera"] = true;
                    break;
                case "--no-fill-sclera":
                    properties["fillEyeSocketsSclera"] = false;
                    break;
                case "--eye-tracking-in-walk":
                    properties["eyeTrackingInWalk"] = true;
                    break;
                case "--no-eye-tracking-in-walk":
                    properties["eyeTrackingInWalk"] = false;
                    break;
                case "--auto-fallback":
                    properties["autoFallbackToSource"] = true;
                    break;
                case "--no-auto-fallback":
                    properties["autoFallbackToSource"] = false;
                    break;
                case "--code-file":
                    if (!TryReadValue(args, ref i, out string? codeFileVal))
                    {
                        return Error("Missing value for --code-file.");
                    }

                    if (!File.Exists(codeFileVal))
                    {
                        return Error($"Code file not found: '{codeFileVal}'.");
                    }

                    properties["code"] = File.ReadAllText(codeFileVal);
                    break;
                case "--landmarks-json":
                    if (!TryReadValue(args, ref i, out string? landmarksJson))
                    {
                        return Error("Missing value for --landmarks-json.");
                    }

                    if (!TryParseJsonArray(landmarksJson, out JsonElement landmarksArray, out string? landmarksError))
                    {
                        return Error($"Invalid JSON for --landmarks-json: {landmarksError}");
                    }

                    properties["landmarks"] = landmarksArray;
                    break;
                case "--args-json":
                    if (!TryReadValue(args, ref i, out string? jsonVal))
                    {
                        return Error("Missing value for --args-json.");
                    }

                    if (!TryMergeJsonArgs(jsonVal, properties, out string? jsonError))
                    {
                        return Error($"Invalid JSON for --args-json: {jsonError}");
                    }

                    break;
                case "--output":
                case "--output-root":
                    if (!TryReadValue(args, ref i, out string? outVal))
                    {
                        return Error("Missing value for --output-root.");
                    }

                    properties["outputRoot"] = outVal;
                    break;
                default:
                    if (CliFlagMaps.DoubleFlags.TryGetValue(token, out string? dblProp))
                    {
                        if (!TryReadValue(args, ref i, out string? dblVal)
                            || !double.TryParse(dblVal, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                        {
                            return Error($"Invalid number for {token}.");
                        }

                        properties[dblProp] = d;
                        break;
                    }

                    if (CliFlagMaps.IntFlags.TryGetValue(token, out string? intProp))
                    {
                        if (!TryReadValue(args, ref i, out string? intVal) || !int.TryParse(intVal, out int n))
                        {
                            return Error($"Invalid integer for {token}.");
                        }

                        properties[intProp] = n;
                        break;
                    }

                    if (CliFlagMaps.StringFlags.TryGetValue(token, out string? strProp))
                    {
                        if (!TryReadValue(args, ref i, out string? strVal))
                        {
                            return Error($"Missing value for {token}.");
                        }

                        properties[strProp] = strVal;
                        break;
                    }

                    if (token.StartsWith("--", StringComparison.Ordinal))
                    {
                        return Error($"Unknown flag '{token}'.");
                    }

                    positional.Add(token);
                    break;
            }
        }

        if (isHelp)
        {
            return new CliParseResult { Mode = HostExecutionMode.Help };
        }

        if (isMcp)
        {
            return new CliParseResult { Mode = HostExecutionMode.Mcp };
        }

        if (isDaemon)
        {
            return new CliParseResult
            {
                Mode = HostExecutionMode.Daemon,
                PipeName = pipeName,
                IdleSeconds = idleSeconds
            };
        }

        if (positional.Count == 0)
        {
            return Error(
                "Missing command (project | cleanup_split | rig | walk_bake | walk_optimize | "
                + "preview | export | execute_code | mcp).");
        }

        string command = positional[0].ToLowerInvariant();
        if ((command == "project") && (positional.Count > 1) && !properties.ContainsKey("action"))
        {
            properties["action"] = positional[1];
        }
        else if ((command is "execute_code" or "execute-code")
            && (positional.Count > 1)
            && !properties.ContainsKey("code"))
        {
            properties["code"] = positional[1];
        }

        JsonElement argsElement = JsonSerializer.SerializeToElement(properties, StudioHostDispatcher.JsonOptions);
        return new CliParseResult
        {
            Mode = HostExecutionMode.Cli,
            NoDaemon = noDaemon,
            PipeName = pipeName,
            IdleSeconds = idleSeconds,
            Request = new HostCommandRequest
            {
                Command = command,
                Arguments = argsElement
            }
        };
    }

    private static bool TryReadValue(string[] args, ref int index, [NotNullWhen(true)] out string? value)
    {
        if ((index + 1) >= args.Length)
        {
            value = null;
            return false;
        }

        index++;
        value = args[index];
        return true;
    }

    private static bool TryMergeJsonArgs(
        string json,
        Dictionary<string, object?> properties,
        out string? error)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "Expected a JSON object.";
                return false;
            }

            foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
            {
                properties[prop.Name] = prop.Value.Clone();
            }

            error = null;
            return true;
        }
        catch (JsonException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool TryParseJsonArray(
        string json,
        out JsonElement arrayElement,
        out string? error)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                arrayElement = default;
                error = "Expected a JSON array.";
                return false;
            }

            arrayElement = doc.RootElement.Clone();
            error = null;
            return true;
        }
        catch (JsonException ex)
        {
            arrayElement = default;
            error = ex.Message;
            return false;
        }
    }

    private static CliParseResult Error(string message)
    {
        return new CliParseResult
        {
            Mode = HostExecutionMode.Cli,
            Error = message
        };
    }
}
