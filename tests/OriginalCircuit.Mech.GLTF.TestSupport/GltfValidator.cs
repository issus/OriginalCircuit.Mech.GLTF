using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace OriginalCircuit.Mech.GLTF.TestSupport;

/// <summary>
/// Test-side harness around the Khronos glTF-Validator (invoked via Node and the local
/// <c>tools/gltf-validate</c> wrapper). This is the golden gate: every emitted file must validate
/// with zero errors. It is a dev/CI tool only and is not part of the shipped library.
/// </summary>
public static class GltfValidator
{
    private static readonly string RepoRoot = ResolveRepoRoot();
    private static readonly string ScriptPath = Path.Combine(RepoRoot, "tools", "gltf-validate", "validate.mjs");
    private static readonly string NodeModules = Path.Combine(RepoRoot, "tools", "gltf-validate", "node_modules");

    /// <summary>
    /// True when Node is on PATH and the validator dependency is installed, so the gate can run.
    /// When false, validator-gated tests skip rather than fail (CI installs the dependency).
    /// </summary>
    public static bool IsAvailable { get; } = File.Exists(ScriptPath) && Directory.Exists(NodeModules) && NodeOnPath();

    /// <summary>Runs the validator over a file and returns the parsed issue summary.</summary>
    public static ValidationReport Validate(string filePath)
    {
        var startInfo = new ProcessStartInfo("node")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = RepoRoot,
        };
        startInfo.ArgumentList.Add(ScriptPath);
        startInfo.ArgumentList.Add(filePath);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start the 'node' process for glTF validation.");

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"glTF validator process exited with code {process.ExitCode}.{Environment.NewLine}{stderr}");
        }

        ValidationReport? report = JsonSerializer.Deserialize<ValidationReport>(stdout, JsonOptions);
        return report ?? throw new InvalidOperationException($"Validator returned no parseable report. stdout: {stdout}");
    }

    /// <summary>Writes a document to a temporary <c>.glb</c>, validates it, and cleans up.</summary>
    public static ValidationReport ValidateGlb(GltfDocument document) =>
        WithTempDirectory(dir =>
        {
            string path = Path.Combine(dir, "model.glb");
            GltfWriter.WriteGlbFile(document, path);
            return Validate(path);
        });

    /// <summary>Writes a document to a temporary embedded <c>.gltf</c>, validates it, and cleans up.</summary>
    public static ValidationReport ValidateGltfEmbedded(GltfDocument document) =>
        WithTempDirectory(dir =>
        {
            string path = Path.Combine(dir, "model.gltf");
            GltfWriter.WriteGltfEmbeddedFile(document, path);
            return Validate(path);
        });

    /// <summary>Writes a document to a temporary external <c>.gltf</c> + <c>.bin</c>, validates, and cleans up.</summary>
    public static ValidationReport ValidateGltfExternal(GltfDocument document) =>
        WithTempDirectory(dir =>
        {
            string path = Path.Combine(dir, "model.gltf");
            GltfWriter.WriteGltfExternalFile(document, path);
            return Validate(path);
        });

    private static ValidationReport WithTempDirectory(Func<string, ValidationReport> action)
    {
        string dir = Path.Combine(Path.GetTempPath(), "oc-gltf-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            return action(dir);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
                // Best-effort cleanup of scratch output.
            }
        }
    }

    private static bool NodeOnPath()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("node", "--version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (process is null)
            {
                return false;
            }

            process.WaitForExit(10_000);
            return process.HasExited && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveRepoRoot()
    {
        // Prefer the repo root baked in at build time; fall back to walking up to the .slnx.
        string? injected = Assembly.GetExecutingAssembly()
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "RepoRoot")?.Value;

        if (!string.IsNullOrEmpty(injected) && Directory.Exists(injected))
        {
            return Path.GetFullPath(injected);
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OriginalCircuit.Mech.GLTF.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? AppContext.BaseDirectory;
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
}

/// <summary>The parsed result of a glTF-Validator run.</summary>
public sealed class ValidationReport
{
    /// <summary>The number of errors. Must be zero for a valid file.</summary>
    public int NumErrors { get; set; }

    /// <summary>The number of warnings.</summary>
    public int NumWarnings { get; set; }

    /// <summary>The number of informational messages.</summary>
    public int NumInfos { get; set; }

    /// <summary>The number of hints.</summary>
    public int NumHints { get; set; }

    /// <summary>The individual issue messages.</summary>
    public ValidationMessage[] Messages { get; set; } = [];

    /// <summary>A human-readable summary of all messages, for assertion failure output.</summary>
    public string Describe() =>
        Messages.Length == 0
            ? "(no messages)"
            : string.Join(Environment.NewLine, Messages.Select(m => $"  [{m.Severity}] {m.Code} @ {m.Pointer}: {m.Message}"));
}

/// <summary>A single glTF-Validator issue.</summary>
public sealed class ValidationMessage
{
    /// <summary>The issue code (e.g. ACCESSOR_MIN_MISMATCH).</summary>
    public string? Code { get; set; }

    /// <summary>The severity level (0 = error, 1 = warning, 2 = info, 3 = hint).</summary>
    public int Severity { get; set; }

    /// <summary>The human-readable message.</summary>
    public string? Message { get; set; }

    /// <summary>The JSON pointer to the offending element.</summary>
    public string? Pointer { get; set; }
}
