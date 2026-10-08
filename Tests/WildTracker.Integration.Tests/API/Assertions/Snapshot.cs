using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace WildTracker.Integration.Tests.API.Assertions;

/// <summary>
/// Approval testing for JSON: compares against "{name}.approved.json" next to the calling test file.
/// On mismatch (or first run) writes "{name}.received.json" beside it and fails;
/// review the diff and rename received → approved to accept the change.
/// </summary>
public static class Snapshot
{
    private static readonly JsonSerializerOptions Pretty = new()
    {
        WriteIndented = true,
        Encoder       = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void MatchJson(string json, string name, [CallerFilePath] string callerFile = "")
    {
        var directory = Path.GetDirectoryName(callerFile)!;
        var approved  = Path.Combine(directory, $"{name}.approved.json");
        var received  = Path.Combine(directory, $"{name}.received.json");

        var actual = Normalize(json);

        if (File.Exists(approved) && Normalize(File.ReadAllText(approved)) == actual)
        {
            File.Delete(received);
            return;
        }

        File.WriteAllText(received, actual + Environment.NewLine);
        Assert.Fail(File.Exists(approved)
            ? $"Snapshot '{name}' changed. Diff {received} against {approved}; if the change is intended, replace the approved file."
            : $"No approved snapshot for '{name}'. Review {received} and rename it to {Path.GetFileName(approved)}.");
    }

    // re-serialise so formatting and line endings never cause a diff, only content does
    private static string Normalize(string json) =>
        JsonNode.Parse(json)!.ToJsonString(Pretty).ReplaceLineEndings("\n");
}
