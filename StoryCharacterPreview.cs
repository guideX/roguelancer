#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Roguelancer;

/// <summary>
/// Development-only character/animation preview for the detention facility
/// (<c>--story-character-preview=DIR</c>). It loads a folder of GLBs exported
/// from one rigged character, checks every clip against the model's skeleton
/// with <see cref="CharacterAnimationCompatibility"/>, and shows two instances
/// through the same <see cref="CharacterAsset"/> / <see cref="CharacterAnimationController"/> /
/// <see cref="CharacterRenderer"/> stack the player and NPCs use. F5 cycles the
/// clip on the first instance. It is an inspection tool for incoming assets
/// (including future combat clips): it is not a story character, has no
/// collision, and is not a combat system.
/// </summary>
public sealed class StoryCharacterPreview : IDisposable
{
    // Clip slots reuse the existing animation states so no second animation
    // system is introduced; the slot name is irrelevant to the preview.
    private static readonly CharacterAnimationState[] Slots =
    {
        CharacterAnimationState.Idle, CharacterAnimationState.WalkForward, CharacterAnimationState.RunForward,
        CharacterAnimationState.WalkBackward, CharacterAnimationState.StrafeLeft, CharacterAnimationState.StrafeRight,
        CharacterAnimationState.Jump,
    };

    private readonly List<OnFootCharacter> _instances = new();
    private readonly Dictionary<CharacterAnimationState, string> _slotNames = new();
    private int _clipIndex;

    private StoryCharacterPreview(string directory, CharacterAsset asset, string modelFile, IReadOnlyList<string> report)
    {
        Directory = directory;
        Asset = asset;
        ModelFile = modelFile;
        Report = report;
    }

    public string Directory { get; }
    public CharacterAsset Asset { get; }
    public string ModelFile { get; }
    public IReadOnlyList<string> Report { get; }
    public IReadOnlyList<OnFootCharacter> Instances => _instances;
    public int ClipCount => _slotNames.Count;
    public string CurrentClipName => _instances.Count == 0 ? string.Empty : _slotNames.GetValueOrDefault(_instances[0].Animation!.State, "?");
    public string SecondClipName => _instances.Count < 2 ? string.Empty : _slotNames.GetValueOrDefault(_instances[1].Animation!.State, "?");

    /// <summary>Preview stand positions in the common area (open floor between the tables).</summary>
    public static readonly Vector3[] StandPositions = { new(-0.9f, 0.0f, 30.4f), new(0.9f, 0.0f, 30.4f) };

    /// <summary>
    /// Loads <paramref name="directory"/>: the model is <paramref name="modelFile"/> when
    /// given, otherwise the first GLB (ordinal order) with a skin; every GLB in the folder is
    /// offered as a clip (up to seven) and kept only if it binds to the model's skeleton.
    /// </summary>
    public static StoryCharacterPreview Load(string directory, string? modelFile = null)
    {
        List<string> report = new();
        string[] files = System.IO.Directory.GetFiles(directory, "*.glb").OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length == 0) throw new FileNotFoundException($"No .glb files in {directory}");
        string? modelPath = modelFile != null ? Path.Combine(directory, modelFile) : files.FirstOrDefault(f => CharacterGltfAsset.Load(f, extractImages: false).Skin != null);
        if (modelPath == null || !File.Exists(modelPath)) throw new FileNotFoundException("No rigged (skinned) model GLB found for the preview", modelPath ?? directory);

        CharacterGltfAsset model = CharacterGltfAsset.Load(modelPath, extractImages: true);
        Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?> clips = new();
        Dictionary<CharacterAnimationState, string> names = new();
        foreach (string file in files)
        {
            if (names.Count >= Slots.Length) { report.Add($"skipped {Path.GetFileName(file)}: more than {Slots.Length} clips"); continue; }
            CharacterGltfAnimationClip clip = CharacterGltfAsset.LoadAnimation(file);
            IReadOnlyList<string> problems = CharacterAnimationCompatibility.Check(model, clip);
            if (clip.ChannelCount == 0) { report.Add($"skipped {Path.GetFileName(file)}: no animation"); continue; }
            if (problems.Count > 0) { report.Add($"REJECTED {Path.GetFileName(file)}: {string.Join("; ", problems)}"); continue; }
            CharacterAnimationState slot = Slots[names.Count];
            clips[slot] = clip;
            names[slot] = $"{Path.GetFileNameWithoutExtension(file)} ({clip.Duration:0.00}s)";
            report.Add($"clip {Path.GetFileName(file)}: {clip.Duration:0.000}s, {clip.ChannelCount} animated nodes, skeleton compatible");
        }
        if (names.Count == 0) throw new InvalidDataException($"No preview clip in {directory} binds to {Path.GetFileName(modelPath)}");

        CharacterAsset asset = new($"dev.preview:{Path.GetFileName(modelPath)}", model, clips, CharacterModelConfiguration.AdamMixamo);
        StoryCharacterPreview preview = new(directory, asset, Path.GetFileName(modelPath), report);
        foreach ((CharacterAnimationState slot, string name) in names) preview._slotNames[slot] = name;

        StoryCharacterDefinition definition = new("dev.character_preview", $"DEV PREVIEW {Path.GetFileName(modelPath)}", directory, Path.GetFileName(modelPath),
            new Dictionary<CharacterAnimationState, string>(), Array.Empty<CharacterAnimationState>(), "prisoner-a", "Development preview only");
        StoryCharacterResolution resolution = new(definition, StoryCharacterAssetStatus.Genuine, directory, Array.Empty<string>(), Array.Empty<string>());
        for (int i = 0; i < StandPositions.Length; i++)
        {
            StoryNpcPlacement placement = new($"dev.preview.{i + 1}", StoryNpcRole.Prisoner, "dev.preview", definition.DefinitionId, null, "lndf04.common",
                StandPositions[i], 180.0f, i * 0.37f, "Development character preview stand");
            preview._instances.Add(new OnFootCharacter(placement, resolution, asset));
        }
        // The second instance starts on the second clip (when there is one) so
        // two skinned characters animate independently side by side.
        if (names.Count > 1) preview._instances[1].Animation!.SetState(Slots[1]);
        return preview;
    }

    public void LoadGraphics(GraphicsDevice device, Effect? skinningEffect)
    {
        foreach (OnFootCharacter instance in _instances)
        {
            instance.Renderer?.SetGpuSkinningEffect(skinningEffect);
            instance.LoadGraphics(device);
        }
    }

    public void Update(float deltaSeconds)
    {
        foreach (OnFootCharacter instance in _instances) instance.Update(deltaSeconds);
    }

    /// <summary>Advances the first instance to the next compatible clip.</summary>
    public string NextClip()
    {
        _clipIndex = (_clipIndex + 1) % _slotNames.Count;
        _instances[0].Animation!.SetState(_slotNames.Keys.ElementAt(_clipIndex));
        return CurrentClipName;
    }

    public void Dispose()
    {
        foreach (OnFootCharacter instance in _instances) instance.Dispose();
        _instances.Clear();
        Asset.Dispose();
    }
}
