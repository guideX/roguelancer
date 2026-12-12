#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Roguelancer;

/// <summary>One content source file that is deliberately NOT stored in git.</summary>
public sealed record ContentDependencyEntry(
    string Path,
    long Bytes,
    string Sha256,
    bool Required,
    string? MgcbEntry,
    string Provenance,
    string Licence,
    string Treatment);

public enum ContentDependencyState { Present, Missing, HashMismatch }

public sealed record ContentDependencyStatus(ContentDependencyEntry Entry, ContentDependencyState State, string Detail);

public sealed record ContentDependencyReport(IReadOnlyList<ContentDependencyStatus> Statuses)
{
    public IReadOnlyList<ContentDependencyStatus> MissingRequired =>
        Statuses.Where(s => s.Entry.Required && s.State != ContentDependencyState.Present).ToList();
}

/// <summary>
/// STORY2 reproducibility: the manifest of content sources the build needs
/// (or that sit beside required content) but that are not committed, with
/// their size, SHA-256, provenance and the reason they are external. The
/// restore procedure is <c>tools/content/Restore-ContentDependencies.ps1</c>;
/// this class is the verifier used by the STORY2 smoke suite.
/// </summary>
public sealed class ContentDependencyManifest
{
    public const string RelativePath = "tools/content/content-dependencies.json";

    private ContentDependencyManifest(IReadOnlyList<ContentDependencyEntry> entries) => Entries = entries;

    public IReadOnlyList<ContentDependencyEntry> Entries { get; }

    public static ContentDependencyManifest Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        List<ContentDependencyEntry> entries = new();
        foreach (JsonElement e in document.RootElement.GetProperty("files").EnumerateArray())
        {
            entries.Add(new ContentDependencyEntry(
                e.GetProperty("path").GetString() ?? string.Empty,
                e.GetProperty("bytes").GetInt64(),
                (e.GetProperty("sha256").GetString() ?? string.Empty).ToUpperInvariant(),
                e.GetProperty("required").GetBoolean(),
                e.TryGetProperty("mgcbEntry", out JsonElement mgcb) && mgcb.ValueKind == JsonValueKind.String ? mgcb.GetString() : null,
                e.GetProperty("provenance").GetString() ?? string.Empty,
                e.GetProperty("licence").GetString() ?? string.Empty,
                e.GetProperty("treatment").GetString() ?? string.Empty));
        }
        return new ContentDependencyManifest(entries);
    }

    /// <summary>Checks every entry under <paramref name="root"/> (a checkout or a staging directory).</summary>
    public ContentDependencyReport Verify(string root)
    {
        List<ContentDependencyStatus> statuses = new();
        foreach (ContentDependencyEntry entry in Entries)
        {
            string full = System.IO.Path.Combine(root, entry.Path);
            if (!File.Exists(full))
            {
                statuses.Add(new ContentDependencyStatus(entry, ContentDependencyState.Missing, full));
                continue;
            }
            long length = new FileInfo(full).Length;
            string hash = length == entry.Bytes ? Sha256Of(full) : string.Empty;
            statuses.Add(hash == entry.Sha256
                ? new ContentDependencyStatus(entry, ContentDependencyState.Present, $"{length} bytes, sha256 ok")
                : new ContentDependencyStatus(entry, ContentDependencyState.HashMismatch, $"{length} bytes (expected {entry.Bytes}), sha256 {(hash.Length == 0 ? "skipped" : hash[..12])}"));
        }
        return new ContentDependencyReport(statuses);
    }

    /// <summary>The <c>/build:</c> source paths of a MonoGame content manifest, relative to its folder.</summary>
    public static IReadOnlyList<string> ReadMgcbBuildEntries(string mgcbPath)
    {
        return File.ReadLines(mgcbPath)
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("/build:", StringComparison.OrdinalIgnoreCase))
            .Select(line => line.Substring("/build:".Length).Split(';')[0].Trim())
            .ToList();
    }

    /// <summary>Walks up from the executable and working directory to the folder holding Roguelancer.sln.</summary>
    public static string? FindRepositoryRoot()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            DirectoryInfo? directory = new(start);
            for (int i = 0; i < 8 && directory != null; i++, directory = directory.Parent)
                if (File.Exists(System.IO.Path.Combine(directory.FullName, "Roguelancer.sln")) && File.Exists(System.IO.Path.Combine(directory.FullName, RelativePath)))
                    return directory.FullName;
        }
        return null;
    }

    private static string Sha256Of(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
