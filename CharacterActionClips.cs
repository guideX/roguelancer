#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace Roguelancer;

public enum CharacterActionMode
{
    /// <summary>Plays from start to end once and holds the last pose.</summary>
    Once,
    /// <summary>Runs back and forth between start and end, so a segment without a loop point still repeats smoothly.</summary>
    PingPong,
}

/// <summary>
/// One action cut from a clip: where it starts, its mark (the frame a strike
/// lands) and where it ends, in clip seconds. An end before the start plays the
/// segment backwards.
/// </summary>
public sealed record CharacterActionClip(string Id, CharacterGltfAnimationClip Clip, float Start, float Mark, float End, CharacterActionMode Mode = CharacterActionMode.Once)
{
    /// <summary>
    /// Clip position after <paramref name="elapsed"/> seconds when the mark is
    /// reached after <paramref name="lead"/> and the end <paramref name="follow"/> later.
    /// </summary>
    public float ClipTimeAt(float elapsed, float lead, float follow)
    {
        elapsed = MathF.Max(0.0f, elapsed);
        if (Mode == CharacterActionMode.PingPong)
        {
            float length = MathF.Abs(End - Start);
            if (length <= 0.0001f) return Start;
            float phase = elapsed % (2.0f * length);
            return Start + (End - Start) * ((phase <= length ? phase : 2.0f * length - phase) / length);
        }
        if (elapsed < lead) return Start + (Mark - Start) * (elapsed / lead);
        if (follow <= 0.0f) return Mark;
        return Mark + (End - Mark) * MathF.Min(1.0f, (elapsed - lead) / follow);
    }
}

/// <summary>
/// Moves a clip from one Mixamo-rigged skeleton to another by bone name.
///
/// Ordinary clips bind by node index and therefore only fit their own
/// character (<see cref="CharacterAnimationCompatibility"/>). Mixamo characters
/// share the same bones and the same T-pose but differ in node order, name
/// prefix, bone lengths and small rest rotations. Each bone's rotation is
/// carried over relative to the T-pose, the target keeps its own bone lengths,
/// and hip travel is scaled to its height. The result is an ordinary clip on
/// the target's own nodes, so sampling and GPU skinning are unchanged.
/// </summary>
public static class CharacterClipRetargeter
{
    /// <summary>Bones without which a body would visibly not follow the clip.</summary>
    private static readonly string[] CoreBones =
    {
        "Hips", "Spine", "Head", "LeftArm", "LeftForeArm", "RightArm", "RightForeArm", "LeftUpLeg", "LeftLeg", "RightUpLeg", "RightLeg",
    };

    /// <param name="horizontalTravel">Share of the clip's sideways and forward hip travel to keep. The controller owns movement, so clips that travel far keep little.</param>
    /// <exception cref="InvalidDataException">A core bone is missing on either side.</exception>
    public static CharacterGltfAnimationClip Retarget(CharacterGltfAsset source, CharacterGltfAnimationClip clip, CharacterGltfAsset target, float horizontalTravel = 1.0f)
    {
        Dictionary<string, int> sourceBones = BonesByName(source), targetBones = BonesByName(target);
        List<string> missing = CoreBones.Where(b => !sourceBones.ContainsKey(b) || !targetBones.ContainsKey(b)).ToList();
        if (missing.Count > 0) throw new InvalidDataException($"cannot retarget '{clip.Name}': missing bones {string.Join(", ", missing)}");

        Quaternion[] sourceRest = GlobalRotations(source), targetRest = GlobalRotations(target);
        Dictionary<int, CharacterGltfNodeCurves> curves = new();
        Dictionary<int, string> names = new();
        foreach ((string bone, int from) in sourceBones)
        {
            if (!targetBones.TryGetValue(bone, out int to) || clip.CurvesOf(from) is not { } sourceCurves) continue;
            CharacterGltfNodeCurves mapped = new();
            if (sourceCurves.Rotation is { } rotation)
            {
                // local(target) = parentRest(target)^-1 * parentRest(source) * local(source) * rest(source)^-1 * rest(target)
                Quaternion before = Quaternion.Normalize(Quaternion.Inverse(ParentRotation(target, targetRest, to)) * ParentRotation(source, sourceRest, from));
                Quaternion after = Quaternion.Normalize(Quaternion.Inverse(sourceRest[from]) * targetRest[to]);
                mapped.Rotation = new CharacterGltfCurve<Quaternion>(rotation.Times, rotation.Values.Select(q => Quaternion.Normalize(before * q * after)).ToArray(), rotation.IsStep, Quaternion.Slerp);
            }
            if (bone == "Hips" && sourceCurves.Translation is { } translation)
                mapped.Translation = new CharacterGltfCurve<Vector3>(translation.Times, RetargetHips(source, from, target, to, translation.Values, horizontalTravel), translation.IsStep, Vector3.Lerp);
            if (mapped.Rotation == null && mapped.Translation == null) continue;
            curves[to] = mapped;
            names[to] = target.Nodes[to].Name;
        }
        return new CharacterGltfAnimationClip(clip.Name, clip.Duration, curves, names);
    }

    private static Vector3[] RetargetHips(CharacterGltfAsset source, int from, CharacterGltfAsset target, int to, Vector3[] values, float horizontalTravel)
    {
        // Through world space: skeleton-only exports keep the FBX's centimetres and Z-up on the armature node.
        Matrix4x4 sourceParent = ParentMatrix(source, from), targetParent = ParentMatrix(target, to);
        Matrix4x4.Invert(targetParent, out Matrix4x4 toTargetLocal);
        Vector3 sourceRest = Vector3.Transform(source.Nodes[from].Translation, sourceParent);
        Vector3 targetRest = Vector3.Transform(target.Nodes[to].Translation, targetParent);
        float scale = sourceRest.Y > 0.0001f ? targetRest.Y / sourceRest.Y : 1.0f;
        return values.Select(v =>
        {
            Vector3 offset = (Vector3.Transform(v, sourceParent) - sourceRest) * scale;
            offset.X *= horizontalTravel;
            offset.Z *= horizontalTravel;
            return Vector3.Transform(targetRest + offset, toTargetLocal);
        }).ToArray();
    }

    /// <summary>"mixamorig:Hips", "mixamorig_Hips" and "mixamorig7:Hips" are all the bone "Hips"; other nodes are ignored.</summary>
    public static string? BoneName(string nodeName)
    {
        if (!nodeName.StartsWith("mixamorig", StringComparison.OrdinalIgnoreCase)) return null;
        int i = "mixamorig".Length;
        while (i < nodeName.Length && char.IsDigit(nodeName[i])) i++;
        return i < nodeName.Length - 1 && nodeName[i] is ':' or '_' ? nodeName[(i + 1)..] : null;
    }

    private static Dictionary<string, int> BonesByName(CharacterGltfAsset asset)
    {
        Dictionary<string, int> bones = new(StringComparer.Ordinal);
        for (int i = 0; i < asset.Nodes.Count; i++)
            if (BoneName(asset.Nodes[i].Name) is { } bone) bones.TryAdd(bone, i);
        return bones;
    }

    private static Quaternion[] GlobalRotations(CharacterGltfAsset asset)
    {
        Quaternion?[] resolved = new Quaternion?[asset.Nodes.Count];
        Quaternion Resolve(int i)
        {
            if (resolved[i] is { } done) return done;
            CharacterGltfNode node = asset.Nodes[i];
            Quaternion q = Quaternion.Normalize(node.ParentIndex >= 0 ? Resolve(node.ParentIndex) * node.Rotation : node.Rotation);
            resolved[i] = q;
            return q;
        }
        return Enumerable.Range(0, asset.Nodes.Count).Select(Resolve).ToArray();
    }

    private static Quaternion ParentRotation(CharacterGltfAsset asset, Quaternion[] rest, int node) =>
        asset.Nodes[node].ParentIndex >= 0 ? rest[asset.Nodes[node].ParentIndex] : Quaternion.Identity;

    private static Matrix4x4 ParentMatrix(CharacterGltfAsset asset, int node)
    {
        Matrix4x4 result = Matrix4x4.Identity;
        for (int p = asset.Nodes[node].ParentIndex; p >= 0; p = asset.Nodes[p].ParentIndex) result *= asset.Nodes[p].LocalMatrix;
        return result;
    }
}

/// <summary>The body language of on-foot melee combat. Each entry is optional; a missing one falls back to ordinary locomotion.</summary>
public enum MeleeAnimation
{
    Stance,
    Block,
    Jab,
    Cross,
    Hook,
    Kick,
    Hit,
    Stagger,
    Fall,
    GetUp,
}

/// <summary>
/// Loads the combat clips once and retargets them once per character asset.
/// Files live in <c>Content/Characters/Combat/Animations</c> (git-ignored; built
/// by <c>tools/story/Build-CombatClips.ps1</c>). Nothing here is required:
/// combat rules never read an animation.
/// </summary>
public sealed class MeleeClipLibrary
{
    /// <param name="Seconds">Start, mark and end inside the file.</param>
    private sealed record Cut(string File, float Start, float Mark, float End, float Travel = 1.0f, CharacterActionMode Mode = CharacterActionMode.Once);

    // Marks were measured from the source clips: the frame of furthest hand or foot reach.
    private static readonly IReadOnlyDictionary<MeleeAnimation, Cut> Cuts = new Dictionary<MeleeAnimation, Cut>
    {
        [MeleeAnimation.Jab] = new("CombatJab.glb", 0.20f, 0.60f, 1.03f),
        [MeleeAnimation.Cross] = new("CombatCross.glb", 0.13f, 0.43f, 1.00f),
        [MeleeAnimation.Hook] = new("CombatHook.glb", 0.10f, 1.16f, 1.95f),
        [MeleeAnimation.Kick] = new("CombatKick.glb", 0.25f, 1.07f, 1.90f),
        [MeleeAnimation.Block] = new("CombatBlock.glb", 0.15f, 0.62f, 0.62f),
        [MeleeAnimation.Hit] = new("CombatHit.glb", 0.05f, 0.30f, 1.00f),
        [MeleeAnimation.Stagger] = new("CombatStagger.glb", 0.10f, 0.55f, 1.90f),
        // No dedicated stance clip exists: the settled guard at the end of the stagger clip serves as one.
        [MeleeAnimation.Stance] = new("CombatStagger.glb", 3.80f, 5.50f, 5.50f, Mode: CharacterActionMode.PingPong),
        [MeleeAnimation.Fall] = new("CombatFall.glb", 0.75f, 1.90f, 3.00f, Travel: 0.25f),
        // No getting-up clip exists: the fall runs backwards.
        [MeleeAnimation.GetUp] = new("CombatFall.glb", 2.40f, 1.20f, 0.05f, Travel: 0.25f),
    };

    private readonly IReadOnlyList<string> _directories;
    private readonly Dictionary<string, (CharacterGltfAsset Skeleton, CharacterGltfAnimationClip Clip)?> _sources = new(StringComparer.Ordinal);
    private readonly Dictionary<CharacterAsset, IReadOnlyDictionary<MeleeAnimation, CharacterActionClip>> _byAsset = new();
    private readonly List<string> _problems = new();

    /// <param name="characterRoots">Character asset roots, searched in order for <c>Combat/Animations</c>.</param>
    public MeleeClipLibrary(IReadOnlyList<string> characterRoots) =>
        _directories = characterRoots.Select(r => Path.Combine(r, "Combat", "Animations")).ToList();

    public static IReadOnlyCollection<string> FileNames { get; } = Cuts.Values.Select(c => c.File).Distinct().ToArray();
    /// <summary>Missing or unusable files, one line each.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>The clips that fit this character; empty for a character without a model.</summary>
    public IReadOnlyDictionary<MeleeAnimation, CharacterActionClip> For(CharacterAsset? asset)
    {
        if (asset == null) return new Dictionary<MeleeAnimation, CharacterActionClip>();
        if (_byAsset.TryGetValue(asset, out IReadOnlyDictionary<MeleeAnimation, CharacterActionClip>? cached)) return cached;
        Dictionary<MeleeAnimation, CharacterActionClip> result = new();
        Dictionary<(string, float), CharacterGltfAnimationClip> retargeted = new();
        foreach ((MeleeAnimation animation, Cut cut) in Cuts)
        {
            if (Source(cut.File) is not { } source) continue;
            try
            {
                if (!retargeted.TryGetValue((cut.File, cut.Travel), out CharacterGltfAnimationClip? clip))
                    retargeted[(cut.File, cut.Travel)] = clip = CharacterClipRetargeter.Retarget(source.Skeleton, source.Clip, asset.Model, cut.Travel);
                result[animation] = new CharacterActionClip($"melee.{animation.ToString().ToLowerInvariant()}", clip, cut.Start, cut.Mark, cut.End, cut.Mode);
            }
            catch (InvalidDataException ex)
            {
                _problems.Add($"{asset.AssetId}: {ex.Message}");
                break; // the skeleton does not fit, so no other clip will either
            }
        }
        _byAsset[asset] = result;
        return result;
    }

    private (CharacterGltfAsset Skeleton, CharacterGltfAnimationClip Clip)? Source(string file)
    {
        if (_sources.TryGetValue(file, out var cached)) return cached;
        (CharacterGltfAsset, CharacterGltfAnimationClip)? loaded = null;
        string? path = _directories.Select(d => Path.Combine(d, file)).FirstOrDefault(File.Exists);
        if (path == null) _problems.Add($"missing {file} (run tools/story/Build-CombatClips.ps1)");
        else
        {
            try { loaded = CharacterGltfAsset.LoadWithAnimation(path, extractImages: false); }
            catch (Exception ex) when (ex is InvalidDataException or IOException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException or ArgumentException)
            {
                _problems.Add($"unreadable {file}: {ex.Message}");
            }
        }
        _sources[file] = loaded;
        return loaded;
    }
}
