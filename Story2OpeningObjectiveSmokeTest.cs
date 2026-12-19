#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>
/// STORY2 opening objective ("Settling In") headless coverage: objective
/// transitions driven only by interactions, background vs interactive NPCs,
/// access restrictions and the dev override, the story save slot (round trip,
/// atomic write, newer-version and corrupt files), duplicate-reward
/// prevention, conservative repair of inconsistent saves, facing-aware target
/// selection on the real facility layout, interaction lifecycle, and the
/// ALEX/SWAT character mapping. No graphics device is used.
/// </summary>
internal sealed class Story2OpeningObjectiveSmokeTest
{
    private const string Tag = "[STORY2 OBJECTIVE SMOKE]";
    private int _passed;
    private int _failed;

    public (int Passed, int Failed) Run()
    {
        Console.WriteLine($"{Tag} Starting");
        string temp = Path.Combine(Path.GetTempPath(), $"roguelancer_story2_objective_{Environment.ProcessId}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            FreshState();
            Transitions();
            AccessRestrictions();
            Persistence(temp);
            Repair();
            NewerAndCorruptSaves(temp);
            Targeting();
            InteractionsOnRealLayout(temp);
            CharacterMapping(temp);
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

    private static string Photo => StoryOpeningIds.PhotoItemId;

    // ------------------------------------------------------------ objective

    private void FreshState()
    {
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        Check("A new opening starts at 'talk to Kell' (step 1/3)", o.Step == StoryOpeningStep.TalkToNeighbour && o.StepNumber == 1 && !o.IsComplete);
        Check("The holo-photo starts in locker A-3, one copy, locker sealed",
            o.LocationOf(Photo) == StoryOpeningIds.LockerLocation && o.CopiesOf(Photo) == 1 && !o.LockerReleased);
        Check("The first target is Kell", o.TargetId == StoryOpeningIds.NeighbourNpcId);
        Check("Exactly four characters are interactive", StoryOpeningObjective.InteractiveNpcNames.Count == 4);
        bool ascii = StoryOpeningObjective.InteractiveNpcNames.Values.Concat(new[] { o.StepText, StoryOpeningIds.ObjectiveTitle, StoryOpeningIds.PhotoItemName }).All(t => t.All(c => c < 128));
        Check("Objective and name text is ASCII (the HUD font has no fallback glyph)", ascii);
    }

    private void Transitions()
    {
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        StoryInteractionResult sealedLocker = o.UseLocker();
        Check("The sealed locker grants nothing and does not advance",
            !sealedLocker.ProgressChanged && o.Step == StoryOpeningStep.TalkToNeighbour && o.LocationOf(Photo) == StoryOpeningIds.LockerLocation && sealedLocker.Line.Contains("seal"));

        StoryInteractionResult earlyGuard = o.Talk(StoryOpeningIds.BlockGuardNpcId);
        Check("Talking to the guard first does not release the locker", !earlyGuard.ProgressChanged && !o.LockerReleased && o.Step == StoryOpeningStep.TalkToNeighbour, earlyGuard.Display);

        StoryInteractionResult background = o.Talk("npc.medical.orderly");
        Check("Background characters produce no dialogue or progress", background.Line.Length == 0 && !background.ProgressChanged && o.Revision == 0);

        StoryInteractionResult warden = o.Talk(StoryOpeningIds.WardenNpcId);
        StoryInteractionResult warden2 = o.Talk(StoryOpeningIds.WardenNpcId);
        Check("Atmosphere characters cycle lines without progress", warden.Line != warden2.Line && !warden.ProgressChanged && o.Revision == 0, warden.Display);

        StoryInteractionResult kell = o.Talk(StoryOpeningIds.NeighbourNpcId);
        Check("Kell explains the locker and advances to step 2", kell.ProgressChanged && o.Step == StoryOpeningStep.AskGuardToReleaseLocker && kell.Line.Contains("Reyes") && o.Revision == 1, kell.Display);
        StoryInteractionResult kellAgain = o.Talk(StoryOpeningIds.NeighbourNpcId);
        Check("Repeating Kell does not skip ahead", !kellAgain.ProgressChanged && o.Step == StoryOpeningStep.AskGuardToReleaseLocker && o.Revision == 1);
        Check("Step 2 targets the block guard", o.TargetId == StoryOpeningIds.BlockGuardNpcId);

        StoryInteractionResult stillSealed = o.UseLocker();
        Check("The locker stays sealed until the guard releases it", !stillSealed.ProgressChanged && !o.LockerReleased);

        StoryInteractionResult guard = o.Talk(StoryOpeningIds.BlockGuardNpcId);
        Check("The guard releases the locker and advances to step 3", guard.ProgressChanged && o.LockerReleased && o.Step == StoryOpeningStep.CollectEffects && o.Revision == 2, guard.Display);
        Check("Step 3 targets the locker", o.TargetId == StoryOpeningIds.LockerInteractionId);
        Check("Releasing the locker moves no item", o.LocationOf(Photo) == StoryOpeningIds.LockerLocation);

        StoryInteractionResult collect = o.UseLocker();
        Check("Opening the released locker completes the objective", collect.ProgressChanged && collect.ObjectiveCompleted && o.IsComplete && o.TargetId == null, collect.Display);
        Check("The holo-photo moved to Adam: exactly one copy, reward recorded",
            o.LocationOf(Photo) == StoryOpeningIds.AdamLocation && o.CopiesOf(Photo) == 1 && o.WasRewardGranted(StoryOpeningIds.PhotoRewardId));
        int revision = o.Revision;
        StoryInteractionResult again = o.UseLocker();
        Check("Opening the locker again grants nothing", !again.ProgressChanged && o.CopiesOf(Photo) == 1 && o.Revision == revision, again.Display);
        o.Talk(StoryOpeningIds.NeighbourNpcId);
        o.Talk(StoryOpeningIds.BlockGuardNpcId);
        Check("Completed progress never regresses through dialogue", o.IsComplete && o.Revision == revision);
        StoryInteractionResult hook = o.Talk(StoryOpeningIds.NeighbourNpcId);
        StoryInteractionResult hook2 = o.Talk(StoryOpeningIds.NeighbourNpcId);
        Check("After completion Kell points toward escape planning", (hook.Line + hook2.Line).Contains("leaving"), hook2.Display);

        o.ResetTransientState();
        Check("Resetting transient state keeps persistent progress", o.IsComplete && o.CopiesOf(Photo) == 1);
    }

    private void AccessRestrictions()
    {
        DetentionFacilityScene scene = new();
        scene.ResetSession();
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        scene.InspectionOverride = true;
        o.UseLocker();
        Check("The dev inspection override does not unseal the locker", !o.LockerReleased && o.LocationOf(Photo) == StoryOpeningIds.LockerLocation);
        scene.InspectionOverride = false;
        o.Talk(StoryOpeningIds.NeighbourNpcId);
        o.Talk(StoryOpeningIds.BlockGuardNpcId);
        o.UseLocker();
        string[] restricted = scene.Doors.Values.Where(d => d.Restricted).Select(d => d.Id).ToArray();
        bool allRefused = restricted.All(id =>
        {
            bool wasOpen = scene.GetDoorController(id).State != StationDoorState.Closed;
            return wasOpen || !scene.TryOperateDoor(id, out _);
        });
        Check("Completing the objective leaves every closed restricted door locked", o.IsComplete && allRefused, $"{restricted.Length} restricted doors");
        Check("Adam's own cell door still opens normally", scene.TryOperateDoor(DetentionFacilityScene.AdamCellDoorId, out _));
    }

    // ------------------------------------------------------------ persistence

    private void Persistence(string temp)
    {
        string path = Path.Combine(temp, "saves", "story_save.json");
        StoryProgressStore store = new(path);
        Check("The story save is its own slot, separate from the open-world save",
            Path.GetFileName(StoryProgressStore.GetDefaultPath()) == "story_save.json"
            && !string.Equals(StoryProgressStore.GetDefaultPath(), SaveGameManager.GetDefaultSavePath(), StringComparison.OrdinalIgnoreCase)
            && Path.GetDirectoryName(StoryProgressStore.GetDefaultPath()) == Path.GetDirectoryName(SaveGameManager.GetDefaultSavePath()));
        Check("A missing story save loads as NotFound", store.TryLoad(out _, out _) == StoryProgressLoadStatus.NotFound);

        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        bool everyStepRoundTrips = true;
        string detail = string.Empty;
        void RoundTrip()
        {
            List<string> warnings = new();
            bool saved = store.TrySave(o.ToData(), out string failure);
            StoryProgressLoadStatus status = new StoryProgressStore(path).TryLoad(out StoryProgressData? data, out _);
            StoryOpeningObjective loaded = StoryOpeningObjective.FromData(data, warnings);
            bool same = saved && status == StoryProgressLoadStatus.Loaded && warnings.Count == 0 && loaded.Step == o.Step && loaded.LockerReleased == o.LockerReleased
                        && loaded.LocationOf(Photo) == o.LocationOf(Photo) && loaded.CopiesOf(Photo) == 1;
            if (!same) { everyStepRoundTrips = false; detail += $"{o.Step}: {failure}{string.Join(",", warnings)} "; }
        }
        RoundTrip();
        o.Talk(StoryOpeningIds.NeighbourNpcId); RoundTrip();
        o.Talk(StoryOpeningIds.BlockGuardNpcId); RoundTrip();
        o.UseLocker(); RoundTrip();
        Check("Every objective step survives save and load", everyStepRoundTrips, detail);
        Check("Saving leaves no temporary files", Directory.GetFiles(Path.GetDirectoryName(path)!).All(f => !f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)));
        string json = File.ReadAllText(path);
        Check("The save uses the versioned snake_case schema", json.Contains("\"schema_version\": 1") && json.Contains("\"objective_step\": \"Completed\"") && json.Contains("\"granted_rewards\""));

        StoryOpeningObjective reloaded = StoryOpeningObjective.FromData(LoadData(path), new List<string>());
        reloaded.UseLocker();
        reloaded.Talk(StoryOpeningIds.NeighbourNpcId);
        reloaded.Talk(StoryOpeningIds.BlockGuardNpcId);
        Check("A loaded completed save never grants the reward twice or resets", reloaded.IsComplete && reloaded.CopiesOf(Photo) == 1 && reloaded.Revision == 0);
        store.TrySave(reloaded.ToData(), out _);
        StoryOpeningObjective twice = StoryOpeningObjective.FromData(LoadData(path), new List<string>());
        Check("Save -> load -> save -> load keeps one copy", twice.CopiesOf(Photo) == 1 && twice.LocationOf(Photo) == StoryOpeningIds.AdamLocation);

        // A mid-objective save resumes where it left off.
        StoryOpeningObjective mid = StoryOpeningObjective.CreateNew();
        mid.Talk(StoryOpeningIds.NeighbourNpcId);
        store.TrySave(mid.ToData(), out _);
        StoryOpeningObjective resumed = StoryOpeningObjective.FromData(LoadData(path), new List<string>());
        Check("A mid-objective save resumes at the same step with the item still in the locker",
            resumed.Step == StoryOpeningStep.AskGuardToReleaseLocker && resumed.LocationOf(Photo) == StoryOpeningIds.LockerLocation);
        Check("Story saves do not alter the open-world save data model", typeof(SaveGameData).GetProperties().All(p => !p.Name.Contains("Story", StringComparison.OrdinalIgnoreCase)));
    }

    private static StoryProgressData? LoadData(string path)
    {
        new StoryProgressStore(path).TryLoad(out StoryProgressData? data, out _);
        return data;
    }

    private void Repair()
    {
        StoryProgressData Data(string step, params (string Item, string Location)[] items) => new()
        {
            ObjectiveStep = step,
            Possessions = items.Select(i => new StoryPossessionData { ItemId = i.Item, Location = i.Location }).ToList(),
        };

        List<string> w = new();
        StoryOpeningObjective dup = StoryOpeningObjective.FromData(Data("CollectEffects", (Photo, StoryOpeningIds.LockerLocation), (Photo, StoryOpeningIds.AdamLocation)), w);
        Check("A duplicated item is reduced to one copy, kept with Adam, and the objective is completed",
            dup.CopiesOf(Photo) == 1 && dup.LocationOf(Photo) == StoryOpeningIds.AdamLocation && dup.IsComplete && w.Count > 0, string.Join("; ", w));
        dup.UseLocker();
        Check("A repaired duplicate cannot be collected again", dup.CopiesOf(Photo) == 1);

        w.Clear();
        StoryOpeningObjective lost = StoryOpeningObjective.FromData(Data("Completed"), w);
        Check("A completed save missing the item restores it to Adam (no loss)", lost.CopiesOf(Photo) == 1 && lost.LocationOf(Photo) == StoryOpeningIds.AdamLocation, string.Join("; ", w));

        w.Clear();
        StoryOpeningObjective granted = StoryOpeningObjective.FromData(new StoryProgressData { ObjectiveStep = "TalkToNeighbour", GrantedRewards = { StoryOpeningIds.PhotoRewardId }, Possessions = { new() { ItemId = Photo, Location = StoryOpeningIds.LockerLocation } } }, w);
        Check("A recorded reward grant keeps the objective complete and the item with Adam", granted.IsComplete && granted.LocationOf(Photo) == StoryOpeningIds.AdamLocation && granted.CopiesOf(Photo) == 1);

        w.Clear();
        StoryOpeningObjective fresh = StoryOpeningObjective.FromData(Data("TalkToNeighbour"), w);
        Check("A fresh save missing the item puts it in the locker", fresh.LocationOf(Photo) == StoryOpeningIds.LockerLocation && fresh.CopiesOf(Photo) == 1 && !fresh.IsComplete);

        w.Clear();
        StoryOpeningObjective unknown = StoryOpeningObjective.FromData(Data("EscapedAlready", (Photo, StoryOpeningIds.LockerLocation)), w);
        Check("An unknown step falls back to the first step with a warning", unknown.Step == StoryOpeningStep.TalkToNeighbour && w.Count == 1, string.Join("; ", w));

        w.Clear();
        StoryOpeningObjective released = StoryOpeningObjective.FromData(new StoryProgressData { ObjectiveStep = "TalkToNeighbour", Flags = { StoryOpeningIds.LockerReleasedFlag } }, w);
        Check("A released locker flag resumes at collecting effects", released.Step == StoryOpeningStep.CollectEffects && released.LocationOf(Photo) == StoryOpeningIds.LockerLocation);

        w.Clear();
        StoryOpeningObjective future = StoryOpeningObjective.FromData(Data("AskGuardToReleaseLocker", (Photo, StoryOpeningIds.LockerLocation), ("story.item.future_thing", "story.storage.somewhere")), w);
        Check("Items this build does not know are preserved", future.LocationOf("story.item.future_thing") == "story.storage.somewhere" && future.Possessions.Count == 2);

        w.Clear();
        StoryOpeningObjective nulls = StoryOpeningObjective.FromData(new StoryProgressData { ObjectiveStep = "AskGuardToReleaseLocker", Flags = null!, Possessions = null!, GrantedRewards = null!, CompletedObjectives = null! }, w);
        Check("Null lists in a hand-edited save are tolerated", nulls.Step == StoryOpeningStep.AskGuardToReleaseLocker && nulls.CopiesOf(Photo) == 1);
    }

    private void NewerAndCorruptSaves(string temp)
    {
        string newer = Path.Combine(temp, "newer", "story_save.json");
        Directory.CreateDirectory(Path.GetDirectoryName(newer)!);
        string newerJson = "{ \"schema_version\": 99, \"objective_step\": \"Completed\" }";
        File.WriteAllText(newer, newerJson);
        StoryProgressStore newerStore = new(newer);
        StoryProgressLoadStatus newerStatus = newerStore.TryLoad(out StoryProgressData? newerData, out string newerDetail);
        bool refused = !newerStore.TrySave(StoryOpeningObjective.CreateNew().ToData(), out _);
        Check("A newer-version story save is not loaded and never overwritten",
            newerStatus == StoryProgressLoadStatus.NewerVersion && newerData == null && newerStore.IsReadOnly && refused && File.ReadAllText(newer) == newerJson, newerDetail);

        string corrupt = Path.Combine(temp, "corrupt", "story_save.json");
        Directory.CreateDirectory(Path.GetDirectoryName(corrupt)!);
        File.WriteAllText(corrupt, "{ not json");
        StoryProgressStore corruptStore = new(corrupt);
        StoryProgressLoadStatus corruptStatus = corruptStore.TryLoad(out _, out string corruptDetail);
        Check("A corrupt story save is reported and a copy is preserved before a fresh start",
            corruptStatus == StoryProgressLoadStatus.Corrupt && corruptStore.PreservedCorruptPath != null && File.Exists(corruptStore.PreservedCorruptPath)
            && File.ReadAllText(corruptStore.PreservedCorruptPath) == "{ not json" && !corruptStore.IsReadOnly, corruptDetail);
        Check("After preserving a corrupt save, new progress can be saved", corruptStore.TrySave(StoryOpeningObjective.CreateNew().ToData(), out _) && LoadData(corrupt) != null);
    }

    // ------------------------------------------------------------ targeting and interactions

    private void Targeting()
    {
        StationInteraction door = new("door", new Vector3(1.0f, 0, 0.3f), 1.7f, "door", "e", () => { });
        StationInteraction npc = new("npc", new Vector3(2.0f, 0, -0.2f), 2.4f, "npc", "e", () => { });
        List<StationInteraction> both = new() { door, npc };
        Vector3 towardNpc = Vector3.Normalize(new Vector3(2.0f, 0, -0.2f));
        Check("The nearest-only station rule would pick the closer door (why STORY2 needs look targeting)",
            StationInteractionResolver.FindNearest(both, Vector3.Zero, towardNpc)?.Id == "door");
        Check("Looking at the character selects the character", StoryInteractionTargeting.FindTarget(both, Vector3.Zero, towardNpc)?.Id == "npc");
        Check("Looking at the door selects the door", StoryInteractionTargeting.FindTarget(both, Vector3.Zero, Vector3.Normalize(new Vector3(1.0f, 0, 0.3f)))?.Id == "door");
        Check("Looking away from both falls back to the nearest in range", StoryInteractionTargeting.FindTarget(both, Vector3.Zero, new Vector3(0, 0, 1))?.Id == "door");
        Check("Nothing in range selects nothing", StoryInteractionTargeting.FindTarget(both, new Vector3(20, 0, 20), towardNpc) == null);
    }

    private void InteractionsOnRealLayout(string temp)
    {
        DetentionFacilityScene scene = new();
        scene.ResetSession();
        string root = Path.Combine(temp, "no-characters");
        Directory.CreateDirectory(root);
        using StoryCharacterAssetLibrary library = new(new[] { root });
        using DetentionPopulation population = new();
        population.Populate(scene, library);
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        List<StoryInteractionResult> results = new();
        List<StationInteraction> sceneInteractions = scene.BuildInteractions(_ => { });
        List<StationInteraction> interactions = StoryOpeningInteractions.Build(sceneInteractions, population.Characters, o, results.Add);

        Check("Every interactive character exists in the population", StoryOpeningObjective.InteractiveNpcNames.Keys.All(id => population.Find(id) != null));
        List<string> npcIds = interactions.Where(i => i.Id.StartsWith("npc.", StringComparison.Ordinal)).Select(i => i.Id).ToList();
        Check("Only the interactive characters get a talk interaction", npcIds.Count == 4 && npcIds.All(StoryOpeningObjective.IsInteractive), string.Join(",", npcIds));
        Check("The STORY1 locker interaction is replaced, not duplicated",
            interactions.Count(i => i.Id == StoryOpeningIds.LockerInteractionId) == 1 && interactions.Count == sceneInteractions.Count + 4);
        Check("Interactive characters stand in prisoner-accessible areas",
            StoryOpeningObjective.InteractiveNpcNames.Keys.All(id => scene.AreaAt(population.Find(id)!.Position)?.PrisonerAccessible == true));

        // Real stand spots used by the runtime walkthrough; each must be clear of geometry and NPCs.
        (string Expect, Vector3 Stand, Vector3 Look)[] spots =
        {
            (StoryOpeningIds.LockerInteractionId, new Vector3(-4.7f, 0, 13.35f), new Vector3(-5.6f, 0, 13.4f)),
            (StoryOpeningIds.NeighbourNpcId, new Vector3(1.9f, 0, 8.6f), population.Find(StoryOpeningIds.NeighbourNpcId)!.Position),
            (StoryOpeningIds.BlockGuardNpcId, new Vector3(0.0f, 0, 16.0f), population.Find(StoryOpeningIds.BlockGuardNpcId)!.Position),
            (StoryOpeningIds.WardenNpcId, new Vector3(-1.2f, 0, 24.9f), population.Find(StoryOpeningIds.WardenNpcId)!.Position),
            (StoryOpeningIds.GossipNpcId, new Vector3(-6.9f, 0, 27.3f), population.Find(StoryOpeningIds.GossipNpcId)!.Position),
        };
        foreach (var spot in spots)
        {
            bool clear = !scene.Geometry.OverlapsSolid(spot.Stand, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out string hit)
                         && !scene.OverlapsCharacter(spot.Stand, CapsuleControllerMath.Radius, out string npcHit);
            Vector3 look = spot.Look - spot.Stand;
            look.Y = 0;
            StationInteraction? target = StoryInteractionTargeting.FindTarget(interactions, spot.Stand, Vector3.Normalize(look));
            Check($"Standing clear and looking selects {spot.Expect}", clear && target?.Id == spot.Expect, $"target {target?.Id ?? "none"}");
        }

        // Play the objective through the interaction actions themselves.
        void PressAt(int spotIndex)
        {
            Vector3 look = spots[spotIndex].Look - spots[spotIndex].Stand;
            look.Y = 0;
            StoryInteractionTargeting.FindTarget(interactions, spots[spotIndex].Stand, Vector3.Normalize(look))?.Action();
            interactions = StoryOpeningInteractions.Build(sceneInteractions, population.Characters, o, results.Add); // rebuilt after each result, as the game does
        }
        PressAt(0);
        Check("Pressing E at the sealed locker reports the seal", o.Step == StoryOpeningStep.TalkToNeighbour && results.Last().Line.Contains("seal"));
        PressAt(1);
        PressAt(2);
        Check("After the guard, the locker prompt offers to open it",
            interactions.First(i => i.Id == StoryOpeningIds.LockerInteractionId).ActionLabel == "Press E to open");
        PressAt(0);
        Check("The objective completes through real interactions", o.IsComplete && o.CopiesOf(Photo) == 1 && results.Count(r => r.ProgressChanged) == 3);
        Check("After completion the locker prompt only inspects", interactions.First(i => i.Id == StoryOpeningIds.LockerInteractionId).ActionLabel == "Press E to inspect");
        PressAt(0);
        Check("A second press at the locker adds no progress", results.Count(r => r.ProgressChanged) == 3 && o.CopiesOf(Photo) == 1);

        // Exit/re-entry lifecycle: no population, no talk interactions; rebuilding never duplicates.
        population.Clear();
        List<StationInteraction> afterExit = StoryOpeningInteractions.Build(sceneInteractions, population.Characters, o, results.Add);
        Check("With the population cleared no talk interactions remain", afterExit.All(i => !i.Id.StartsWith("npc.", StringComparison.Ordinal)));
        population.Populate(scene, library);
        List<StationInteraction> reentry = StoryOpeningInteractions.Build(scene.BuildInteractions(_ => { }), population.Characters, o, results.Add);
        Check("Re-entry rebuilds the same interaction set without duplicates", reentry.Select(i => i.Id).Distinct().Count() == reentry.Count && reentry.Count == interactions.Count);

        StoryNpcPlacement warden = DetentionPopulationPlan.Create(scene).First(p => p.NpcId == StoryOpeningIds.WardenNpcId);
        Check("The warden is an officer in the common area", warden.Role == StoryNpcRole.NavyOfficer && warden.AreaId == "lndf04.common" && warden.DefinitionId == StoryCharacterCatalog.NavyOfficerId);
    }

    // ------------------------------------------------------------ characters

    private void CharacterMapping(string temp)
    {
        StoryCharacterDefinition guard = StoryCharacterCatalog.Get(StoryCharacterCatalog.SecurityGuardId);
        StoryCharacterDefinition armored = StoryCharacterCatalog.Get(StoryCharacterCatalog.ArmoredResponseId);
        StoryCharacterDefinition officer = StoryCharacterCatalog.Get(StoryCharacterCatalog.NavyOfficerId);
        Check("Security guards and armoured response wear the SWAT model and share one asset key",
            guard.Folder == "Swat" && guard.ModelFile == "SwatWalking.glb" && guard.ClipFiles[CharacterAnimationState.Idle] == "SwatIdle.glb"
            && armored.ModelRelativePath == guard.ModelRelativePath && guard.AssetKey == armored.AssetKey && guard.AssetKey == StoryCharacterCatalog.SwatAssetKey);
        Check("Officers wear the Alex model", officer.Folder == "Alex" && officer.ModelFile == "AlexWalking.glb" && officer.ClipFiles[CharacterAnimationState.Idle] == "AlexIdle.glb" && officer.AssetKey == StoryCharacterCatalog.AlexAssetKey);
        Check("SWAT and Alex models carry their walk clip (Adam's convention)", guard.ModelCarriesWalkClip && officer.ModelCarriesWalkClip);
        Check("Prisoner, maintenance and medical looks are unchanged (Adam stand-in until their own models exist)",
            new[] { StoryCharacterCatalog.PrisonerAId, StoryCharacterCatalog.PrisonerBId, StoryCharacterCatalog.MaintenanceId, StoryCharacterCatalog.MedicalId }
                .All(id => StoryCharacterCatalog.Get(id).AssetKey == id && StoryCharacterCatalog.Get(id).Folder.StartsWith("Story/", StringComparison.Ordinal)));

        string root = Path.Combine(temp, "missing-swat");
        Directory.CreateDirectory(root);
        using StoryCharacterAssetLibrary library = new(new[] { root });
        StoryCharacterResolution g = library.Resolve(StoryCharacterCatalog.SecurityGuardId);
        StoryCharacterResolution a = library.Resolve(StoryCharacterCatalog.ArmoredResponseId);
        Check("Roles sharing the SWAT files share one resolution check but keep their own definition",
            g.Status == a.Status && g.Definition.DefinitionId != a.Definition.DefinitionId && a.Definition.DefinitionId == StoryCharacterCatalog.ArmoredResponseId);
    }
}
