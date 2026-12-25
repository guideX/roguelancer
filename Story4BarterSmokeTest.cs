#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>
/// STORY4 ("Everything Has a Price") headless coverage: carrying and locker
/// storage with their limits, every barter offer with its price, prerequisite
/// and outcome, duplicate protection across repeats, reloads and re-entry,
/// STORY2/STORY3 save compatibility and repair, and restricted access. No
/// graphics device is used.
/// </summary>
internal sealed class Story4BarterSmokeTest
{
    private const string Tag = "[STORY4 SMOKE]";
    private const string Kell = StoryOpeningIds.NeighbourNpcId;
    private const string Reyes = StoryOpeningIds.BlockGuardNpcId;
    private const string Vasko = StoryOpeningIds.GossipNpcId;
    private const string Photo = StoryOpeningIds.PhotoItemId;
    private const string Blanket = StoryBarterIds.BlanketItemId;
    private const string Ration = StoryBarterIds.RationItemId;
    private const string Shim = StoryBarterIds.ShimItemId;
    private const string OnAdam = StoryOpeningIds.AdamLocation;
    private const string InLocker = StoryOpeningIds.LockerLocation;
    private const string Info = StoryBarterIds.GateGuardKnownFlag;
    private const string Diversion = StoryBarterIds.DiversionOwedFlag;
    private const string ShimTrade = StoryBarterIds.ShimTradedFlag;

    /// <summary>What the STORY3 build (2150758) writes when "Whispers of Escape" is complete.</summary>
    private const string Story3CompletedSave = """
        {
          "schema_version": 1,
          "campaign_id": "story.campaign.adam",
          "objective_id": "story2.objective.settling_in",
          "objective_step": "Completed",
          "completed_objectives": [ "story2.objective.settling_in", "story3.objective.whispers_of_escape" ],
          "flags": [ "story2.flag.locker_a3_released", "story3.flag.escape_talk_accepted", "story3.flag.reyes_round_watched", "story3.knowledge.reyes_arch_pause" ],
          "granted_rewards": [ "story2.reward.locker_a3_effects" ],
          "possessions": [ { "item_id": "story.item.adam.holo_photo", "location": "story.person.adam" } ],
          "saved_utc": "2026-12-24T15:00:00Z"
        }
        """;

    /// <summary>What the STORY2 build (8a4e007) writes when "Settling In" is complete.</summary>
    private const string Story2CompletedSave = """
        {
          "schema_version": 1,
          "campaign_id": "story.campaign.adam",
          "objective_id": "story2.objective.settling_in",
          "objective_step": "Completed",
          "completed_objectives": [ "story2.objective.settling_in" ],
          "flags": [ "story2.flag.locker_a3_released" ],
          "granted_rewards": [ "story2.reward.locker_a3_effects" ],
          "possessions": [ { "item_id": "story.item.adam.holo_photo", "location": "story.person.adam" } ],
          "saved_utc": "2026-12-18T21:03:00Z"
        }
        """;

    private int _passed;
    private int _failed;

    public (int Passed, int Failed) Run()
    {
        Console.WriteLine($"{Tag} Starting");
        string temp = Path.Combine(Path.GetTempPath(), $"roguelancer_story4_{Environment.ProcessId}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            Unlocking();
            Storage();
            CollectingAndLimits();
            Offers();
            ExclusiveChoice();
            Panels();
            ObjectiveGuidance();
            SaveAndReload(temp);
            Compatibility(temp);
            Repair();
            FacilityLoop(temp);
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

        public Game(StoryOpeningObjective progress)
        {
            Progress = progress;
            Planning = new StoryEscapePlanning(progress);
            Barter = new StoryBarter(progress, Planning);
        }

        public string? At(string item) => Progress.LocationOf(item);
        public StoryInteractionResult Blanket() => Barter.Collect(StoryBarterIds.BunkInteractionId);
        public StoryInteractionResult Ration() => Barter.Collect(StoryBarterIds.CounterInteractionId);
        public string Items => string.Join(", ", Progress.Possessions.Select(p => $"{p.ItemId.Split('.').Last()}@{p.Location.Split('.').Last()}"));
        public bool OneOfEach => Progress.Possessions.Select(p => p.ItemId).Distinct().Count() == Progress.Possessions.Count;
    }

    private static Game AfterStory2()
    {
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        o.Talk(Kell);
        o.Talk(Reyes);
        o.UseLocker();
        return new Game(o);
    }

    private static Game AfterStory3()
    {
        Game g = AfterStory2();
        g.Planning.Choose(StoryEscapeIds.ExploreChoiceId);
        g.Planning.RecordRoundWatched();
        g.Planning.Talk(Kell);
        return g;
    }

    /// <summary>Photo in the locker, blanket and ration bar on Adam.</summary>
    private static Game ReadyToTrade()
    {
        Game g = AfterStory3();
        g.Barter.Store(Photo);
        g.Blanket();
        g.Ration();
        return g;
    }

    private static (Game Game, List<string> Warnings, StoryProgressLoadStatus Status) Load(string path)
    {
        List<string> warnings = new();
        StoryProgressLoadStatus status = new StoryProgressStore(path).TryLoad(out StoryProgressData? data, out _);
        return (new Game(StoryOpeningObjective.FromData(data, warnings)), warnings, status);
    }

    // ------------------------------------------------------------ storage

    private void Unlocking()
    {
        Game fresh = new(StoryOpeningObjective.CreateNew());
        Check("Before 'Settling In' there is no storage, nothing to collect and no trade",
            !fresh.Barter.CanUseStorage && fresh.Barter.OpenLocker() == null && !fresh.Blanket().ProgressChanged && !fresh.Ration().ProgressChanged
            && !fresh.Barter.Store(Photo).ProgressChanged && !fresh.Barter.Take(Photo).ProgressChanged && fresh.At(Photo) == InLocker && fresh.Progress.Revision == 0
            && StoryBarter.Offers.All(o => fresh.Barter.StateOf(o) == StoryOfferState.Locked));
        Game second = AfterStory2();
        Check("After 'Settling In' the locker is storage, but nobody trades yet",
            second.Barter.CanUseStorage && !second.Barter.IsUnlocked && second.Barter.BeginConversation(Kell) == null && second.Barter.BeginConversation(Vasko) == null && second.Barter.TargetIds.Count == 0);
        Check("STORY3's choice with Kell is still offered", second.Planning.BeginConversation(Kell)?.Choices.Count == 2);
        second.Blanket();
        int revision = second.Progress.Revision;
        Check("A trade cannot be forced before it is offered", StoryBarter.Offers.All(o => second.Barter.Trade(o.DoneFlag) == default) && second.Progress.Revision == revision && second.At(Blanket) == OnAdam);
        Check("After 'Whispers of Escape' trading opens", AfterStory3().Barter.IsUnlocked);
    }

    private void Storage()
    {
        Game g = AfterStory2();
        Check("Adam starts with only the holo-photo on him and an empty locker", g.Barter.Carried.SequenceEqual(new[] { Photo }) && g.Barter.Stored.Count == 0);
        StoryInteractionResult stored = g.Barter.Store(Photo);
        Check("Storing moves the item from Adam to the locker", stored.ProgressChanged && g.At(Photo) == InLocker && g.Barter.Carried.Count == 0 && g.Barter.Stored.SequenceEqual(new[] { Photo }) && g.Progress.CopiesOf(Photo) == 1, stored.Line);
        int revision = g.Progress.Revision;
        Check("Storing it again is refused and changes nothing", !g.Barter.Store(Photo).ProgressChanged && g.Progress.Revision == revision && g.At(Photo) == InLocker);
        StoryInteractionResult taken = g.Barter.Take(Photo);
        Check("Taking it back moves it to Adam, one copy", taken.ProgressChanged && g.At(Photo) == OnAdam && g.Progress.CopiesOf(Photo) == 1 && g.Barter.Stored.Count == 0, taken.Line);
        revision = g.Progress.Revision;
        Check("Taking it again is refused and changes nothing", !g.Barter.Take(Photo).ProgressChanged && g.Progress.Revision == revision);
        Check("Items Adam does not have cannot be stored or taken", !g.Barter.Store(Shim).ProgressChanged && !g.Barter.Take(Shim).ProgressChanged && !g.Barter.Take("nonsense").ProgressChanged && g.Progress.Possessions.Count == 1 && g.Progress.Revision == revision);
        Check("The STORY2 objective and reward stay complete while the photo is stored", g.Barter.Store(Photo).ProgressChanged && g.Progress.IsComplete && g.Progress.WasRewardGranted(StoryOpeningIds.PhotoRewardId));
        g.Progress.UseLocker();
        Check("The STORY2 locker reward cannot fire again for a stored photo", g.At(Photo) == InLocker && g.Progress.CopiesOf(Photo) == 1);
    }

    private void CollectingAndLimits()
    {
        Game g = AfterStory3();
        StoryInteractionResult ration = g.Ration();
        Check("The mess counter gives one ration bar", ration.ProgressChanged && g.At(Ration) == OnAdam && !g.Barter.CanCollectFrom(StoryBarterIds.CounterInteractionId), ration.Line);
        int revision = g.Progress.Revision;
        Check("A second ration bar is refused", !g.Ration().ProgressChanged && g.Progress.CopiesOf(Ration) == 1 && g.Progress.Revision == revision);
        StoryInteractionResult full = g.Blanket();
        Check("With two items on him Adam cannot pick up a third, and it is not lost", !full.ProgressChanged && g.At(Blanket) == null && g.Barter.CanCollectFrom(StoryBarterIds.BunkInteractionId) && g.Progress.Revision == revision, full.Line);
        g.Barter.Store(Photo);
        Check("Making room in the locker lets him take it", g.Blanket().ProgressChanged && g.At(Blanket) == OnAdam && g.Barter.Carried.Count == StoryBarter.CarryCapacity, g.Items);
        StoryInteractionResult hands = g.Barter.Take(Photo);
        Check("Taking from the locker respects the carry limit", !hands.ProgressChanged && g.At(Photo) == InLocker, hands.Line);
        Check("A collected item is not offered again, even from the locker", g.Barter.Store(Blanket).ProgressChanged && !g.Blanket().ProgressChanged && g.Progress.CopiesOf(Blanket) == 1);
        Check("Other interactions give nothing", !g.Barter.Collect("adam.sink").ProgressChanged && !g.Barter.CanCollectFrom("common.screen"));

        // The locker limit cannot be reached with STORY4's own items, so fill it with items from a later build.
        StoryProgressData data = AfterStory2().Progress.ToData();
        for (int i = 0; i < StoryBarter.LockerCapacity; i++) data.Possessions.Add(new StoryPossessionData { ItemId = $"story.item.future_{i}", Location = InLocker });
        Game crowded = new(StoryOpeningObjective.FromData(data, new List<string>()));
        StoryInteractionResult noRoom = crowded.Barter.Store(Photo);
        Check("A full locker refuses another item and loses nothing", !noRoom.ProgressChanged && crowded.At(Photo) == OnAdam && crowded.Barter.Stored.Count == StoryBarter.LockerCapacity, noRoom.Line);
        crowded.Barter.Take("story.item.future_0");
        Check("Items from a later build can be moved but never vanish", crowded.At("story.item.future_0") == OnAdam && crowded.Progress.Possessions.Count == StoryBarter.LockerCapacity + 1);
    }

    // ------------------------------------------------------------ barter

    private static StoryBarterOffer Offer(string flag) => StoryBarter.Offers.Single(o => o.DoneFlag == flag);

    private void Offers()
    {
        Check("There are three offers from two existing talkable prisoners", StoryBarter.Offers.Count == 3 && StoryBarter.Offers.Select(o => o.NpcId).Distinct().Count() == 2
            && StoryBarter.Offers.All(o => StoryOpeningObjective.IsInteractive(o.NpcId)) && StoryBarter.Offers.Select(o => o.DoneFlag).Distinct().Count() == 3);
        Check("Guards and the holo-photo are never part of a trade", StoryBarter.Offers.All(o => o.CostItemId != Photo) && AfterStory3().Barter.BeginConversation(Reyes) == null && AfterStory3().Barter.BeginConversation(StoryOpeningIds.WardenNpcId) == null);

        // Vasko: ration bar -> knowledge.
        Game g = AfterStory3();
        StoryChoicePrompt prompt = g.Barter.BeginConversation(Vasko)!;
        Check("An offer states its price, its gain and what is missing", prompt.Choices.Count == 2 && prompt.Choices[0].Text.Contains("ration bar") && prompt.Choices[0].Text.Contains("gate guard") && prompt.Choices[0].Text.Contains("not carrying"), prompt.Choices[0].Text);
        int revision = g.Progress.Revision;
        StoryInteractionResult refused = g.Barter.Trade(Info);
        Check("Without the ration bar the trade is refused and changes nothing", !refused.ProgressChanged && refused.Line.Length > 0 && !g.Progress.HasFlag(Info) && g.Progress.Revision == revision, refused.Display);
        g.Ration();
        g.Barter.Store(Ration);
        refused = g.Barter.Trade(Info);
        Check("An item left in the locker does not pay for a trade", !refused.ProgressChanged && refused.Line.Contains("locker") && g.At(Ration) == InLocker, refused.Display);
        g.Barter.Take(Ration);
        Check("The diversion is not mentioned before Vasko has talked about the gate", g.Barter.StateOf(Offer(Diversion)) == StoryOfferState.Locked && g.Barter.BeginConversation(Vasko)!.Choices[0].Id.EndsWith(Info, StringComparison.Ordinal) && g.Barter.Trade(Diversion) == default);
        Check("Declining an offer changes nothing", g.Barter.Choose(StoryBarterIds.CloseChoiceId, out StoryChoicePrompt? after) == default && after == null && g.At(Ration) == OnAdam);
        StoryInteractionResult told = g.Barter.Choose(StoryBarterIds.TradeChoicePrefix + Info, out _);
        Check("Vasko: the ration bar buys what he knows about the gate guard", told.ProgressChanged && !told.ObjectiveCompleted && g.Progress.HasFlag(Info) && g.At(Ration) == StoryBarterIds.VaskoLocation && g.Progress.CopiesOf(Ration) == 1, told.Display);
        revision = g.Progress.Revision;
        Check("It cannot be bought twice, and the ration bar cannot be collected again", g.Barter.Trade(Info) == default && !g.Ration().ProgressChanged && g.Progress.Revision == revision);

        // Vasko: blanket -> favor.
        Check("Then the diversion is offered", g.Barter.StateOf(Offer(Diversion)) == StoryOfferState.NeedsItem);
        g.Blanket();
        StoryInteractionResult favor = g.Barter.Trade(Diversion);
        Check("Vasko: the blanket buys one diversion and completes the objective", favor.ProgressChanged && favor.ObjectiveCompleted && g.Progress.HasFlag(Diversion) && g.At(Blanket) == StoryBarterIds.VaskoLocation && g.At(Shim) == null && g.Barter.IsComplete, favor.Display);

        // Kell: blanket -> shim, before Vasko has said anything.
        Game k = ReadyToTrade();
        StoryInteractionResult shim = k.Barter.Trade(ShimTrade);
        Check("Kell: the blanket buys one steel shim, even with full hands", shim.ProgressChanged && !shim.ObjectiveCompleted && k.At(Shim) == OnAdam && k.Progress.CopiesOf(Shim) == 1 && k.At(Blanket) == StoryBarterIds.KellLocation && k.Barter.Carried.Count == 2 && k.Progress.WasRewardGranted(StoryBarterIds.ShimGrantId), k.Items);
        StoryInteractionResult last = k.Barter.Trade(Info);
        Check("The objective completes whichever trade comes last", last.ObjectiveCompleted && k.Barter.IsComplete && k.Progress.ToData().CompletedObjectives.Count(c => c == StoryBarterIds.ObjectiveId) == 1);

        List<string> texts = StoryBarter.Offers.SelectMany(o => new[] { o.Pitch, o.Closing, o.Gain, o.Speaker }).Concat(new[] { Photo, Blanket, Ration, Shim, "?" }.Select(StoryBarter.NameOf)).ToList();
        Check("All STORY4 dialogue and names are ASCII (the HUD font has no fallback glyph)", texts.All(t => t.All(c => c < 128)));
    }

    private void ExclusiveChoice()
    {
        foreach ((string chosen, string other, string gone) in new[] { (ShimTrade, Diversion, Vasko), (Diversion, ShimTrade, Kell) })
        {
            Game g = ReadyToTrade();
            g.Barter.Trade(Info);
            Check($"Both blanket offers are open before the choice ({chosen})", g.Barter.StateOf(Offer(chosen)) == StoryOfferState.Ready && g.Barter.StateOf(Offer(other)) == StoryOfferState.Ready
                && new[] { Kell, Vasko }.All(n => g.Barter.BeginConversation(n)!.Line.Contains("only have the one")));
            g.Barter.Trade(chosen);
            int revision = g.Progress.Revision;
            Check($"Choosing {chosen} closes {other} for good", g.Barter.StateOf(Offer(other)) == StoryOfferState.Closed && g.Barter.Trade(other) == default && g.Barter.Trade(chosen) == default
                && g.Barter.BeginConversation(Kell) == null && g.Barter.BeginConversation(Vasko) == null && !g.Blanket().ProgressChanged && g.Progress.Revision == revision && !g.Progress.HasFlag(other));
            StoryInteractionResult? kell = g.Barter.Talk(Kell), vasko = g.Barter.Talk(Vasko);
            Check($"Kell and Vasko remember the choice ({chosen})", kell is { ProgressChanged: false } && vasko is { ProgressChanged: false } && g.Barter.Talk(gone)!.Value.Line.Length > 0, $"{kell?.Display} / {vasko?.Display}");
        }
        Game a = ReadyToTrade(), b = ReadyToTrade();
        a.Barter.Trade(Info); a.Barter.Trade(ShimTrade);
        b.Barter.Trade(Info); b.Barter.Trade(Diversion);
        Check("The two choices are remembered differently", a.Barter.Talk(Kell)!.Value.Line != b.Barter.Talk(Kell)!.Value.Line && a.Barter.Talk(Vasko)!.Value.Line != b.Barter.Talk(Vasko)!.Value.Line && a.Barter.StepText != b.Barter.StepText);
        Check("Nobody else gains STORY4 lines", a.Barter.Talk(Reyes) == null && a.Barter.Talk(StoryOpeningIds.WardenNpcId) == null);
    }

    private void Panels()
    {
        Game g = AfterStory3();
        g.Ration();
        StoryChoicePrompt panel = g.Barter.OpenLocker()!;
        Check("The locker panel separates what is on Adam from what is stored", panel.Line.Contains("On you (2/2): Faded holo-photo, Ration bar") && panel.Line.Contains("In the locker (0/4): nothing"), panel.Line);
        Check("It has one reply per possible move, plus close", panel.Choices.Select(c => c.Text).SequenceEqual(new[] { "Store: Faded holo-photo", "Store: Ration bar", "Close the locker" }));
        int revision = g.Progress.Revision;
        Check("Opening or closing it changes nothing", g.Barter.Choose(panel.Choices[^1].Id, out StoryChoicePrompt? closed) == default && closed == null && g.Progress.Revision == revision);
        StoryInteractionResult r = g.Barter.Choose(panel.Choices[0].Id, out StoryChoicePrompt? next);
        Check("A move keeps the panel open with refreshed contents", r.ProgressChanged && next != null && next.Line.Contains("On you (1/2): Ration bar") && next.Line.Contains("In the locker (1/4): Faded holo-photo") && next.Choices.Any(c => c.Text == "Take: Faded holo-photo"), next?.Line ?? "none");
        r = g.Barter.Choose(panel.Choices[0].Id, out _);
        Check("A stale reply from an older panel does nothing", !r.ProgressChanged && g.At(Photo) == InLocker);
        g.Blanket();
        r = g.Barter.Choose(StoryBarterIds.TakeChoicePrefix + Photo, out next);
        Check("A refused move is explained in the panel", !r.ProgressChanged && next!.Line.StartsWith("You can only carry 2 things", StringComparison.Ordinal), next?.Line ?? "none");
        Check("Replies stay within the number keys", next!.Choices.Count <= 9);
        Check("STORY3 replies are not claimed by STORY4", !StoryBarter.OwnsChoice(StoryEscapeIds.ExploreChoiceId) && !StoryBarter.OwnsChoice(StoryEscapeIds.DeferChoiceId) && next.Choices.All(c => StoryBarter.OwnsChoice(c.Id)));
    }

    private void ObjectiveGuidance()
    {
        Game g = AfterStory3();
        void Expect(string label, int step, params string[] targets) =>
            Check($"Objective: {label}", g.Barter.StepNumber == step && g.Barter.TargetIds.OrderBy(x => x).SequenceEqual(targets.OrderBy(x => x)) && g.Barter.StepText.Length > 0, g.Barter.StepText);
        Expect("first the mess counter", 1, StoryBarterIds.CounterInteractionId);
        g.Ration();
        Expect("then Vasko", 1, Vasko);
        g.Barter.Store(Ration);
        Expect("or the locker, if the ration bar is there", 1, StoryOpeningIds.LockerInteractionId);
        g.Barter.Take(Ration);
        g.Barter.Trade(Info);
        Expect("then the bunk", 2, StoryBarterIds.BunkInteractionId);
        g.Blanket();
        Expect("then either trader", 2, Kell, Vasko);
        g.Barter.Trade(ShimTrade);
        Check("Objective: complete, no target left", g.Barter.IsComplete && g.Barter.TargetIds.Count == 0, g.Barter.StepText);
    }

    // ------------------------------------------------------------ saves

    private void SaveAndReload(string temp)
    {
        foreach (string choice in new[] { ShimTrade, Diversion })
        {
            string path = Path.Combine(temp, $"{choice}.json");
            Game g = AfterStory3();
            bool same = true, stable = true;
            string detail = string.Empty;
            void Step(Func<Game, StoryInteractionResult> action)
            {
                bool changed = action(g).ProgressChanged;
                bool saved = new StoryProgressStore(path).TrySave(g.Progress.ToData(), out string failure);
                var loaded = Load(path);
                string before = $"{g.Items} | {string.Join(",", g.Progress.ToData().Flags)} | {string.Join(",", g.Progress.ToData().GrantedRewards)}";
                string after = $"{loaded.Game.Items} | {string.Join(",", loaded.Game.Progress.ToData().Flags)} | {string.Join(",", loaded.Game.Progress.ToData().GrantedRewards)}";
                if (!changed || !saved || before != after || loaded.Warnings.Count > 0 || !loaded.Game.OneOfEach) { same = false; detail += $"{before} -> {after} {failure}{string.Join(";", loaded.Warnings)} "; }
                g = loaded.Game; // carry on from the reloaded game
                if (action(g).ProgressChanged) { stable = false; detail += "repeat changed progress "; }
            }
            Step(x => x.Barter.Store(Photo));
            Step(x => x.Blanket());
            Step(x => x.Ration());
            Step(x => x.Barter.Trade(Info));
            Step(x => x.Barter.Trade(choice));
            Step(x => x.Barter.Take(Photo));
            Check($"Every step survives save and reload unchanged ({choice})", same, detail);
            Check($"Repeating any step after a reload changes nothing ({choice})", stable, detail);
            Check($"The reloaded game knows the outcome and offers nothing twice ({choice})", g.Barter.IsComplete && g.Progress.HasFlag(choice) && StoryBarter.Offers.All(o => g.Barter.Trade(o.DoneFlag) == default)
                && !g.Blanket().ProgressChanged && !g.Ration().ProgressChanged && g.Progress.CopiesOf(Shim) == (choice == ShimTrade ? 1 : 0), g.Items);
        }

        // Quitting without the save written: the old file still describes one consistent state.
        string crash = Path.Combine(temp, "crash.json");
        Game unsaved = ReadyToTrade();
        new StoryProgressStore(crash).TrySave(unsaved.Progress.ToData(), out _);
        unsaved.Barter.Trade(ShimTrade);
        Game back = Load(crash).Game;
        Check("Reloading an earlier save undoes the whole trade, not half of it", back.At(Blanket) == OnAdam && back.At(Shim) == null && back.Barter.StateOf(Offer(ShimTrade)) == StoryOfferState.Ready);
        Check("A reset story starts without STORY4 items or trades", new Game(StoryOpeningObjective.FromData(null, new List<string>())) is var reset && reset.Progress.Possessions.Count == 1 && !reset.Barter.CanUseStorage && reset.Progress.ToData().Flags.Count == 0);
    }

    private void Compatibility(string temp)
    {
        string path = Path.Combine(temp, "story_save.json");
        File.WriteAllText(path, Story2CompletedSave);
        var two = Load(path);
        Check("A finished STORY2 save loads without repair: storage opens, STORY3 is next", two.Status == StoryProgressLoadStatus.Loaded && two.Warnings.Count == 0 && two.Game.At(Photo) == OnAdam && two.Game.Progress.Possessions.Count == 1
            && two.Game.Barter.CanUseStorage && !two.Game.Barter.IsUnlocked && two.Game.Planning.Step == StoryEscapeStep.TalkToKell);
        File.WriteAllText(path, Story3CompletedSave);
        var three = Load(path);
        Check("A finished STORY3 save loads without repair and opens trading", three.Status == StoryProgressLoadStatus.Loaded && three.Warnings.Count == 0 && three.Game.At(Photo) == OnAdam && three.Game.Progress.Possessions.Count == 1
            && three.Game.Planning.IsComplete && three.Game.Barter.IsUnlocked && three.Game.Barter.StepNumber == 1 && three.Game.Progress.Revision == 0);
        File.WriteAllText(path, Story3CompletedSave.Replace(", \"story3.objective.whispers_of_escape\"", string.Empty).Replace(", \"story3.flag.reyes_round_watched\", \"story3.knowledge.reyes_arch_pause\"", string.Empty));
        var mid = Load(path);
        Check("A STORY3 save from the middle of the observation resumes there, trading closed", mid.Warnings.Count == 0 && mid.Game.Planning.Step == StoryEscapeStep.WatchTheRound && !mid.Game.Barter.IsUnlocked);

        Game g = ReadyToTrade();
        g.Barter.Trade(Info);
        StoryProgressData data = g.Progress.ToData();
        Check("The schema version is unchanged and only existing fields are used", data.SchemaVersion == 1 && data.ObjectiveStep == "Completed" && data.Possessions.Count == 3 && data.Flags.Contains(Info));
        Check("The open-world save model has no STORY4 data", typeof(SaveGameData).GetProperties().All(p => !p.Name.Contains("Story", StringComparison.OrdinalIgnoreCase) && !p.Name.Contains("Barter", StringComparison.OrdinalIgnoreCase)));

        string newerJson = "{ \"schema_version\": 99, \"objective_step\": \"Completed\", \"flags\": [ \"" + ShimTrade + "\" ] }";
        string newer = Path.Combine(temp, "newer.json");
        File.WriteAllText(newer, newerJson);
        StoryProgressStore store = new(newer);
        StoryProgressLoadStatus status = store.TryLoad(out StoryProgressData? none, out _);
        Game session = ReadyToTrade();
        session.Barter.Trade(ShimTrade);
        Check("A newer save is not loaded and never overwritten, even after trades", status == StoryProgressLoadStatus.NewerVersion && none == null && !store.TrySave(session.Progress.ToData(), out _) && File.ReadAllText(newer) == newerJson);

        string corrupt = Path.Combine(temp, "corrupt.json");
        string broken = Story3CompletedSave[..^40];
        File.WriteAllText(corrupt, broken);
        StoryProgressStore bad = new(corrupt);
        StoryProgressLoadStatus badStatus = bad.TryLoad(out _, out _);
        Check("A malformed save is copied aside before a fresh start", badStatus == StoryProgressLoadStatus.Corrupt && bad.PreservedCorruptPath != null && File.ReadAllText(bad.PreservedCorruptPath) == broken && !bad.IsReadOnly);
    }

    private void Repair()
    {
        (Game Game, List<string> Warnings) From(Action<StoryProgressData> edit, Game? start = null)
        {
            StoryProgressData data = (start ?? AfterStory3()).Progress.ToData();
            edit(data);
            List<string> warnings = new();
            return (new Game(StoryOpeningObjective.FromData(data, warnings)), warnings);
        }
        void Put(StoryProgressData d, string item, string location) => d.Possessions.Add(new StoryPossessionData { ItemId = item, Location = location });

        Game traded = ReadyToTrade();
        traded.Barter.Trade(ShimTrade);

        var dup = From(d => Put(d, Blanket, OnAdam), traded);
        Check("A traded blanket listed on Adam again goes back to Kell, not to a second trade", dup.Game.At(Blanket) == StoryBarterIds.KellLocation && dup.Game.OneOfEach && dup.Warnings.Count > 0 && dup.Game.Barter.Trade(Diversion) == default, string.Join("; ", dup.Warnings));
        var lostShim = From(d => d.Possessions.RemoveAll(p => p.ItemId == Shim), traded);
        Check("A shim missing after its trade is restored once", lostShim.Game.At(Shim) == OnAdam && lostShim.Game.Progress.CopiesOf(Shim) == 1, string.Join("; ", lostShim.Warnings));
        var lostFlag = From(d => d.Flags.Remove(ShimTrade), traded);
        Check("A shim whose trade was not recorded still counts as traded", lostFlag.Game.Barter.StateOf(Offer(ShimTrade)) == StoryOfferState.Done && lostFlag.Game.At(Blanket) == StoryBarterIds.KellLocation && lostFlag.Game.Progress.CopiesOf(Shim) == 1);
        var lostBlanket = From(d => d.Possessions.RemoveAll(p => p.ItemId == Blanket), ReadyToTrade());
        Check("A collected item missing from the save is restored to Adam", lostBlanket.Game.At(Blanket) == OnAdam && !lostBlanket.Game.Blanket().ProgressChanged, string.Join("; ", lostBlanket.Warnings));
        var odd = From(d => d.Possessions.Single(p => p.ItemId == Ration).Location = "story.storage.nowhere", ReadyToTrade());
        Check("An item in an unknown place is returned to Adam", odd.Game.At(Ration) == OnAdam, string.Join("; ", odd.Warnings));
        var ungranted = From(d => Put(d, Ration, InLocker));
        Check("An item whose grant was not recorded cannot be collected twice", ungranted.Game.At(Ration) == InLocker && !ungranted.Game.Ration().ProgressChanged && ungranted.Game.Progress.CopiesOf(Ration) == 1);
        var both = From(d => Put(d, Photo, InLocker));
        Check("A photo listed in both places is one photo, on Adam", both.Game.Progress.CopiesOf(Photo) == 1 && both.Game.At(Photo) == OnAdam);
        var elsewhere = From(d => d.Possessions.Single(p => p.ItemId == Photo).Location = StoryBarterIds.KellLocation);
        Check("The photo cannot be lost to someone else", elsewhere.Game.At(Photo) == OnAdam);
        var over = From(d => { Put(d, "story.item.future_a", OnAdam); Put(d, "story.item.future_b", OnAdam); });
        Check("A save over the carry limit keeps every item; only new items are refused", over.Game.Barter.Carried.Count == 3 && over.Warnings.Count == 0 && !over.Game.Ration().ProgressChanged && over.Game.Barter.Store(Photo).ProgressChanged);
        var nulls = From(d => { d.Possessions = null!; d.GrantedRewards = null!; });
        Check("Null lists in a hand-edited save are tolerated", nulls.Game.At(Photo) == OnAdam && nulls.Game.Barter.CanUseStorage);
        var again = new List<string>();
        StoryOpeningObjective.FromData(dup.Game.Progress.ToData(), again);
        Check("A repaired save needs no second repair", again.Count == 0, string.Join("; ", again));
    }

    // ------------------------------------------------------------ facility

    private void FacilityLoop(string temp)
    {
        string root = Path.Combine(temp, "no-characters");
        Directory.CreateDirectory(root);
        using StoryCharacterAssetLibrary library = new(new[] { root });
        using DetentionPopulation population = new();
        using DetentionFacilityScene scene = new();
        Game g = AfterStory3();
        StoryChoicePrompt? prompt = null;
        List<StoryInteractionResult> results = new();
        List<StationInteraction> list = new();
        void Enter()
        {
            scene.ResetSession();
            population.Populate(scene, library);
            prompt = null;
            g.Barter.ResetTransientState();
            Rebuild();
        }
        void Rebuild() => list = StoryOpeningInteractions.Build(scene.BuildInteractions(_ => { }), population.Characters, g.Progress, results.Add,
            new StoryPlanningHooks(g.Planning, p => prompt = p, _ => { }, () => { }, g.Barter));
        StationInteraction Find(string id) => list.Single(i => i.Id == id);
        // Uses the production targeting from a place Adam can really stand.
        void Press(string id, Vector3 stand)
        {
            Vector3 look = Find(id).Position - stand;
            look.Y = 0;
            bool clear = !scene.Geometry.OverlapsSolid(stand, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out string hit) && !scene.OverlapsCharacter(stand, CapsuleControllerMath.Radius, out _);
            StationInteraction? target = StoryInteractionTargeting.FindTarget(list, stand, Vector3.Normalize(look));
            Check($"Standing clear and looking selects {id}", clear && target?.Id == id, $"{target?.Id ?? "none"} {hit}");
            target?.Action();
            Rebuild();
        }
        void Reply(int index)
        {
            StoryChoicePrompt open = prompt!;
            results.Add(g.Barter.Choose(open.Choices[index].Id, out prompt));
            Rebuild();
        }
        Vector3 atLocker = new(-4.7f, 0, 13.35f), atBunk = new(-4.45f, 0, 11.5f), atCounter = new(22.4f, 0, 31.9f), atKell = new(1.9f, 0, 8.6f), atVasko = new(-6.9f, 0, 27.3f);

        Enter();
        int count = list.Count;
        Check("Bunk and mess counter say what they give", Find(StoryBarterIds.BunkInteractionId).ActionLabel.Contains("blanket") && Find(StoryBarterIds.CounterInteractionId).ActionLabel.Contains("ration bar") && Find(StoryOpeningIds.LockerInteractionId).ActionLabel.Contains("store"));
        Vector3[] besideBunk = { new(-4.4f, 0, 10.9f), new(-4.4f, 0, 11.5f), new(-4.25f, 0, 11.85f), new(-4.1f, 0, 11.3f) };
        Check("The blanket can be taken from anywhere beside the bunk, and not from the locker", besideBunk.All(p =>
                !scene.Geometry.OverlapsSolid(p, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out _)
                && StoryInteractionTargeting.FindTarget(list, p, Vector3.Normalize(Find(StoryBarterIds.BunkInteractionId).Position - p))?.Id == StoryBarterIds.BunkInteractionId)
            && !Find(StoryBarterIds.BunkInteractionId).IsInRange(atLocker));
        Press(StoryBarterIds.CounterInteractionId, atCounter);
        Check("The counter hands over the ration bar once", g.At(Ration) == OnAdam && !Find(StoryBarterIds.CounterInteractionId).ActionLabel.Contains("take"));
        Press(StoryBarterIds.BunkInteractionId, atBunk);
        Check("With full hands the blanket stays on the bunk", g.At(Blanket) == null && Find(StoryBarterIds.BunkInteractionId).ActionLabel.Contains("blanket"), results.Last().Line);
        Press(StoryOpeningIds.LockerInteractionId, atLocker);
        Reply(0);
        Check("The photo goes into the locker through the panel", g.At(Photo) == InLocker && prompt != null);
        Press(StoryBarterIds.BunkInteractionId, atBunk);
        Check("Now the blanket fits", g.At(Blanket) == OnAdam && g.Barter.Carried.Count == 2);

        string items = g.Items;
        population.Clear();
        Enter();
        Check("Leaving and re-entering keeps the items where they were, without duplicates", g.Items == items && list.Count == count && list.Select(i => i.Id).Distinct().Count() == count && !g.Blanket().ProgressChanged && !g.Ration().ProgressChanged, items);

        Press(Vasko, atVasko);
        Reply(0);
        Check("Vasko's trade works through talking to him", g.Progress.HasFlag(Info) && prompt == null);
        Press(Kell, atKell);
        Reply(1);
        Check("'Not now' keeps the offer open", g.At(Blanket) == OnAdam && g.Barter.BeginConversation(Kell) != null);
        Press(Kell, atKell);
        Reply(0);
        Check("Kell's trade works through talking to him", g.At(Shim) == OnAdam && g.Barter.IsComplete && results.Last().ObjectiveCompleted);
        prompt = null;
        int revision = g.Progress.Revision;
        for (int i = 0; i < 4; i++) { Find(Kell).Action(); Find(Vasko).Action(); Find(StoryBarterIds.BunkInteractionId).Action(); Find(StoryBarterIds.CounterInteractionId).Action(); }
        Check("Using everything again gives lines, not trades or items", prompt == null && g.Progress.Revision == revision && g.OneOfEach);

        string[] restricted = scene.Doors.Values.Where(d => d.Restricted).Select(d => d.Id).ToArray();
        Check("With the shim and every trade done, all restricted doors still refuse Adam", restricted.Length > 0 && !scene.InspectionOverride
            && restricted.All(id => scene.GetDoorController(id).State == StationDoorState.Closed && !scene.TryOperateDoor(id, out _)), $"{restricted.Length} restricted doors");
        Check("Everyone and everything the loop needs is in prisoner areas", new[] { atLocker, atBunk, atCounter, atKell, atVasko }.All(p => scene.AreaAt(p)?.PrisonerAccessible == true));
        Game inspected = new(StoryOpeningObjective.CreateNew());
        scene.InspectionOverride = true;
        Check("The dev inspection override opens no storage or trade", !inspected.Barter.CanUseStorage && inspected.Barter.OpenLocker() == null && inspected.Barter.BeginConversation(Kell) == null);
    }
}
