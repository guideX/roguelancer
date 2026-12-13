using Microsoft.Xna.Framework.Content;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roguelancer.AssetLibrary
{
    /// <summary>
    /// Development registry of curated/converted assets (ASSET2). It is read only by the
    /// opt-in asset showcase; gameplay, NPC spawning, saves and missions never consult it.
    /// </summary>
    public sealed class AssetLibraryRegistry
    {
        [JsonPropertyName("schema")] public int Schema { get; set; } = 1;
        [JsonPropertyName("local_content_root")] public string LocalContentRoot { get; set; } = string.Empty;
        [JsonPropertyName("assets")] public List<AssetLibraryEntry> Assets { get; set; } = new();
        [JsonPropertyName("skyboxes")] public List<AssetLibraryEntry> Skyboxes { get; set; } = new();

        public static AssetLibraryRegistry Load(string path)
        {
            var options = new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            return JsonSerializer.Deserialize<AssetLibraryRegistry>(File.ReadAllText(path), options) ?? new AssetLibraryRegistry();
        }
    }

    public sealed class AssetLibraryEntry
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("display_name")] public string DisplayName { get; set; } = string.Empty;
        [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
        /// <summary>ship | station | interior | skybox</summary>
        [JsonPropertyName("render_profile")] public string RenderProfile { get; set; } = "ship";
        /// <summary>game = built by Content.mgcb and shipped; local = local-evaluation XNB root (never committed).</summary>
        [JsonPropertyName("content_root")] public string ContentRoot { get; set; } = "local";
        [JsonPropertyName("asset")] public string Asset { get; set; } = string.Empty;
        [JsonPropertyName("scale")] public float Scale { get; set; } = 1f;
        [JsonPropertyName("sampler")] public string Sampler { get; set; } = "linear";
        [JsonPropertyName("license_status")] public string LicenseStatus { get; set; } = "pending";
        [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
        [JsonPropertyName("source_sha256")] public string SourceSha256 { get; set; } = string.Empty;
        [JsonPropertyName("dimensions_m")] public float[] DimensionsM { get; set; } = Array.Empty<float>();
        [JsonPropertyName("roles")] public List<string> Roles { get; set; } = new();
        [JsonPropertyName("proposed_replacement_for")] public string ProposedReplacementFor { get; set; } = string.Empty;
        [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    }

    /// <summary>
    /// ContentManager whose root may be an absolute directory outside the title folder
    /// (MonoGame's TitleContainer only accepts relative paths).
    /// </summary>
    public sealed class AbsoluteRootContentManager : ContentManager
    {
        public AbsoluteRootContentManager(IServiceProvider services, string root) : base(services, root) { }

        protected override Stream OpenStream(string assetName)
        {
            string path = Path.Combine(RootDirectory, assetName + ".xnb");
            if (!File.Exists(path)) throw new ContentLoadException($"Local asset not found: {path}");
            return File.OpenRead(path);
        }
    }
}
