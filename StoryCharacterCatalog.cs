#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roguelancer;

/// <summary>On-foot character roles used by Story Mode NPC placement (STORY2).</summary>
public enum StoryNpcRole
{
    SecurityGuard,
    ArmoredResponse,
    NavyOfficer,
    Maintenance,
    Medical,
    Prisoner,
}

/// <summary>
/// On-foot faction labels. These are story-scene identity tags only: they are
/// deliberately NOT spaceflight <see cref="ReputationManager"/> faction ids,
/// so instantiating an on-foot guard or prisoner can never move the player's
/// spaceflight standing. A later phase that wants on-foot actions to affect
/// reputation must map these explicitly.
/// </summary>
public static class StoryFactionIds
{
    public const string LibertyNavyDetention = "story.faction.liberty_navy_detention";
    public const string Inmates = "story.faction.lndf04_inmates";
}

/// <summary>Whether a character presentation is a genuine skinned asset or a development stand-in.</summary>
public enum StoryCharacterAssetStatus
{
    /// <summary>The model and every required clip exist, parse, and bind to the model's skeleton.</summary>
    Genuine,
    /// <summary>A required source file is absent; a labelled placeholder is shown.</summary>
    Missing,
    /// <summary>Files exist but a clip does not bind to the model (wrong skeleton) or a file is not a valid GLB.</summary>
    Incompatible,
}

/// <summary>
/// Replaceable character definition: which files supply the model and clips
/// for one role look. Gameplay identity (NPC id, role, faction, position)
/// lives on the placement, not here, so many NPCs can share one definition
/// and one parsed <see cref="CharacterAsset"/>.
/// </summary>
public sealed class StoryCharacterDefinition
{
    public StoryCharacterDefinition(
        string definitionId,
        string displayName,
        string folder,
        string modelFile,
        IReadOnlyDictionary<CharacterAnimationState, string> clipFiles,
        IReadOnlyCollection<CharacterAnimationState> requiredClips,
        string placeholderLook,
        string intendedAsset,
        bool modelCarriesWalkClip = false,
        CharacterModelConfiguration? modelConfiguration = null,
        string? assetKey = null)
    {
        DefinitionId = definitionId;
        DisplayName = displayName;
        Folder = folder;
        ModelFile = modelFile;
        ClipFiles = clipFiles;
        RequiredClips = requiredClips;
        PlaceholderLook = placeholderLook;
        IntendedAsset = intendedAsset;
        ModelCarriesWalkClip = modelCarriesWalkClip;
        ModelConfiguration = modelConfiguration ?? CharacterModelConfiguration.AdamMixamo;
        AssetKey = string.IsNullOrWhiteSpace(assetKey) ? definitionId : assetKey;
    }

    public string DefinitionId { get; }
    public string DisplayName { get; }
    /// <summary>Folder under a character asset root that holds <c>Models/</c> and <c>Animations/</c>.</summary>
    public string Folder { get; }
    public string ModelFile { get; }
    public IReadOnlyDictionary<CharacterAnimationState, string> ClipFiles { get; }
    public IReadOnlyCollection<CharacterAnimationState> RequiredClips { get; }
    /// <summary>Key of the procedural placeholder body used while the genuine asset is missing.</summary>
    public string PlaceholderLook { get; }
    /// <summary>Human-readable description of the asset the owner needs to supply.</summary>
    public string IntendedAsset { get; }
    /// <summary>True when the model GLB's own first animation is the walk cycle (Prototype Adam convention).</summary>
    public bool ModelCarriesWalkClip { get; }
    /// <summary>Forward/yaw convention of the model (all current looks use the normalized Mixamo pipeline).</summary>
    public CharacterModelConfiguration ModelConfiguration { get; }
    /// <summary>
    /// Cache key of the parsed asset. Definitions that point at the same files
    /// (for example two roles wearing the SWAT model) share one key, so the
    /// GLB is parsed once and every NPC shares one immutable asset.
    /// </summary>
    public string AssetKey { get; }

    public string ModelRelativePath => Path.Combine(Folder, "Models", ModelFile);
    public string ClipRelativePath(CharacterAnimationState state) => Path.Combine(Folder, "Animations", ClipFiles[state]);
}

/// <summary>The resolved state of one definition on this machine.</summary>
public sealed record StoryCharacterResolution(
    StoryCharacterDefinition Definition,
    StoryCharacterAssetStatus Status,
    string? Root, // the definition's own directory (holds Models/ and Animations/)
    IReadOnlyList<string> MissingFiles,
    IReadOnlyList<string> Problems)
{
    public bool IsGenuine => Status == StoryCharacterAssetStatus.Genuine;
    public string Summary => Status switch
    {
        StoryCharacterAssetStatus.Genuine => $"GENUINE ({Definition.DisplayName})",
        StoryCharacterAssetStatus.Missing => $"PLACEHOLDER - missing {MissingFiles.Count} file(s)",
        _ => $"PLACEHOLDER - incompatible: {string.Join("; ", Problems)}",
    };
}

/// <summary>
/// Story character definitions. Genuine assets are picked up automatically
/// when the owner places GLB files at the documented paths (see
/// <c>docs/story/STORY2_CHARACTER_ASSET_INVENTORY.md</c>); until then every
/// definition resolves to <see cref="StoryCharacterAssetStatus.Missing"/> and a
/// labelled placeholder is drawn.
/// </summary>
public static class StoryCharacterCatalog
{
    public const string AdamId = "story.character.adam";
    public const string SecurityGuardId = "story.character.lnn_security_guard";
    public const string ArmoredResponseId = "story.character.lnn_armored_response";
    public const string NavyOfficerId = "story.character.lnn_officer";
    public const string MaintenanceId = "story.character.lnn_maintenance";
    public const string MedicalId = "story.character.lnn_medical";
    public const string PrisonerAId = "story.character.prisoner_a";
    public const string PrisonerBId = "story.character.prisoner_b";

    public const string SwatAssetKey = "story.asset.swat";
    public const string AlexAssetKey = "story.asset.alex";

    private static readonly CharacterAnimationState[] IdleOnly = { CharacterAnimationState.Idle };

    private static IReadOnlyDictionary<CharacterAnimationState, string> SwatClips() => new Dictionary<CharacterAnimationState, string>
    {
        [CharacterAnimationState.Idle] = "SwatIdle.glb",
    };

    private static IReadOnlyDictionary<CharacterAnimationState, string> AlexClips() => new Dictionary<CharacterAnimationState, string>
    {
        [CharacterAnimationState.Idle] = "AlexIdle.glb",
    };

    private static IReadOnlyDictionary<CharacterAnimationState, string> NpcClips() => new Dictionary<CharacterAnimationState, string>
    {
        [CharacterAnimationState.Idle] = "Idle.glb",
    };

    public static IReadOnlyList<StoryCharacterDefinition> Definitions { get; } = new List<StoryCharacterDefinition>
    {
        // Adam keeps the exact Prototype Adam file set the station (F10) mode
        // already expects, so restoring those files restores both modes.
        new(AdamId, "Adam", "Prototype", "GuyWalking2.glb",
            new Dictionary<CharacterAnimationState, string>
            {
                [CharacterAnimationState.Idle] = "GuyIdle.glb",
                [CharacterAnimationState.WalkBackward] = "GuyWalkingBackwards.glb",
                [CharacterAnimationState.RunForward] = "GuyRunning.glb",
                [CharacterAnimationState.StrafeLeft] = "GuyStrafeLeft.glb",
                [CharacterAnimationState.StrafeRight] = "GuyStrafeRight.glb",
                [CharacterAnimationState.Jump] = "GuyJumping.glb",
            },
            new[] { CharacterAnimationState.Idle, CharacterAnimationState.RunForward, CharacterAnimationState.Jump },
            "prisoner-adam",
            "Prototype Adam: Mixamo-rigged male GLB with an embedded walk clip, plus idle/run/jump/back/strafe GLBs on the same skeleton",
            modelCarriesWalkClip: true),
        // STORY2 (owner-supplied, imported on main as Content/Characters/Swat and
        // Content/Characters/Alex): SWAT wears the detention security roles and
        // Alex the officer/warden role. Both were converted from Mixamo FBX with
        // the same normalizing pipeline as Adam; the model GLB carries the walk
        // and a separate GLB carries the idle on the same skeleton.
        new(SecurityGuardId, "Liberty Navy Security Guard (SWAT model)", "Swat", "SwatWalking.glb", SwatClips(), IdleOnly,
            "guard", "SWAT: armoured Mixamo-rigged security model (SwatWalking.glb) with SwatIdle.glb on the same skeleton",
            modelCarriesWalkClip: true, modelConfiguration: CharacterModelConfiguration.SwatMixamo, assetKey: SwatAssetKey),
        new(ArmoredResponseId, "Liberty Navy Armored Response (SWAT model)", "Swat", "SwatWalking.glb", SwatClips(), IdleOnly,
            "armored", "SWAT: armoured Mixamo-rigged security model (shared with the security guard role)",
            modelCarriesWalkClip: true, modelConfiguration: CharacterModelConfiguration.SwatMixamo, assetKey: SwatAssetKey),
        new(NavyOfficerId, "Liberty Navy Officer (Alex model)", "Alex", "AlexWalking.glb", AlexClips(), IdleOnly,
            "officer", "Alex: Mixamo-rigged warden/officer model (AlexWalking.glb) with AlexIdle.glb on the same skeleton",
            modelCarriesWalkClip: true, modelConfiguration: CharacterModelConfiguration.AlexMixamo, assetKey: AlexAssetKey),
        new(MaintenanceId, "Liberty Navy Technician", "Story/LibertyNavyTechnician", "Technician.glb", NpcClips(), IdleOnly,
            "maintenance", "Maintenance technician in coveralls, Mixamo-rigged GLB with an idle"),
        new(MedicalId, "Liberty Navy Medical Orderly", "Story/LibertyNavyMedical", "MedicalOrderly.glb", NpcClips(), IdleOnly,
            "medical", "Medical orderly, Mixamo-rigged GLB with an idle"),
        new(PrisonerAId, "Prisoner (variant A)", "Story/PrisonerA", "PrisonerA.glb", NpcClips(), IdleOnly,
            "prisoner-a", "Prisoner in a facility jumpsuit, Mixamo-rigged GLB with an idle"),
        new(PrisonerBId, "Prisoner (variant B)", "Story/PrisonerB", "PrisonerB.glb", NpcClips(), IdleOnly,
            "prisoner-b", "Second prisoner body/clothing variant, Mixamo-rigged GLB with an idle"),
    };

    public static StoryCharacterDefinition Get(string definitionId) =>
        Definitions.FirstOrDefault(d => string.Equals(d.DefinitionId, definitionId, StringComparison.Ordinal))
        ?? throw new KeyNotFoundException($"Unknown story character definition '{definitionId}'.");

    /// <summary>The character definition a role uses by default (prisoners alternate between two variants).</summary>
    public static string DefaultDefinitionFor(StoryNpcRole role, int ordinal) => role switch
    {
        StoryNpcRole.SecurityGuard => SecurityGuardId,
        StoryNpcRole.ArmoredResponse => ArmoredResponseId,
        StoryNpcRole.NavyOfficer => NavyOfficerId,
        StoryNpcRole.Maintenance => MaintenanceId,
        StoryNpcRole.Medical => MedicalId,
        _ => ordinal % 2 == 0 ? PrisonerAId : PrisonerBId,
    };

    public static string FactionFor(StoryNpcRole role) =>
        role == StoryNpcRole.Prisoner ? StoryFactionIds.Inmates : StoryFactionIds.LibertyNavyDetention;

    /// <summary>Maps the STORY1 marker role strings onto <see cref="StoryNpcRole"/>.</summary>
    public static StoryNpcRole RoleFromMarker(string markerRole) => markerRole switch
    {
        "security-guard" => StoryNpcRole.SecurityGuard,
        "armored-response" => StoryNpcRole.ArmoredResponse,
        "navy-officer" => StoryNpcRole.NavyOfficer,
        "maintenance" => StoryNpcRole.Maintenance,
        "medical" => StoryNpcRole.Medical,
        "prisoner" => StoryNpcRole.Prisoner,
        _ => throw new ArgumentOutOfRangeException(nameof(markerRole), markerRole, "Unknown STORY1 marker role"),
    };

    /// <summary>
    /// Candidate character asset roots, in priority order: the
    /// <c>ROGUELANCER_STORY_CHARACTER_ASSETS</c> override, then
    /// <c>Content/Characters</c> in the working directory (the repository
    /// root under <c>dotnet run</c>) and beside the executable.
    /// </summary>
    public static IReadOnlyList<string> DefaultRoots()
    {
        List<string> roots = new();
        string? configured = Environment.GetEnvironmentVariable("ROGUELANCER_STORY_CHARACTER_ASSETS");
        if (!string.IsNullOrWhiteSpace(configured)) roots.Add(configured);
        // The working directory comes first so missing-file reports name the
        // repository folder the owner should populate (dotnet run uses it).
        roots.Add(Path.Combine(Directory.GetCurrentDirectory(), "Content", "Characters"));
        roots.Add(Path.Combine(AppContext.BaseDirectory, "Content", "Characters"));
        return roots.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}

/// <summary>
/// Resolves definitions against asset roots and loads genuine assets through
/// the existing GLB runtime (<see cref="CharacterGltfAsset"/>). Parsed assets
/// are cached by definition id so every NPC sharing a look shares one
/// immutable <see cref="CharacterAsset"/>; each NPC still owns its own
/// <see cref="CharacterAnimationController"/> and <see cref="CharacterRenderer"/>.
/// </summary>
public sealed class StoryCharacterAssetLibrary : IDisposable
{
    private readonly IReadOnlyList<string> _roots;
    private readonly CharacterAssetCache _cache;
    private readonly bool _ownsCache;
    private readonly Dictionary<string, StoryCharacterResolution> _resolutions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CharacterAsset> _injected = new(StringComparer.Ordinal);
    private readonly IReadOnlyDictionary<string, string> _definitionDirectories;

    /// <param name="definitionDirectories">
    /// Optional per-definition directories that hold <c>Models/</c> and
    /// <c>Animations/</c> directly and are searched before the roots. The game
    /// maps Adam to the directory the existing Prototype Adam resolver found
    /// (for example the WalkingAnimationLab content folder), so the player
    /// body and the catalog always agree on Adam's source.
    /// </param>
    public StoryCharacterAssetLibrary(IReadOnlyList<string> roots, CharacterAssetCache? sharedCache = null, IReadOnlyDictionary<string, string>? definitionDirectories = null)
    {
        _roots = roots ?? throw new ArgumentNullException(nameof(roots));
        _cache = sharedCache ?? new CharacterAssetCache();
        _ownsCache = sharedCache == null;
        _definitionDirectories = definitionDirectories ?? new Dictionary<string, string>();
    }

    public int ParsedAssetCount => _cache.Count + _injected.Count;

    /// <summary>
    /// Registers an already-built asset for a definition (used by the smoke
    /// suite with a synthetic in-memory skeleton, and available to tools).
    /// </summary>
    public void Inject(string definitionId, CharacterAsset asset)
    {
        StoryCharacterDefinition definition = StoryCharacterCatalog.Get(definitionId);
        _injected[definitionId] = asset;
        _resolutions[definitionId] = new StoryCharacterResolution(definition, StoryCharacterAssetStatus.Genuine, "(injected)", Array.Empty<string>(), Array.Empty<string>());
    }

    public StoryCharacterResolution Resolve(string definitionId)
    {
        if (_resolutions.TryGetValue(definitionId, out StoryCharacterResolution? cached)) return cached;
        StoryCharacterDefinition definition = StoryCharacterCatalog.Get(definitionId);
        // Definitions sharing an asset key share files, so one file check
        // (which parses the GLBs) serves all of them.
        StoryCharacterResolution? sibling = _resolutions.Values.FirstOrDefault(r =>
            r.Definition.AssetKey == definition.AssetKey && r.Root != "(injected)");
        StoryCharacterResolution resolution = sibling != null
            ? sibling with { Definition = definition }
            : ResolveUncached(definition);
        _resolutions[definitionId] = resolution;
        return resolution;
    }

    /// <summary>The shared parsed asset for a genuine definition, or null for a placeholder.</summary>
    public CharacterAsset? GetAsset(string definitionId)
    {
        StoryCharacterResolution resolution = Resolve(definitionId);
        if (!resolution.IsGenuine) return null;
        if (_injected.TryGetValue(definitionId, out CharacterAsset? injected)) return injected;
        return _cache.GetOrAdd(resolution.Definition.AssetKey, () => Load(resolution));
    }

    private StoryCharacterResolution ResolveUncached(StoryCharacterDefinition definition)
    {
        // Candidate directories: an explicit directory for this definition,
        // then <root>/<Folder> for each root. Choose the first that holds the
        // model; report missing files against the first candidate when none
        // does, so the message names a real path.
        List<string> candidates = new();
        if (_definitionDirectories.TryGetValue(definition.DefinitionId, out string? explicitDirectory) && !string.IsNullOrWhiteSpace(explicitDirectory))
            candidates.Add(explicitDirectory);
        candidates.AddRange(_roots.Select(r => Path.Combine(r, definition.Folder)));

        List<string> required = new() { ModelPath(string.Empty, definition) };
        foreach (CharacterAnimationState state in definition.RequiredClips) required.Add(ClipPath(string.Empty, definition, state));

        string? directory = candidates.FirstOrDefault(d => File.Exists(ModelPath(d, definition)));
        string reportDirectory = directory ?? candidates.FirstOrDefault() ?? string.Empty;
        List<string> missing = required.Select(path => Path.Combine(reportDirectory, path)).Where(path => !File.Exists(path)).ToList();
        if (directory == null || missing.Count > 0)
            return new StoryCharacterResolution(definition, StoryCharacterAssetStatus.Missing, directory, missing, Array.Empty<string>());

        List<string> problems = new();
        try
        {
            CharacterGltfAsset model = CharacterGltfAsset.Load(ModelPath(directory, definition), extractImages: false);
            if (model.Skin == null) problems.Add($"{definition.ModelFile} has no skin (not a rigged character)");
            foreach (CharacterAnimationState state in definition.ClipFiles.Keys)
            {
                string clipPath = ClipPath(directory, definition, state);
                if (!File.Exists(clipPath)) continue; // optional clip; required ones were checked above
                CharacterGltfAnimationClip clip = CharacterGltfAsset.LoadAnimation(clipPath);
                problems.AddRange(CharacterAnimationCompatibility.Check(model, clip).Select(p => $"{definition.ClipFiles[state]}: {p}"));
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException or ArgumentException)
        {
            problems.Add($"unreadable GLB ({ex.GetType().Name}: {ex.Message})");
        }

        return new StoryCharacterResolution(
            definition,
            problems.Count == 0 ? StoryCharacterAssetStatus.Genuine : StoryCharacterAssetStatus.Incompatible,
            directory,
            Array.Empty<string>(),
            problems);
    }

    private static string ModelPath(string directory, StoryCharacterDefinition definition) => Path.Combine(directory, "Models", definition.ModelFile);
    private static string ClipPath(string directory, StoryCharacterDefinition definition, CharacterAnimationState state) => Path.Combine(directory, "Animations", definition.ClipFiles[state]);

    private static CharacterAsset Load(StoryCharacterResolution resolution)
    {
        StoryCharacterDefinition definition = resolution.Definition;
        string directory = resolution.Root!;
        string modelPath = ModelPath(directory, definition);
        CharacterGltfAsset model;
        Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?> clips = new();
        if (definition.ModelCarriesWalkClip)
        {
            (model, CharacterGltfAnimationClip walk) = CharacterGltfAsset.LoadWithAnimation(modelPath, extractImages: true);
            clips[CharacterAnimationState.WalkForward] = walk;
        }
        else
        {
            model = CharacterGltfAsset.Load(modelPath, extractImages: true);
        }
        foreach (CharacterAnimationState state in definition.ClipFiles.Keys)
        {
            string path = ClipPath(directory, definition, state);
            if (File.Exists(path)) clips[state] = CharacterGltfAsset.LoadAnimation(path);
        }
        return new CharacterAsset(definition.AssetKey, model, clips, definition.ModelConfiguration);
    }

    public void Dispose()
    {
        if (_ownsCache) _cache.Dispose();
        foreach (CharacterAsset asset in _injected.Values) asset.Dispose();
        _injected.Clear();
    }
}

/// <summary>
/// Skeleton compatibility for clips that bind by node index. A clip is only
/// accepted when every animated node exists in the model and, where the clip
/// file records node names, the names match (Mixamo exports from different
/// characters can share bone names but not node order, and vice versa).
/// </summary>
public static class CharacterAnimationCompatibility
{
    public static IReadOnlyList<string> Check(CharacterGltfAsset model, CharacterGltfAnimationClip clip)
    {
        List<string> problems = new();
        foreach (int nodeIndex in clip.TargetNodeIndices.OrderBy(i => i))
        {
            if (nodeIndex < 0 || nodeIndex >= model.Nodes.Count)
            {
                problems.Add($"animates node #{nodeIndex} but the model has {model.Nodes.Count} nodes");
                continue;
            }
            if (clip.TargetNodeNames.TryGetValue(nodeIndex, out string? expected) && !string.IsNullOrEmpty(expected)
                && !string.Equals(Normalize(expected), Normalize(model.Nodes[nodeIndex].Name), StringComparison.OrdinalIgnoreCase))
                problems.Add($"node #{nodeIndex} is '{model.Nodes[nodeIndex].Name}' in the model but '{expected}' in the clip");
        }
        if (problems.Count > 6) problems = problems.Take(6).Append($"... ({problems.Count} mismatches)").ToList();
        return problems;
    }

    // Mixamo exports sometimes differ only in the "mixamorig:" vs "mixamorig_" prefix separator.
    private static string Normalize(string name) => name.Replace("mixamorig:", "mixamorig_", StringComparison.OrdinalIgnoreCase);
}
