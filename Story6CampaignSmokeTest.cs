#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.Xna.Framework.Input;

namespace Roguelancer;

/// <summary>
/// STORY6 headless coverage: menu availability and confirmation, named
/// checkpoints and their round trip, New and its backup, older, damaged,
/// unsupported and locked saves, and the boundary between the campaign and an
/// escape attempt. No graphics device is used.
/// </summary>
internal sealed class Story6CampaignSmokeTest
{
    private const string Tag = "[STORY6 SMOKE]";

    /// <summary>What the STORY5 build (b0cd094) writes after a lost fight: no checkpoint id.</summary>
    private const string Story5CompletedSave = """
        {
          "schema_version": 1,
          "campaign_id": "story.campaign.adam",
          "objective_id": "story2.objective.settling_in",
          "objective_step": "Completed",
          "completed_objectives": [ "story2.objective.settling_in", "story3.objective.whispers_of_escape", "story4.objective.everything_has_a_price", "story5.objective.drays_toll" ],
          "flags": [ "story2.flag.locker_a3_released", "story3.flag.escape_talk_accepted", "story3.flag.reyes_round_watched", "story3.knowledge.reyes_arch_pause", "story4.favor.vasko_diversion", "story4.knowledge.gate_guard_answers_trouble", "story5.flag.beaten_by_dray" ],
          "granted_rewards": [ "story2.reward.locker_a3_effects", "story4.grant.bunk_blanket", "story4.grant.mess_ration" ],
          "possessions": [
            { "item_id": "story.item.adam.holo_photo", "location": "story.storage.locker_a3" },
            { "item_id": "story.item.navy_blanket", "location": "story.person.vasko" },
            { "item_id": "story.item.ration_bar", "location": "story.person.vasko" }
          ],
          "saved_utc": "2026-12-25T23:15:00Z"
        }
        """;

    private int _passed;
    private int _failed;

    public (int Passed, int Failed) Run()
    {
        Console.WriteLine($"{Tag} Starting");
        string temp = Path.Combine(Path.GetTempPath(), $"roguelancer_story6_{Environment.ProcessId}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            Catalog();
            CheckpointRoundTrip(temp);
            Menu(temp);
            NewCampaign(temp);
            OlderSaves(temp);
            BadSaves(temp);
            Interrupted(temp);
            AttemptBoundary(temp);
            Options();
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

    // ------------------------------------------------------------ helpers

    private sealed class Game
    {
        public readonly StoryOpeningObjective Progress;
        public readonly StoryEscapePlanning Planning;
        public readonly StoryBarter Barter;
        public readonly StoryBrawl Brawl;

        public Game(StoryOpeningObjective progress)
        {
            Progress = progress;
            Planning = new StoryEscapePlanning(progress);
            Barter = new StoryBarter(progress, Planning);
            Brawl = new StoryBrawl(progress, Barter);
        }

        public string Checkpoint => StoryCheckpoints.Reached(Progress).Id;
    }

    /// <summary>Plays the real objectives, <paramref name="count"/> of them, through the production models.</summary>
    private static Game Play(int count)
    {
        Game g = new(StoryOpeningObjective.CreateNew());
        if (count >= 1)
        {
            g.Progress.Talk(StoryOpeningIds.NeighbourNpcId);
            g.Progress.Talk(StoryOpeningIds.BlockGuardNpcId);
            g.Progress.UseLocker();
        }
        if (count >= 2)
        {
            g.Planning.Choose(StoryEscapeIds.ExploreChoiceId);
            g.Planning.RecordRoundWatched();
            g.Planning.Talk(StoryOpeningIds.NeighbourNpcId);
        }
        if (count >= 3)
        {
            g.Barter.Store(StoryOpeningIds.PhotoItemId);
            g.Barter.Collect(StoryBarterIds.BunkInteractionId);
            g.Barter.Collect(StoryBarterIds.CounterInteractionId);
            g.Barter.Trade(StoryBarterIds.GateGuardKnownFlag);
            g.Barter.Trade(StoryBarterIds.ShimTradedFlag);
        }
        if (count >= 4) g.Brawl.RecordOutcome(false);
        return g;
    }

    private static string Facts(StoryOpeningObjective progress)
    {
        StoryProgressData d = progress.ToData();
        return string.Join(" ", new[] { d.ObjectiveStep }.Concat(d.CompletedObjectives).Concat(d.Flags).Concat(d.GrantedRewards).Concat(d.Possessions.Select(p => $"{p.ItemId}@{p.Location}")));
    }

    private static string NewPath(string temp, string name)
    {
        string directory = Path.Combine(temp, name);
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "story_save.json");
    }

    private static StoryCampaignSlot Read(string path) => StoryCampaignSlot.Read(new StoryProgressStore(path));
    private static bool Save(string path, StoryOpeningObjective progress) => new StoryProgressStore(path).TrySave(progress.ToData(), out _);
    private static StoryMenuCommand Press(StoryMenu menu, Keys key) => menu.HandleInput(k => k == key);

    // ------------------------------------------------------------ checkpoints

    private void Catalog()
    {
        Check("Checkpoint ids are fixed: saves depend on them", StoryCheckpoints.All.Select(c => c.Id).SequenceEqual(new[]
        {
            "story.checkpoint.wake_in_cell", "story.checkpoint.settled_in", "story.checkpoint.whispers_of_escape", "story.checkpoint.trades_settled", "story.checkpoint.ready_for_escape",
        }));
        Check("Each checkpoint requires everything the one before it did", StoryCheckpoints.All.Zip(StoryCheckpoints.All.Skip(1)).All(p => p.First.RequiredObjectives.All(p.Second.RequiredObjectives.Contains)));
        DetentionFacilityScene scene = new();
        Check("Each checkpoint resumes at a spawn that exists, clear of walls, in Adam's own cell", StoryCheckpoints.All.All(c => c.SpawnId == DetentionFacilityScene.AdamSpawnId)
            && scene.AreaAt(scene.SpawnPosition)?.Id == DetentionFacilityScene.AdamCellAreaId
            && !scene.Geometry.OverlapsSolid(scene.SpawnPosition, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out _));
        StoryMenu menu = new(new StoryCampaignSlot(StoryCampaignSlotStatus.Empty, null, null, string.Empty));
        Check("Checkpoint and menu text is ASCII (the HUD font has no fallback glyph)", StoryCheckpoints.All.SelectMany(c => new[] { c.Title, c.Summary }).Concat(menu.Options.SelectMany(o => new[] { o.Label, o.Detail })).All(t => t.All(c => c < 128)));
    }

    private void CheckpointRoundTrip(string temp)
    {
        for (int i = 0; i < StoryCheckpoints.All.Count; i++)
        {
            string path = NewPath(temp, $"round{i}");
            Game played = Play(i);
            string expected = StoryCheckpoints.All[i].Id;
            bool saved = Save(path, played.Progress);
            StoryCampaignSlot slot = Read(path);
            List<string> warnings = new();
            Game loaded = new(StoryOpeningObjective.FromData(slot.Data, warnings));
            Check($"{expected} survives save and load with every campaign fact", saved && slot.CanContinue && slot.Checkpoint?.Id == expected && slot.Data!.CheckpointId == expected && slot.Data.SchemaVersion == 1
                && warnings.Count == 0 && loaded.Checkpoint == expected && Facts(loaded.Progress) == Facts(played.Progress) && loaded.Progress.Revision == 0, string.Join("; ", warnings));
        }

        // Between two checkpoints: the checkpoint names the milestone, the facts keep the exact step.
        string between = NewPath(temp, "between");
        Game half = Play(1);
        half.Planning.Choose(StoryEscapeIds.ExploreChoiceId);
        Save(between, half.Progress);
        Game resumed = new(StoryOpeningObjective.FromData(Read(between).Data, new List<string>()));
        Check("Progress made after a checkpoint is kept too", resumed.Checkpoint == StoryCheckpointIds.SettledIn && resumed.Planning.Step == StoryEscapeStep.WatchTheRound);

        // Continuing cannot repeat a one-time event.
        string last = NewPath(temp, "last");
        Save(last, Play(4).Progress);
        Game done = new(StoryOpeningObjective.FromData(Read(last).Data, new List<string>()));
        string before = Facts(done.Progress);
        done.Progress.Talk(StoryOpeningIds.NeighbourNpcId);
        done.Progress.Talk(StoryOpeningIds.BlockGuardNpcId);
        done.Progress.UseLocker();
        done.Planning.Choose(StoryEscapeIds.ExploreChoiceId);
        done.Planning.RecordRoundWatched();
        done.Planning.Talk(StoryOpeningIds.NeighbourNpcId);
        done.Barter.Collect(StoryBarterIds.BunkInteractionId);
        done.Barter.Collect(StoryBarterIds.CounterInteractionId);
        foreach (StoryBarterOffer offer in StoryBarter.Offers) done.Barter.Trade(offer.DoneFlag);
        done.Brawl.RecordOutcome(false);
        Check("After Continue, doing every story step again grants and changes nothing", Facts(done.Progress) == before && done.Progress.Revision == 0);

        StoryProgressData ahead = Play(1).Progress.ToData();
        ahead.CheckpointId = StoryCheckpointIds.ReadyForEscape;
        List<string> notes = new();
        Game corrected = new(StoryOpeningObjective.FromData(ahead, notes));
        Check("A checkpoint id cannot claim progress the facts do not support", corrected.Checkpoint == StoryCheckpointIds.SettledIn && !corrected.Barter.IsUnlocked && notes.Count == 1, string.Join("; ", notes));
    }

    // ------------------------------------------------------------ menu

    private void Menu(string temp)
    {
        string path = NewPath(temp, "menu");
        StoryMenu empty = new(Read(path));
        Check("Without a save, New is selected and Continue is off, with a reason", empty.Index == StoryMenu.NewIndex && !empty.Options[StoryMenu.ContinueIndex].Enabled && empty.Message.Length > 0, empty.Message);
        Check("Continue cannot be forced by its number key", Press(empty, Keys.D2) == StoryMenuCommand.None && empty.Index == StoryMenu.NewIndex);
        Press(empty, Keys.Down);
        Check("The arrow keys skip it", empty.Index == StoryMenu.BackIndex);
        Press(empty, Keys.Down);
        Check("With nothing to lose New starts at once", empty.Index == StoryMenu.NewIndex && Press(empty, Keys.Enter) == StoryMenuCommand.StartNew && !empty.ConfirmingNew);
        Check("Esc closes the menu", Press(empty, Keys.Escape) == StoryMenuCommand.Close);

        Save(path, Play(3).Progress);
        byte[] bytes = File.ReadAllBytes(path);
        StoryMenu menu = new(Read(path));
        Check("With a save, Continue is selected and names the checkpoint", menu.Index == StoryMenu.ContinueIndex && menu.Options[StoryMenu.ContinueIndex].Enabled && menu.Options[StoryMenu.ContinueIndex].Detail.Contains("Everything Has a Price"), menu.Options[StoryMenu.ContinueIndex].Detail);
        Check("Enter continues", Press(menu, Keys.Enter) == StoryMenuCommand.Continue);
        Check("New asks first, with 'keep' selected", Press(menu, Keys.D1) == StoryMenuCommand.None && menu.ConfirmingNew && menu.Index == StoryMenu.KeepIndex, menu.Message);
        Check("Enter on the question keeps the campaign", Press(menu, Keys.Enter) == StoryMenuCommand.None && !menu.ConfirmingNew && menu.Index == StoryMenu.ContinueIndex);
        Press(menu, Keys.D1);
        Check("Esc on the question goes back, not out", Press(menu, Keys.Escape) == StoryMenuCommand.None && !menu.ConfirmingNew);
        Press(menu, Keys.D1);
        Check("Only the explicit second choice starts over", Press(menu, Keys.D2) == StoryMenuCommand.StartNew);
        Check("Opening and using the menu writes nothing", File.ReadAllBytes(path).SequenceEqual(bytes) && Directory.GetFiles(Path.GetDirectoryName(path)!).Length == 1);

        StoryMenu stale = new(Read(NewPath(temp, "stale")));
        stale.Refresh(Read(path));
        Check("A save that appears while the menu is open is protected as well", Press(stale, Keys.D1) == StoryMenuCommand.None && stale.ConfirmingNew);
        StoryMenu gone = new(Read(path));
        gone.Refresh(Read(NewPath(temp, "gone")));
        Check("A save that disappears turns Continue off", gone.Index == StoryMenu.NewIndex && Press(gone, Keys.D2) == StoryMenuCommand.None && gone.Message.Length > 0);
    }

    private void NewCampaign(string temp)
    {
        string path = NewPath(temp, "new");
        StoryProgressStore store = new(path);
        bool first = store.TryReplace(StoryOpeningObjective.CreateNew().ToData(), out string? backup, out string failure);
        Check("New with an empty slot writes a campaign that can be continued", first && backup == null && Read(path).Checkpoint?.Id == StoryCheckpointIds.WakeInCell, failure);

        Save(path, Play(4).Progress);
        string old = File.ReadAllText(path);
        bool replaced = store.TryReplace(StoryOpeningObjective.CreateNew().ToData(), out backup, out failure);
        Game fresh = new(StoryOpeningObjective.FromData(Read(path).Data, new List<string>()));
        Check("New over a campaign starts clean and keeps the old file", replaced && backup != null && File.ReadAllText(backup) == old && Facts(fresh.Progress) == Facts(StoryOpeningObjective.CreateNew()) && !fresh.Planning.IsUnlocked, failure);

        File.WriteAllText(path, "{ \"schema_version\": 99 }");
        StoryProgressStore newer = new(path);
        newer.TryLoad(out _, out _);
        bool overNewer = newer.IsReadOnly && newer.TryReplace(StoryOpeningObjective.CreateNew().ToData(), out backup, out failure);
        Check("New over a newer save keeps that file too, and the new campaign can be saved", overNewer && backup != null && File.ReadAllText(backup).Contains("99") && newer.TrySave(Play(1).Progress.ToData(), out _) && Read(path).CanContinue, failure);

        byte[] bytes = File.ReadAllBytes(path);
        int files = Directory.GetFiles(Path.GetDirectoryName(path)!).Length;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Check("If the old save cannot be backed up, New is refused", !new StoryProgressStore(path).TryReplace(StoryOpeningObjective.CreateNew().ToData(), out backup, out failure) && backup == null && failure.Length > 0, failure);
        Check("and the old save is exactly as it was", File.ReadAllBytes(path).SequenceEqual(bytes) && Directory.GetFiles(Path.GetDirectoryName(path)!).Length == files);
    }

    // ------------------------------------------------------------ compatibility

    private void OlderSaves(string temp)
    {
        string path = NewPath(temp, "older");
        File.WriteAllText(path, Story5CompletedSave);
        StoryCampaignSlot five = Read(path);
        List<string> warnings = new();
        Game loaded = new(StoryOpeningObjective.FromData(five.Data, warnings));
        Check("A STORY5 save continues at the checkpoint its objectives reached, without repair", five.CanContinue && five.Data!.CheckpointId == null && five.Checkpoint?.Id == StoryCheckpointIds.ReadyForEscape && warnings.Count == 0, string.Join("; ", warnings));
        Check("Its choices and result are intact", loaded.Progress.HasFlag(StoryBarterIds.DiversionOwedFlag) && loaded.Brawl.HasLost && !loaded.Brawl.HasWon && loaded.Progress.CopiesOf(StoryBarterIds.BlanketItemId) == 1);
        for (int i = 0; i < StoryCheckpoints.All.Count; i++)
        {
            Save(path, Play(i).Progress);
            JsonObject json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            bool had = json.Remove("checkpoint_id");
            File.WriteAllText(path, json.ToJsonString());
            Check($"A save without a checkpoint id resolves to {StoryCheckpoints.All[i].Id}", had && Read(path).Checkpoint?.Id == StoryCheckpoints.All[i].Id);
        }
    }

    private void BadSaves(string temp)
    {
        string path = NewPath(temp, "bad");
        string Edited(Action<JsonObject> edit)
        {
            Save(path, Play(3).Progress);
            JsonObject json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            edit(json);
            return json.ToJsonString();
        }
        string whole = Edited(_ => { });
        (string Label, string Content, StoryCampaignSlotStatus Status)[] cases =
        {
            ("not JSON", "{ not json", StoryCampaignSlotStatus.Damaged),
            ("an empty file", string.Empty, StoryCampaignSlotStatus.Damaged),
            ("a save cut off in the middle", whole[..(whole.Length / 2)], StoryCampaignSlotStatus.Damaged),
            ("zeroes left by a power failure", new string('\0', 400), StoryCampaignSlotStatus.Damaged),
            ("JSON of another shape", "[1, 2, 3]", StoryCampaignSlotStatus.Damaged),
            ("null", "null", StoryCampaignSlotStatus.Damaged),
            ("only a version", "{ \"schema_version\": 1 }", StoryCampaignSlotStatus.Damaged),
            ("version 0", Edited(j => j["schema_version"] = 0), StoryCampaignSlotStatus.Damaged),
            ("an unknown objective step", Edited(j => j["objective_step"] = "EscapedAlready"), StoryCampaignSlotStatus.Damaged),
            ("a numeric objective step", Edited(j => j["objective_step"] = "3"), StoryCampaignSlotStatus.Damaged),
            ("a null list", Edited(j => j["flags"] = null), StoryCampaignSlotStatus.Damaged),
            ("a null possession", Edited(j => j["possessions"]!.AsArray().Add(null)), StoryCampaignSlotStatus.Damaged),
            ("no possessions", Edited(j => j["possessions"] = new JsonArray()), StoryCampaignSlotStatus.Damaged),
            ("a newer version", Edited(j => j["schema_version"] = StoryProgressData.CurrentSchemaVersion + 1), StoryCampaignSlotStatus.Unsupported),
            ("a checkpoint from a later build", Edited(j => j["checkpoint_id"] = "story.checkpoint.hangar_reached"), StoryCampaignSlotStatus.Unsupported),
            ("another campaign", Edited(j => j["campaign_id"] = "story.campaign.someone_else"), StoryCampaignSlotStatus.Unsupported),
        };
        foreach ((string label, string content, StoryCampaignSlotStatus status) in cases)
        {
            File.WriteAllText(path, content);
            byte[] bytes = File.ReadAllBytes(path);
            StoryCampaignSlot slot = Read(path);
            StoryMenu menu = new(slot);
            Press(menu, Keys.D2);
            bool explained = menu.Message == slot.Message && slot.Message.Contains("not been changed") && slot.Message.All(c => c < 128);
            bool guarded = Press(menu, Keys.D1) == StoryMenuCommand.None && menu.ConfirmingNew;
            Check($"{label}: {status}, explained, nothing loaded, file untouched, New still asks", slot.Status == status && slot.Data == null && slot.Checkpoint == null && explained && guarded
                && File.ReadAllBytes(path).SequenceEqual(bytes) && Directory.GetFiles(Path.GetDirectoryName(path)!).Length == 1, slot.Detail);
        }

        File.WriteAllText(path, cases.Single(c => c.Label == "a checkpoint from a later build").Content);
        StoryProgressStore later = new(path);
        Check("The development entry also refuses to overwrite a later build's checkpoint", later.TryLoad(out StoryProgressData? none, out _) == StoryProgressLoadStatus.NewerVersion && none == null && !later.TrySave(Play(0).Progress.ToData(), out _));

        File.WriteAllText(path, whole);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            StoryCampaignSlot locked = Read(path);
            Check("A file another program holds open is reported as such, not as damaged", locked.Status == StoryCampaignSlotStatus.Unavailable && !locked.CanContinue && locked.Message.Contains("right now"), locked.Detail);
        }
        Check("and continues normally once it is free", Read(path).CanContinue);
    }

    private void Interrupted(string temp)
    {
        string path = NewPath(temp, "interrupted");
        Save(path, Play(2).Progress);
        byte[] bytes = File.ReadAllBytes(path);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!, "story_save_0123.tmp"), "{ \"schema_version\": 1, \"fla");
        Check("A temporary file left by an interrupted save is ignored", Read(path).Checkpoint?.Id == StoryCheckpointIds.WhispersOfEscape);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check("A save that cannot be swapped in reports failure", !new StoryProgressStore(path).TrySave(Play(3).Progress.ToData(), out string failure) && failure.Length > 0);
        Check("and leaves the previous save whole, with no new temporary file", File.ReadAllBytes(path).SequenceEqual(bytes) && Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp").Length == 1);
    }

    // ------------------------------------------------------------ campaign and attempt

    private void AttemptBoundary(string temp)
    {
        const string alarm = StoryEscapeAttempt.IdPrefix + "alarm_raised", key = StoryEscapeAttempt.IdPrefix + "gate_key";
        StoryEscapeAttempt attempt = new();
        Check("No attempt can begin before the campaign is ready for it", Enumerable.Range(0, 4).All(i => !attempt.Begin(Play(i).Progress)) && !attempt.IsActive && !attempt.Mark(alarm) && attempt.Marks.Count == 0);

        string path = NewPath(temp, "attempt");
        Game g = Play(4);
        Save(path, g.Progress);
        string facts = Facts(g.Progress);
        Check("At the last checkpoint one can", attempt.Begin(g.Progress) && attempt.IsActive && attempt.Mark(alarm) && attempt.Mark(key) && !attempt.Mark(key) && attempt.Has(alarm));
        Check("Beginning and marking an attempt changes no campaign fact", Facts(g.Progress) == facts && StoryEscapeAttempt.CanBegin(g.Progress));

        // A durable fact learned during the attempt is saved at once; the marks never are.
        g.Brawl.RecordOutcome(true);
        Save(path, g.Progress);
        string text = File.ReadAllText(path);
        Check("Saving during an attempt writes durable facts and no attempt data", text.Contains(StoryBrawlIds.WonFlag) && !text.Contains(StoryEscapeAttempt.IdPrefix) && !text.Contains("attempt"));
        string during = Facts(g.Progress);
        attempt.End();
        Check("Ending it drops every mark and keeps the campaign, including what was learned", !attempt.IsActive && attempt.Marks.Count == 0 && Facts(g.Progress) == during && during != facts);

        bool same = true;
        for (int i = 0; i < 20; i++)
        {
            same &= attempt.Begin(g.Progress) && attempt.Marks.Count == 0 && attempt.Mark(alarm);
            if (i % 2 == 0) attempt.End(); // otherwise abandoned: the next Begin has to clean up
            g = new Game(StoryOpeningObjective.FromData(Read(path).Data, new List<string>()));
            same &= Facts(g.Progress) == during && g.Progress.Revision == 0;
        }
        Check("Twenty attempts, ended or abandoned, with reloads, duplicate and erase nothing", same && g.Progress.Possessions.Select(p => p.ItemId).Distinct().Count() == g.Progress.Possessions.Count);

        bool Refused(Action action)
        {
            try { action(); return false; }
            catch (ArgumentException) { return true; }
        }
        Check("The campaign refuses attempt ids", Refused(() => g.Progress.AddFlag(alarm)) && Refused(() => g.Progress.CompleteObjective(alarm)) && Refused(() => g.Progress.RecordGrant(alarm)) && Refused(() => g.Progress.GrantItem("story6.test", key))
            && !g.Progress.WasRewardGranted("story6.test") && Facts(g.Progress) == during);
        Check("An attempt refuses campaign ids", Refused(() => attempt.Mark(StoryBrawlIds.WonFlag)));
    }

    private void Options()
    {
        StoryLaunchOptions menu = StoryLaunchOptions.Parse(new[] { "--story-menu" }), smoke = StoryLaunchOptions.Parse(new[] { "--story6-smoke" });
        Check("--story-menu opens the menu without the development entry", menu.OpenMenuAtStartup && !menu.EnterDetentionAtStartup && !menu.DevEntryEnabled);
        Check("--story6-smoke runs only this suite, and normal startup is unchanged", smoke.RunStory6Smoke && !smoke.RunStory5Smoke && !smoke.OpenMenuAtStartup && !StoryLaunchOptions.None.OpenMenuAtStartup && !StoryLaunchOptions.None.RunStory6Smoke);
    }
}
