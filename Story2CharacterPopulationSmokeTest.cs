#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using NQuaternion = System.Numerics.Quaternion;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;
using NMatrix = System.Numerics.Matrix4x4;

namespace Roguelancer;

/// <summary>
/// STORY2 headless coverage: character definitions and asset resolution
/// (missing, unreadable, skeleton-incompatible, genuine), shared assets with
/// independent per-NPC animation state, the detention population plan and its
/// validation against real collision, NPC collision through the production
/// <see cref="DetentionFacilityScene.ResolveMovement"/>, navigation with the
/// population present, lifecycle (populate, re-populate, clear), isolation from
/// spaceflight reputation, and the content dependency manifest. No graphics
/// device is used; genuine-asset paths use a small synthetic skinned asset
/// built from the production GLB runtime types.
/// </summary>
internal sealed class Story2CharacterPopulationSmokeTest
{
    private const string Tag = "[STORY2 CHARACTER SMOKE]";
    private const float Step = 0.3f;
    private int _passed;
    private int _failed;

    public (int Passed, int Failed) Run()
    {
        Console.WriteLine($"{Tag} Starting");
        string temp = Path.Combine(Path.GetTempPath(), $"roguelancer_story2_smoke_{Environment.ProcessId}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            Catalog();
            MissingAssets(temp);
            UnreadableAsset(temp);
            SkeletonCompatibility();
            SharedAssetsIndependentAnimation(temp);
            PlacementPlan();
            ValidatorRejectsBadPlacements();
            NpcCollision();
            NavigationWithPopulation(temp);
            Lifecycle(temp);
            ReputationIsolation(temp);
            GameplayPreservation(temp);
            ContentDependencies(temp);
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        Console.WriteLine($"{Tag} RESULT: {_passed} passed, {_failed} failed");
        return (_passed, _failed);
    }

    private void Check(string label, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine($"{Tag} {(ok ? "PASS" : "FAIL")} {label}{(string.IsNullOrEmpty(detail) ? string.Empty : $" [{detail}]")}");
    }

    // ----------------------------------------------------------------- assets

    private void Catalog()
    {
        IReadOnlyList<StoryCharacterDefinition> defs = StoryCharacterCatalog.Definitions;
        Check("Character definition ids are unique", defs.Select(d => d.DefinitionId).Distinct().Count() == defs.Count, $"{defs.Count} definitions");
        Check("Every definition requires an idle clip that it maps to a file", defs.All(d => d.RequiredClips.Contains(CharacterAnimationState.Idle) && d.RequiredClips.All(d.ClipFiles.ContainsKey)));
        foreach (StoryNpcRole role in Enum.GetValues<StoryNpcRole>())
        {
            string id = StoryCharacterCatalog.DefaultDefinitionFor(role, 0);
            bool resolves = defs.Any(d => d.DefinitionId == id);
            Check($"Role {role} maps to a defined character look", resolves, id);
        }
        Check("Prisoner placements alternate between two body variants",
            StoryCharacterCatalog.DefaultDefinitionFor(StoryNpcRole.Prisoner, 0) != StoryCharacterCatalog.DefaultDefinitionFor(StoryNpcRole.Prisoner, 1));
        StoryCharacterDefinition adam = StoryCharacterCatalog.Get(StoryCharacterCatalog.AdamId);
        Check("Adam's definition is the Prototype Adam file set the station mode loads",
            adam.ModelRelativePath.Replace('\\', '/') == "Prototype/Models/GuyWalking2.glb" && adam.ModelCarriesWalkClip
            && adam.ClipFiles[CharacterAnimationState.Idle] == "GuyIdle.glb" && adam.ClipFiles[CharacterAnimationState.Jump] == "GuyJumping.glb");
        bool unknownThrows = false;
        try { StoryCharacterCatalog.Get("story.character.nobody"); } catch (KeyNotFoundException) { unknownThrows = true; }
        Check("Unknown definition ids are rejected", unknownThrows);
    }

    private void MissingAssets(string temp)
    {
        string root = Path.Combine(temp, "empty-root");
        Directory.CreateDirectory(root);
        using StoryCharacterAssetLibrary library = new(new[] { root });
        foreach (StoryCharacterDefinition def in StoryCharacterCatalog.Definitions)
        {
            StoryCharacterResolution r = library.Resolve(def.DefinitionId);
            bool namesModel = r.MissingFiles.Any(f => f.Replace('\\', '/').EndsWith(def.ModelRelativePath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase));
            Check($"Missing assets resolve to an explicit placeholder: {def.DefinitionId}", r.Status == StoryCharacterAssetStatus.Missing && !r.IsGenuine && namesModel && library.GetAsset(def.DefinitionId) == null,
                $"{r.MissingFiles.Count} missing");
        }
        Check("Missing-asset summary is labelled PLACEHOLDER", library.Resolve(StoryCharacterCatalog.SecurityGuardId).Summary.StartsWith("PLACEHOLDER", StringComparison.Ordinal));
        Check("No asset is parsed for missing definitions", library.ParsedAssetCount == 0);

        // A model without its required idle is still a placeholder, and the report names the idle.
        string partial = Path.Combine(temp, "partial-root");
        StoryCharacterDefinition guard = StoryCharacterCatalog.Get(StoryCharacterCatalog.SecurityGuardId);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(partial, guard.ModelRelativePath))!);
        File.WriteAllBytes(Path.Combine(partial, guard.ModelRelativePath), new byte[] { 1, 2, 3 });
        using StoryCharacterAssetLibrary partialLibrary = new(new[] { partial });
        StoryCharacterResolution pr = partialLibrary.Resolve(guard.DefinitionId);
        Check("A model without its required idle clip is reported missing the clip", pr.Status == StoryCharacterAssetStatus.Missing
            && pr.MissingFiles.Count == 1 && pr.MissingFiles[0].EndsWith("Idle.glb", StringComparison.OrdinalIgnoreCase), string.Join(";", pr.MissingFiles));

        // An explicit definition directory (how the game points Adam at the
        // Prototype Adam loader's folder, e.g. the lab content) holds Models/
        // and Animations/ directly and is searched before the roots.
        string labContent = Path.Combine(temp, "lab", "Monogame", "Content");
        StoryCharacterDefinition adam = StoryCharacterCatalog.Get(StoryCharacterCatalog.AdamId);
        Directory.CreateDirectory(Path.Combine(labContent, "Models"));
        File.WriteAllBytes(Path.Combine(labContent, "Models", adam.ModelFile), new byte[] { 1, 2, 3 });
        using StoryCharacterAssetLibrary directLibrary = new(new[] { root }, null, new Dictionary<string, string> { [StoryCharacterCatalog.AdamId] = labContent });
        StoryCharacterResolution dr = directLibrary.Resolve(StoryCharacterCatalog.AdamId);
        Check("An explicit definition directory is used before the roots", dr.Root == labContent
            && dr.MissingFiles.Count == adam.RequiredClips.Count
            && dr.MissingFiles.All(f => f.StartsWith(Path.Combine(labContent, "Animations"), StringComparison.OrdinalIgnoreCase)), string.Join(";", dr.MissingFiles));
        Check("Other definitions still resolve through the roots", directLibrary.Resolve(StoryCharacterCatalog.SecurityGuardId).MissingFiles.All(f => f.StartsWith(root, StringComparison.OrdinalIgnoreCase)));
    }

    private void UnreadableAsset(string temp)
    {
        string root = Path.Combine(temp, "corrupt-root");
        StoryCharacterDefinition guard = StoryCharacterCatalog.Get(StoryCharacterCatalog.SecurityGuardId);
        Directory.CreateDirectory(Path.Combine(root, guard.Folder, "Models"));
        Directory.CreateDirectory(Path.Combine(root, guard.Folder, "Animations"));
        File.WriteAllText(Path.Combine(root, guard.ModelRelativePath), "this is an FBX renamed to .glb, not a GLB");
        File.WriteAllText(Path.Combine(root, guard.ClipRelativePath(CharacterAnimationState.Idle)), "not a glb either");
        using StoryCharacterAssetLibrary library = new(new[] { root });
        StoryCharacterResolution r = library.Resolve(guard.DefinitionId);
        Check("An unreadable model is reported incompatible instead of crashing", r.Status == StoryCharacterAssetStatus.Incompatible && r.Problems.Any(p => p.Contains("unreadable GLB")), string.Join(";", r.Problems));
        Check("An incompatible asset is never handed to the renderer", library.GetAsset(guard.DefinitionId) == null);
    }

    private void SkeletonCompatibility()
    {
        CharacterGltfAsset model = SyntheticModel();
        Check("A clip animating matching node names is compatible", CharacterAnimationCompatibility.Check(model, SyntheticClip(1, "mixamorig:Spine", 0.0f)).Count == 0);
        Check("Mixamo prefix separators are treated as the same bone", CharacterAnimationCompatibility.Check(model, SyntheticClip(1, "mixamorig_Spine", 0.0f)).Count == 0);
        IReadOnlyList<string> wrongBone = CharacterAnimationCompatibility.Check(model, SyntheticClip(1, "mixamorig:LeftArm", 0.0f));
        Check("A clip from a different skeleton order is rejected", wrongBone.Count == 1 && wrongBone[0].Contains("LeftArm"), string.Join(";", wrongBone));
        IReadOnlyList<string> outOfRange = CharacterAnimationCompatibility.Check(model, SyntheticClip(9, "mixamorig:RightHand", 0.0f));
        Check("A clip animating nodes the model lacks is rejected", outOfRange.Count == 1 && outOfRange[0].Contains("#9"), string.Join(";", outOfRange));
    }

    private void SharedAssetsIndependentAnimation(string temp)
    {
        DetentionFacilityScene scene = new();
        using StoryCharacterAssetLibrary library = new(new[] { Path.Combine(temp, "nothing-here") });
        CharacterAsset guardAsset = SyntheticAsset(StoryCharacterCatalog.SecurityGuardId);
        library.Inject(StoryCharacterCatalog.SecurityGuardId, guardAsset);
        using DetentionPopulation population = new();
        population.Populate(scene, library);

        List<OnFootCharacter> guards = population.Characters.Where(c => c.Role == StoryNpcRole.SecurityGuard).ToList();
        Check("Genuine definitions produce genuine NPCs", guards.Count >= 2 && guards.All(g => !g.IsPlaceholder && g.Resolution.IsGenuine), $"{guards.Count} guards");
        Check("NPCs sharing a look share one immutable asset", guards.All(g => ReferenceEquals(g.Asset, guardAsset)) && library.ParsedAssetCount == 1);
        Check("Each NPC owns its own animation controller and renderer",
            guards.Select(g => g.Animation).Distinct().Count() == guards.Count && guards.Select(g => g.Renderer).Distinct().Count() == guards.Count);
        Check("Placeholder looks remain placeholders beside genuine ones", population.Characters.Where(c => c.Role == StoryNpcRole.Prisoner).All(c => c.IsPlaceholder && c.Asset == null));

        OnFootCharacter a = guards[0];
        OnFootCharacter b = guards[1];
        a.Update(0.25f);
        b.Update(0.25f);
        float spineA = NMatrixToAngle(a.Animation!.EvaluateLocalPose(false)[1]);
        float spineB = NMatrixToAngle(b.Animation!.EvaluateLocalPose(false)[1]);
        Check("Two NPCs on one clip have different clip times (staggered idles)", MathF.Abs(a.Animation.Time - b.Animation.Time) > 0.01f, $"{a.Animation.Time:0.000} vs {b.Animation.Time:0.000}");
        Check("Two NPCs on one clip evaluate different poses", MathF.Abs(spineA - spineB) > 0.001f, $"{spineA:0.0000} vs {spineB:0.0000}");
        float before = b.Animation.Time;
        a.Update(0.5f);
        Check("Advancing one NPC does not advance another", MathF.Abs(b.Animation.Time - before) < 0.00001f);
        a.Animation.SetState(CharacterAnimationState.WalkForward);
        Check("Changing one NPC's animation state does not change another's", b.Animation.State == CharacterAnimationState.Idle);

        // Placeholder instances are independent too (per-instance idle clock).
        List<OnFootCharacter> prisoners = population.Characters.Where(c => c.IsPlaceholder).ToList();
        Check("Placeholder NPCs keep independent idle clocks", prisoners.Select(p => p.AnimationTime).Distinct().Count() == prisoners.Count);
        Check("Placeholder diagnostics never claim a genuine model", prisoners.All(p => p.AnimationLabel.StartsWith("placeholder", StringComparison.Ordinal)));
        Matrix pw = prisoners[0].PlaceholderWorldMatrix;
        Check("Placeholder idle keeps the body grounded", MathF.Abs(Vector3.Transform(Vector3.Zero, pw).Y - prisoners[0].Position.Y) < 0.0001f);

        // Owner-requested Adam stand-in: NPCs whose own look is missing wear
        // the shared Adam asset, keep their identity, and are never reported
        // as their genuine role model. A genuine look still wins.
        CharacterAsset adamAsset = SyntheticAsset("prototype-adam");
        using DetentionPopulation standIns = new();
        standIns.Populate(scene, library, null, null, adamAsset);
        List<OnFootCharacter> missingLooks = standIns.Characters.Where(c => !c.Resolution.IsGenuine).ToList();
        List<OnFootCharacter> genuineGuards = standIns.Characters.Where(c => c.Resolution.IsGenuine).ToList();
        Check("Missing role models use the stand-in asset", missingLooks.Count > 0 && missingLooks.All(c => c.IsStandIn && !c.IsPlaceholder && !c.HasGenuineModel && ReferenceEquals(c.Asset, adamAsset)), $"{missingLooks.Count}");
        Check("A genuine role model wins over the stand-in", genuineGuards.Count > 0 && genuineGuards.All(c => c.HasGenuineModel && !c.IsStandIn && ReferenceEquals(c.Asset, guardAsset)));
        Check("Stand-ins keep their own id, role and faction", missingLooks.All(c => c.Id == c.Placement.NpcId && c.FactionId == StoryCharacterCatalog.FactionFor(c.Role)));
        Check("Stand-in diagnostics name the stand-in and the missing model", missingLooks.All(c => c.PresentationLabel.StartsWith("STAND-IN: Adam model (", StringComparison.Ordinal) && c.PresentationLabel.Contains(c.Resolution.Definition.DisplayName)), missingLooks[0].PresentationLabel);
        Check("Population counts separate genuine, stand-in and placeholder", standIns.GenuineCount == genuineGuards.Count && standIns.StandInCount == missingLooks.Count && standIns.PlaceholderCount == 0);
        Check("Stand-ins own independent controllers and renderers", missingLooks.Select(c => c.Animation).Distinct().Count() == missingLooks.Count && missingLooks.Select(c => c.Renderer).Distinct().Count() == missingLooks.Count);
        Check("Stand-ins do not parse another asset", library.ParsedAssetCount == 1);
        scene.Dispose();
    }

    // -------------------------------------------------------------- placement

    private void PlacementPlan()
    {
        DetentionFacilityScene scene = new();
        IReadOnlyList<StoryNpcPlacement> plan = DetentionPopulationPlan.Create(scene);
        IReadOnlyList<StoryNpcPlacement> again = DetentionPopulationPlan.Create(new DetentionFacilityScene());
        Check("NPC ids are unique", plan.Select(p => p.NpcId).Distinct().Count() == plan.Count, $"{plan.Count} placements");
        Check("NPC ids use the stable npc.<role>.<post> form", plan.All(p => p.NpcId.StartsWith("npc.", StringComparison.Ordinal) && p.NpcId.Count(c => c == '.') == 2));
        Check("Population plan is deterministic", plan.Select(p => (p.NpcId, p.Position, p.YawDegrees, p.DefinitionId)).SequenceEqual(again.Select(p => (p.NpcId, p.Position, p.YawDegrees, p.DefinitionId))));
        Check("Every STORY1 NPC marker is populated exactly once",
            scene.NpcMarkers.All(m => plan.Count(p => p.MarkerId == m.Id) == 1) && scene.NpcMarkers.All(m => plan.Any(p => p.NpcId == m.Id)), $"{scene.NpcMarkers.Count} markers");
        Check("Marker roles are preserved", plan.Where(p => p.MarkerId != null).All(p => StoryCharacterCatalog.RoleFromMarker(scene.NpcMarkers.First(m => m.Id == p.MarkerId).Role) == p.Role));
        Check("Liberty Navy roles carry the detention-staff faction", plan.Where(p => p.Role != StoryNpcRole.Prisoner).All(p => p.FactionId == StoryFactionIds.LibertyNavyDetention));
        Check("Prisoners carry the inmate faction", plan.Where(p => p.Role == StoryNpcRole.Prisoner).All(p => p.FactionId == StoryFactionIds.Inmates));
        Check("Security guards are the largest staff group", plan.Count(p => p.Role == StoryNpcRole.SecurityGuard) >= 6);
        Check("Prisoners populate cells, the common area and the mess hall",
            new[] { "lndf04.common", "lndf04.mess_hall" }.All(area => plan.Any(p => p.Role == StoryNpcRole.Prisoner && p.AreaId == area))
            && plan.Count(p => p.Role == StoryNpcRole.Prisoner && p.AreaId.StartsWith("lndf04.cellblock_a.cell_", StringComparison.Ordinal)) >= 4);
        Check("No NPC is placed in Adam's cell", plan.All(p => p.AreaId != DetentionFacilityScene.AdamCellAreaId));
        Check("Idle offsets are staggered", plan.Select(p => p.IdleOffsetSeconds).Distinct().Count() == plan.Count);

        IReadOnlyList<StoryPlacementIssue> issues = DetentionPopulation.Validate(scene, plan);
        Check("All placements pass validation (areas, floor, walls, furniture, doors, spacing)", issues.Count == 0, string.Join("; ", issues.Select(i => $"{i.NpcId}: {i.Problem}")));
        foreach (StoryNpcPlacement p in plan)
        {
            bool solid = scene.Geometry.OverlapsSolid(p.Position, OnFootCharacter.CollisionRadius, OnFootCharacter.Height, out string hit);
            Check($"{p.NpcId} stands clear of walls and furniture in {p.AreaId}", !solid && scene.AreaAt(p.Position)?.Id == p.AreaId && p.Position.Y == 0.0f, solid ? hit : FormatVector(p.Position));
        }
        scene.Dispose();
    }

    private void ValidatorRejectsBadPlacements()
    {
        DetentionFacilityScene scene = new();
        StoryNpcPlacement good = DetentionPopulationPlan.Create(scene).First(p => p.Role == StoryNpcRole.SecurityGuard);
        DetentionDoor gate = scene.Doors[DetentionFacilityScene.CellBlockGateId];
        StoryNpcPlacement[] bad =
        {
            good with { NpcId = "npc.test.in_wall", Position = new Vector3(-6.5f, 0, 12.0f), AreaId = "lndf04.cellblock_a.cell_a3" },
            good with { NpcId = "npc.test.on_table", Position = new Vector3(-5.5f, 0, 29.0f), AreaId = "lndf04.common" },
            good with { NpcId = "npc.test.floating", Position = new Vector3(0.0f, 0.6f, 20.0f), AreaId = "lndf04.cellblock_a" },
            good with { NpcId = "npc.test.doorway", Position = gate.InteractionPoint with { Y = 0 }, AreaId = scene.AreaAt(gate.InteractionPoint)?.Id ?? "(outside)" },
            good with { NpcId = "npc.test.outside", Position = new Vector3(80.0f, 0, 80.0f), AreaId = "lndf04.common" },
        };
        foreach (StoryNpcPlacement placement in bad)
        {
            IReadOnlyList<StoryPlacementIssue> issues = DetentionPopulation.Validate(scene, new[] { placement });
            Check($"Validator rejects {placement.NpcId}", issues.Count > 0, string.Join("; ", issues.Select(i => i.Problem)));
        }
        IReadOnlyList<StoryPlacementIssue> dup = DetentionPopulation.Validate(scene, new[] { good, good });
        Check("Validator rejects duplicate NPC ids", dup.Any(i => i.Problem == "duplicate NPC id"));
        scene.Dispose();
    }

    // --------------------------------------------------------- collision/nav

    private void NpcCollision()
    {
        DetentionFacilityScene scene = new();
        Vector3 npc = new(0.0f, 0.0f, 18.0f);
        scene.SetCharacterObstacles(new[] { new CharacterObstacle("npc.test.post", npc, OnFootCharacter.CollisionRadius, OnFootCharacter.Height) });
        float height = CapsuleControllerMath.StandingHeight;

        // Walk straight at the NPC in small steps: the capsule stops at contact.
        Vector3 p = new(0.0f, 0.0f, 15.0f);
        for (int i = 0; i < 200; i++) p = scene.ResolveMovement(p, p + new Vector3(0, 0, 0.05f), height, true, Vector3.Up, out _);
        float gap = Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(npc.X, npc.Z));
        Check("Walking into an NPC stops at contact distance", gap >= CapsuleControllerMath.Radius + OnFootCharacter.CollisionRadius - 0.06f && p.Z < npc.Z, $"gap {gap:0.000}");

        // Walk diagonally past: the capsule slides around and continues.
        Vector3 q = new(-0.3f, 0.0f, 15.0f);
        for (int i = 0; i < 300; i++) q = scene.ResolveMovement(q, q + new Vector3(0.004f, 0, 0.05f), height, true, Vector3.Up, out _);
        Check("Moving obliquely past an NPC slides around it", q.Z > npc.Z + 0.5f, FormatVector(q));

        // A capsule that starts overlapping (e.g. after a teleport) can always leave.
        Vector3 inside = npc + new Vector3(0.2f, 0, 0);
        Vector3 leave = scene.ResolveMovement(inside, inside + new Vector3(0.1f, 0, 0), height, true, Vector3.Up, out _);
        Check("A capsule overlapping an NPC is never trapped", leave.X > inside.X + 0.05f);

        // Jumping clear over an NPC is not blocked (obstacle height is respected).
        Vector3 high = new(0.0f, 2.2f, npc.Z - 0.7f);
        Vector3 over = scene.ResolveMovement(high, high + new Vector3(0, 0, 0.3f), height, false, Vector3.Up, out _);
        Check("NPC collision is limited to the NPC's height", over.Z > high.Z + 0.25f);

        scene.SetCharacterObstacles(Array.Empty<CharacterObstacle>());
        Vector3 free = scene.ResolveMovement(new Vector3(0, 0, 17.0f), new Vector3(0, 0, 18.0f), height, true, Vector3.Up, out _);
        Check("Clearing obstacles restores geometry-only movement", Vector3.Distance(free, new Vector3(0, 0, 18.0f)) < 0.0001f);
        scene.Dispose();
    }

    private void NavigationWithPopulation(string temp)
    {
        DetentionFacilityScene scene = new();
        using StoryCharacterAssetLibrary library = new(new[] { Path.Combine(temp, "nothing-here") });
        using DetentionPopulation population = new();

        // General population state (Adam's cell open), without and with NPCs.
        scene.ResetSession();
        scene.TryOperateDoor(DetentionFacilityScene.AdamCellDoorId, out _);
        scene.Update(10.0f);
        HashSet<string> baseline = ReachableAreas(scene, out int baseCells, out int baseLeaks, out _);
        population.Populate(scene, library);
        HashSet<string> withNpcs = ReachableAreas(scene, out int npcCells, out int npcLeaks, out HashSet<(int, int)> reachable);
        Check("NPCs do not cut off any area the prisoner can reach", baseline.SetEquals(withNpcs), $"{string.Join(",", baseline.Except(withNpcs))}");
        Check("NPC footprints remove only a small share of walkable space", npcCells >= baseCells * 0.95 && npcCells < baseCells, $"{baseCells} -> {npcCells} cells");
        Check("No reachable position leaks with NPCs present", npcLeaks == 0 && baseLeaks == 0);
        foreach (StationInteraction interaction in scene.BuildInteractions(_ => { }))
        {
            DetentionArea? area = scene.AreaAt(interaction.Position);
            if (area == null || !withNpcs.Contains(area.Id)) continue; // restricted side: covered by the override pass below
            Check($"Interaction {interaction.Id} stays reachable with NPCs present", IsNearReachable(reachable, scene.SpawnPosition, interaction.Position, interaction.Radius));
        }

        // Inspection override: every room still reachable with NPCs present.
        scene.InspectionOverride = true;
        scene.OpenAllDoorsImmediately();
        HashSet<string> all = ReachableAreas(scene, out _, out _, out HashSet<(int, int)> allReachable);
        string[] cutOff = scene.Areas.Select(a => a.Id).Where(id => !all.Contains(id)).ToArray();
        // Locked-cell prisoners stand inside cells the override opens; every area must still be reachable.
        Check("With the override every area remains reachable with NPCs present", cutOff.Length == 0, string.Join(",", cutOff));
        foreach (DetentionDoor door in scene.Doors.Values)
            Check($"Door {door.Id} is reachable with NPCs present", IsNearReachable(allReachable, scene.SpawnPosition, door.InteractionPoint, 1.2f));
        scene.Dispose();
    }

    // -------------------------------------------------------------- lifecycle

    private void Lifecycle(string temp)
    {
        DetentionFacilityScene scene = new();
        using StoryCharacterAssetLibrary library = new(new[] { Path.Combine(temp, "nothing-here") });
        DetentionPopulation population = new();
        Check("A new population is empty", !population.IsPopulated && scene.CharacterObstacles.Count == 0);
        population.Populate(scene, library);
        int count = population.Characters.Count;
        string[] ids = population.Characters.Select(c => c.Id).ToArray();
        Check("Facility entry populates every planned NPC", count == DetentionPopulationPlan.Create(scene).Count && scene.CharacterObstacles.Count == count, $"{count}");
        population.Populate(scene, library);
        Check("Re-populating (repeated initialisation) does not duplicate NPCs", population.Characters.Count == count && scene.CharacterObstacles.Count == count && population.PopulateCount == 2);
        population.Clear();
        Check("Facility exit removes every NPC and collision footprint", population.Characters.Count == 0 && scene.CharacterObstacles.Count == 0);
        population.Populate(scene, library);
        Check("Re-entry restores the same NPC identities in the same order", population.Characters.Select(c => c.Id).SequenceEqual(ids));
        Check("Re-entry restarts each NPC at its own idle offset", population.Characters.All(c => MathF.Abs(c.AnimationTime - c.Placement.IdleOffsetSeconds) < 0.0001f));
        population.Dispose();
        Check("Disposing the population releases the scene's NPC collision", scene.CharacterObstacles.Count == 0);

        DetentionFacilityScene other = new();
        using DetentionPopulation p2 = new();
        p2.Populate(other, library);
        Check("Populations are per scene (no shared static NPC state)", other.CharacterObstacles.Count == count && scene.CharacterObstacles.Count == 0);
        other.Dispose();
        scene.Dispose();
    }

    private void ReputationIsolation(string temp)
    {
        FactionManager factions = new();
        ReputationManager reputation = new(factions);
        Dictionary<string, float> before = factions.Factions.Keys.ToDictionary(id => id, reputation.GetStanding);
        DetentionFacilityScene scene = new();
        using StoryCharacterAssetLibrary library = new(new[] { Path.Combine(temp, "nothing-here") });
        using DetentionPopulation population = new();
        population.Populate(scene, library);
        population.Update(5.0f);
        population.Clear();
        Check("On-foot faction ids are not spaceflight faction ids",
            !factions.Factions.ContainsKey(StoryFactionIds.LibertyNavyDetention) && !factions.Factions.ContainsKey(StoryFactionIds.Inmates));
        Check("Populating guards and prisoners leaves spaceflight reputation unchanged",
            factions.Factions.Keys.All(id => MathF.Abs(reputation.GetStanding(id) - before[id]) < ReputationManager.Precision));
        Check("Unknown on-foot faction ids read as neutral standing, not hostile",
            !reputation.IsHostile(StoryFactionIds.LibertyNavyDetention) && !reputation.IsHostile(StoryFactionIds.Inmates));
        scene.Dispose();
    }

    private void GameplayPreservation(string temp)
    {
        DetentionFacilityScene scene = new();
        using StoryCharacterAssetLibrary library = new(new[] { Path.Combine(temp, "nothing-here") });
        using DetentionPopulation population = new();
        scene.ResetSession();
        population.Populate(scene, library);
        bool gateDenied = !scene.TryOperateDoor(DetentionFacilityScene.CellBlockGateId, out _);
        Check("Restricted doors still refuse the prisoner with NPCs present", gateDenied && !scene.InspectionOverride);
        bool cellOpens = scene.TryOperateDoor(DetentionFacilityScene.AdamCellDoorId, out _);
        Check("Adam's cell door still opens for the prisoner", cellOpens);
        Check("Population never enables the dev inspection override", !scene.InspectionOverride);
        Check("Adam's spawn is clear of every NPC", !scene.OverlapsCharacter(scene.SpawnPosition, CapsuleControllerMath.Radius + 0.3f, out string blocker), blocker);
        scene.ResetSession();
        Check("Session reset keeps the population's collision (population owns its lifecycle)", scene.CharacterObstacles.Count == population.Characters.Count);
        scene.Dispose();

        // The station bay is not an IInteriorEnvironment that gets NPC obstacles; it is untouched.
        Check("Story NPC collision is scoped to the detention scene", typeof(StationTestScene).GetMethod("SetCharacterObstacles") == null);
    }

    // ---------------------------------------------------- content dependencies

    private void ContentDependencies(string temp)
    {
        string? repo = ContentDependencyManifest.FindRepositoryRoot();
        Check("Repository root is discoverable for content checks", repo != null, repo ?? "not found");
        if (repo == null) return;
        ContentDependencyManifest manifest = ContentDependencyManifest.Load(Path.Combine(repo, ContentDependencyManifest.RelativePath));
        Check("Content dependency manifest parses", manifest.Entries.Count > 0, $"{manifest.Entries.Count} entries");
        Check("Manifest paths are unique", manifest.Entries.Select(e => e.Path.ToLowerInvariant()).Distinct().Count() == manifest.Entries.Count);
        Check("Every manifest entry records size, SHA-256 and provenance", manifest.Entries.All(e => e.Bytes > 0 && e.Sha256.Length == 64 && !string.IsNullOrWhiteSpace(e.Provenance)));

        IReadOnlyList<string> builds = ContentDependencyManifest.ReadMgcbBuildEntries(Path.Combine(repo, "Content", "Content.mgcb"));
        List<string> unexplained = builds
            .Where(b => !File.Exists(Path.Combine(repo, "Content", b)) && !manifest.Entries.Any(e => e.Required && string.Equals(e.MgcbEntry, b, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        Check("Every Content.mgcb source is present or declared as an external dependency", unexplained.Count == 0, string.Join(",", unexplained));
        Check("Every required external dependency names its Content.mgcb entry",
            manifest.Entries.Where(e => e.Required).All(e => builds.Any(b => string.Equals(b, e.MgcbEntry, StringComparison.OrdinalIgnoreCase))));

        ContentDependencyReport report = manifest.Verify(repo);
        foreach (ContentDependencyStatus status in report.Statuses.Where(s => s.Entry.Required))
            Check($"Required external content {status.Entry.Path}: {status.State}", status.State != ContentDependencyState.HashMismatch,
                status.State == ContentDependencyState.Missing ? "missing (restore with tools/content/Restore-ContentDependencies.ps1)" : status.Detail);

        // Reporting behaviour against a controlled staging directory.
        string staging = Path.Combine(temp, "staging");
        Directory.CreateDirectory(staging);
        ContentDependencyReport empty = manifest.Verify(staging);
        Check("Missing required content is reported, not ignored", empty.MissingRequired.Count == manifest.Entries.Count(e => e.Required));
        ContentDependencyEntry first = manifest.Entries.First(e => e.Required);
        string wrong = Path.Combine(staging, first.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(wrong)!);
        File.WriteAllBytes(wrong, new byte[] { 0x42 });
        ContentDependencyReport mismatch = manifest.Verify(staging);
        Check("A file with the wrong content is reported as a hash mismatch", mismatch.Statuses.Any(s => s.Entry == first && s.State == ContentDependencyState.HashMismatch));
    }

    // ------------------------------------------------------------- helpers

    private static CharacterGltfAsset SyntheticModel()
    {
        CharacterGltfNode Node(string name, int parent, float y) => new()
        {
            Name = name, ParentIndex = parent, MeshIndex = -1, SkinIndex = -1,
            Translation = new NVector3(0, y, 0), Rotation = NQuaternion.Identity, Scale = NVector3.One,
        };
        List<CharacterGltfNode> nodes = new() { Node("mixamorig:Hips", -1, 1.0f), Node("mixamorig:Spine", 0, 0.1f), Node("mixamorig:Head", 1, 0.6f) };
        CharacterGltfVertex V(float x, float y, float z) => new(new NVector3(x, y, z), new NVector3(0, 0, 1), NVector2.Zero, new NVector4(1, 0, 0, 0), new NVector4(1, 0, 0, 0));
        return new CharacterGltfAsset
        {
            SourcePath = "(synthetic STORY2 smoke skeleton)",
            Nodes = nodes,
            Primitives = new List<CharacterGltfPrimitive> { new() { Vertices = new[] { V(-0.2f, 0, 0), V(0.2f, 0, 0), V(0, 1.8f, 0) }, Indices = new[] { 0, 1, 2 }, MaterialIndex = 0 } },
            Materials = new List<CharacterGltfMaterial> { new() { BaseColor = NVector4.One, TextureIndex = -1 } },
            ImageBytes = new List<byte[]?>(),
            Skin = new CharacterGltfSkin { JointNodeIndices = new[] { 0, 1, 2 }, InverseBindMatrices = new[] { NMatrix.Identity, NMatrix.Identity, NMatrix.Identity } },
        };
    }

    private static CharacterGltfAnimationClip SyntheticClip(int nodeIndex, string nodeName, float phase)
    {
        float[] times = { 0.0f, 1.0f, 2.0f };
        NQuaternion[] values =
        {
            NQuaternion.CreateFromYawPitchRoll(phase, 0, 0),
            NQuaternion.CreateFromYawPitchRoll(phase + 0.6f, 0, 0),
            NQuaternion.CreateFromYawPitchRoll(phase, 0, 0),
        };
        Dictionary<int, CharacterGltfNodeCurves> curves = new()
        {
            [nodeIndex] = new CharacterGltfNodeCurves { Rotation = new CharacterGltfCurve<NQuaternion>(times, values, false, NQuaternion.Slerp) },
        };
        return new CharacterGltfAnimationClip("SyntheticIdle", 2.0f, curves, new Dictionary<int, string> { [nodeIndex] = nodeName });
    }

    private static CharacterAsset SyntheticAsset(string id)
    {
        CharacterGltfAsset model = SyntheticModel();
        Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?> clips = new()
        {
            [CharacterAnimationState.Idle] = SyntheticClip(1, "mixamorig:Spine", 0.0f),
        };
        return new CharacterAsset(id, model, clips, CharacterModelConfiguration.AdamMixamo);
    }

    private static float NMatrixToAngle(NMatrix m) => MathF.Atan2(m.M13, m.M11);

    private static string FormatVector(Vector3 v) => FormattableString.Invariant($"({v.X:0.00}, {v.Y:0.00}, {v.Z:0.00})");

    private static HashSet<string> ReachableAreas(DetentionFacilityScene scene, out int cells, out int leaks, out HashSet<(int, int)> visited)
    {
        visited = new HashSet<(int, int)>();
        HashSet<string> areas = new(StringComparer.Ordinal);
        leaks = 0;
        Vector3 origin = scene.SpawnPosition;
        Queue<(int, int)> queue = new();
        queue.Enqueue((0, 0));
        visited.Add((0, 0));
        (int dx, int dz)[] neighbours = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        float height = CapsuleControllerMath.StandingHeight;
        while (queue.Count > 0)
        {
            (int ix, int iz) = queue.Dequeue();
            Vector3 position = origin + new Vector3(ix * Step, 0, iz * Step);
            DetentionArea? area = scene.AreaAt(position);
            if (area == null || scene.IsOutOfBounds(position) || !scene.GetGround(position).Found) leaks++;
            else areas.Add(area.Id);
            if (visited.Count > 200_000) break;
            foreach ((int dx, int dz) in neighbours)
            {
                (int, int) key = (ix + dx, iz + dz);
                if (visited.Contains(key)) continue;
                Vector3 desired = origin + new Vector3(key.Item1 * Step, 0, key.Item2 * Step);
                Vector3 current = position;
                bool blocked = false;
                for (int s = 1; s <= 3 && !blocked; s++)
                {
                    Vector3 next = Vector3.Lerp(position, desired, s / 3.0f);
                    Vector3 resolved = scene.ResolveMovement(current, next, height, true, Vector3.Up, out _);
                    if (Vector3.DistanceSquared(resolved, next) > 0.0001f) blocked = true;
                    current = resolved;
                }
                if (blocked) continue;
                visited.Add(key);
                queue.Enqueue(key);
            }
        }
        cells = visited.Count;
        return areas;
    }

    private static bool IsNearReachable(HashSet<(int, int)> reachable, Vector3 origin, Vector3 position, float radius)
    {
        int range = (int)MathF.Ceiling(radius / Step);
        int cx = (int)MathF.Round((position.X - origin.X) / Step);
        int cz = (int)MathF.Round((position.Z - origin.Z) / Step);
        for (int dx = -range; dx <= range; dx++)
            for (int dz = -range; dz <= range; dz++)
            {
                if (!reachable.Contains((cx + dx, cz + dz))) continue;
                Vector3 p = origin + new Vector3((cx + dx) * Step, 0, (cz + dz) * Step);
                if (Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(position.X, position.Z)) <= radius + Step) return true;
            }
        return false;
    }
}
