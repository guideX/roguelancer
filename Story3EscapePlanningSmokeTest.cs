#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>
/// STORY3 ("Whispers of Escape") headless coverage: unlock after STORY2, both
/// dialogue choices, deferral and return, the bounded observation (including
/// the ways it must not complete), STORY2 save compatibility, save/reload,
/// restricted access, and patrol safety on the real facility collision. No
/// graphics device is used.
/// </summary>
internal sealed class Story3EscapePlanningSmokeTest
{
    private const string Tag = "[STORY3 SMOKE]";
    private const float Dt = 1.0f / 30.0f;
    private const string Kell = StoryOpeningIds.NeighbourNpcId;
    private const string Reyes = StoryOpeningIds.BlockGuardNpcId;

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
        string temp = Path.Combine(Path.GetTempPath(), $"roguelancer_story3_{Environment.ProcessId}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            UnlockAndChoices();
            ObjectiveFlow();
            SaveCompatibility(temp);
            Interactions(temp);
            Observation(temp);
            PatrolRoutes(temp);
            PatrolSafety(temp);
            RestrictedAccess(temp);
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

    private static StoryOpeningObjective CompletedOpening()
    {
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        o.Talk(Kell);
        o.Talk(Reyes);
        o.UseLocker();
        return o;
    }

    // ------------------------------------------------------------ dialogue

    private void UnlockAndChoices()
    {
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        StoryEscapePlanning p = new(o);
        Check("Locked before 'Settling In' starts", p.Step == StoryEscapeStep.Locked && p.BeginConversation(Kell) == null && p.Talk(Kell) == null && p.TargetId == null);
        o.Talk(Kell);
        o.Talk(Reyes);
        Check("Still locked while 'Settling In' is in progress", p.Step == StoryEscapeStep.Locked && p.BeginConversation(Kell) == null);
        Check("Choosing or recording while locked changes nothing", p.Choose(StoryEscapeIds.ExploreChoiceId) == default && p.RecordRoundWatched() == default && !o.HasFlag(StoryEscapeIds.AcceptedFlag));
        o.UseLocker();
        Check("Completing 'Settling In' unlocks the talk and points at Kell", p.Step == StoryEscapeStep.TalkToKell && p.TargetId == Kell && !p.IsDeferred);

        int revision = o.Revision;
        StoryChoicePrompt? prompt = p.BeginConversation(Kell);
        Check("Kell offers two clear choices: explore or defer", prompt != null && prompt.Speaker == "Kell"
            && prompt.Choices.Select(c => c.Id).SequenceEqual(new[] { StoryEscapeIds.ExploreChoiceId, StoryEscapeIds.DeferChoiceId }), string.Join(" | ", prompt?.Choices.Select(c => c.Text) ?? Array.Empty<string>()));
        Check("Opening the prompt (or stepping away from it) changes nothing", o.Revision == revision && p.Step == StoryEscapeStep.TalkToKell && !p.IsDeferred);
        Check("Nobody else offers the talk", StoryOpeningObjective.InteractiveNpcNames.Keys.Where(id => id != Kell).All(id => p.BeginConversation(id) == null && p.Talk(id) == null));
        Check("An unknown choice is ignored", p.Choose("nonsense") == default && o.Revision == revision);

        StoryInteractionResult later = p.Choose(StoryEscapeIds.DeferChoiceId);
        Check("Deferring is acknowledged and saved, and the talk stays open", later.ProgressChanged && later.Line.Length > 0 && p.IsDeferred && p.Step == StoryEscapeStep.TalkToKell && p.TargetId == Kell, later.Display);
        StoryChoicePrompt? again = p.BeginConversation(Kell);
        Check("Returning to Kell offers the same choices with a different opening line", again != null && again.Choices.Count == 2 && again.Line != prompt!.Line, again?.Line ?? "none");
        StoryInteractionResult laterAgain = p.Choose(StoryEscapeIds.DeferChoiceId);
        Check("Deferring repeatedly adds nothing", !laterAgain.ProgressChanged && p.BeginConversation(Kell) != null && o.ToData().Flags.Count(f => f == StoryEscapeIds.DeferredFlag) == 1);

        StoryInteractionResult yes = p.Choose(StoryEscapeIds.ExploreChoiceId);
        Check("Exploring after deferring starts the observation objective", yes.ProgressChanged && !yes.ObjectiveCompleted && p.Step == StoryEscapeStep.WatchTheRound && p.TargetId == StoryEscapeIds.WatchSpotId && !p.IsDeferred && !o.HasFlag(StoryEscapeIds.DeferredFlag), yes.Display);
        Check("The choice cannot be reopened or undone once accepted", p.BeginConversation(Kell) == null && p.Choose(StoryEscapeIds.DeferChoiceId) == default && p.Step == StoryEscapeStep.WatchTheRound);

        StoryEscapePlanning direct = new(CompletedOpening());
        direct.Choose(StoryEscapeIds.ExploreChoiceId);
        Check("Exploring straight away works without deferring first", direct.Step == StoryEscapeStep.WatchTheRound);
    }

    private void ObjectiveFlow()
    {
        StoryOpeningObjective o = CompletedOpening();
        StoryEscapePlanning p = new(o);
        List<string> texts = new() { p.StepText, p.BeginConversation(Kell)!.Line };
        texts.AddRange(p.BeginConversation(Kell)!.Choices.Select(c => c.Text));
        texts.Add(p.Choose(StoryEscapeIds.DeferChoiceId).Display);
        texts.Add(p.StepText);
        texts.Add(p.BeginConversation(Kell)!.Line);
        texts.Add(p.Choose(StoryEscapeIds.ExploreChoiceId).Display);
        texts.Add(p.StepText);
        StoryInteractionResult early = p.Talk(Kell)!.Value;
        texts.Add(early.Display);
        Check("Going back to Kell without watching does not complete anything", !early.ProgressChanged && p.Step == StoryEscapeStep.WatchTheRound, early.Display);
        StoryInteractionResult watched = p.RecordRoundWatched();
        texts.Add(watched.Display);
        texts.Add(p.StepText);
        Check("A watched round moves on to reporting to Kell", watched.ProgressChanged && !watched.ObjectiveCompleted && p.Step == StoryEscapeStep.ReportToKell && p.TargetId == Kell, watched.Display);
        Check("The detail is not known before Kell explains it", !o.HasFlag(StoryEscapeIds.ArchPauseKnownFlag));
        Check("Recording a second round changes nothing", p.RecordRoundWatched() == default);
        StoryInteractionResult payoff = p.Talk(Kell)!.Value;
        texts.Add(payoff.Display);
        texts.Add(p.StepText);
        Check("Kell's payoff completes the objective and records the detail", payoff.ProgressChanged && payoff.ObjectiveCompleted && p.IsComplete && o.HasFlag(StoryEscapeIds.ArchPauseKnownFlag) && p.TargetId == null, payoff.Display);
        Check("The dialogue states the pause the guard really makes", payoff.Line.StartsWith("Eight seconds", StringComparison.Ordinal) && StoryGuardPatrolPlan.ArchPauseSeconds == 8.0f && watched.Line.Contains("eight seconds"));
        int revision = o.Revision;
        StoryInteractionResult a = p.Talk(Kell)!.Value, b = p.Talk(Kell)!.Value;
        texts.Add(a.Display);
        texts.Add(b.Display);
        Check("Talking on afterwards repeats no completion or reward", !a.ProgressChanged && !b.ProgressChanged && a.Line != b.Line && o.Revision == revision
            && o.ToData().CompletedObjectives.Count(c => c == StoryEscapeIds.ObjectiveId) == 1 && o.CopiesOf(StoryOpeningIds.PhotoItemId) == 1);
        Check("All STORY3 text is ASCII (the HUD font has no fallback glyph)", texts.All(t => t.All(c => c < 128)));
    }

    // ------------------------------------------------------------ saves

    private static (StoryOpeningObjective Progress, StoryEscapePlanning Planning, List<string> Warnings, StoryProgressLoadStatus Status) Load(string path)
    {
        List<string> warnings = new();
        StoryProgressLoadStatus status = new StoryProgressStore(path).TryLoad(out StoryProgressData? data, out _);
        StoryOpeningObjective o = StoryOpeningObjective.FromData(data, warnings);
        return (o, new StoryEscapePlanning(o), warnings, status);
    }

    private void SaveCompatibility(string temp)
    {
        string path = Path.Combine(temp, "story_save.json");
        File.WriteAllText(path, Story2CompletedSave);
        var old = Load(path);
        Check("A completed STORY2 save loads without repair, keeps 'Settling In' and offers the talk",
            old.Status == StoryProgressLoadStatus.Loaded && old.Warnings.Count == 0 && old.Progress.IsComplete && old.Progress.CopiesOf(StoryOpeningIds.PhotoItemId) == 1
            && old.Progress.LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.AdamLocation && old.Planning.Step == StoryEscapeStep.TalkToKell);

        File.WriteAllText(path, Story2CompletedSave.Replace("\"Completed\"", "\"AskGuardToReleaseLocker\"").Replace("[ \"story2.objective.settling_in\" ]", "[]")
            .Replace("[ \"story2.flag.locker_a3_released\" ]", "[]").Replace("[ \"story2.reward.locker_a3_effects\" ]", "[]").Replace("story.person.adam", "story.storage.locker_a3"));
        var mid = Load(path);
        Check("A STORY2 save from the middle of 'Settling In' resumes there with the talk still locked", mid.Warnings.Count == 0 && mid.Progress.Step == StoryOpeningStep.AskGuardToReleaseLocker && mid.Planning.Step == StoryEscapeStep.Locked);
        mid.Progress.Talk(Reyes);
        mid.Progress.UseLocker();
        Check("Finishing it from that save unlocks the talk", mid.Planning.Step == StoryEscapeStep.TalkToKell);

        // Every STORY3 state survives save -> load, starting from the STORY2 save.
        File.WriteAllText(path, Story2CompletedSave);
        StoryOpeningObjective o = Load(path).Progress;
        StoryEscapePlanning p = new(o);
        StoryProgressStore store = new(path);
        void RoundTrip(string label, Func<StoryEscapePlanning, bool> expected)
        {
            bool saved = store.TrySave(o.ToData(), out string failure);
            var loaded = Load(path);
            Check($"Save and reload: {label}", saved && loaded.Warnings.Count == 0 && loaded.Planning.Step == p.Step && loaded.Planning.IsDeferred == p.IsDeferred && expected(loaded.Planning)
                && loaded.Progress.IsComplete && loaded.Progress.Revision == 0, $"{loaded.Planning.Step} {failure}");
            o = loaded.Progress; // carry on from the reloaded game
            p = loaded.Planning;
        }
        p.Choose(StoryEscapeIds.DeferChoiceId);
        RoundTrip("deferred, and still open", x => x.IsDeferred && x.BeginConversation(Kell) != null);
        p.Choose(StoryEscapeIds.ExploreChoiceId);
        RoundTrip("accepted, watch the round", x => x.Step == StoryEscapeStep.WatchTheRound);
        p.RecordRoundWatched();
        RoundTrip("round watched, report to Kell", x => x.Step == StoryEscapeStep.ReportToKell);
        p.Talk(Kell);
        RoundTrip("completed", x => x.IsComplete && x.BeginConversation(Kell) == null && !x.Talk(Kell)!.Value.ProgressChanged);
        RoundTrip("completed, saved twice", x => x.IsComplete);

        StoryProgressData data = o.ToData();
        Check("No duplicated flags, objectives or rewards after repeated saves", data.Flags.Distinct().Count() == data.Flags.Count && data.CompletedObjectives.Count == 2 && data.GrantedRewards.Count == 1 && data.Possessions.Count == 1,
            $"{data.Flags.Count} flags, {string.Join(",", data.CompletedObjectives)}");
        Check("The schema version is unchanged, so STORY2 builds can still read the save", data.SchemaVersion == 1 && data.ObjectiveId == StoryOpeningIds.ObjectiveId && data.ObjectiveStep == "Completed");

        StoryOpeningObjective odd = StoryOpeningObjective.FromData(new StoryProgressData { ObjectiveStep = "Completed", Flags = { StoryEscapeIds.RoundWatchedFlag, StoryEscapeIds.DeferredFlag } }, new List<string>());
        StoryEscapePlanning oddPlan = new(odd);
        Check("A save with an inconsistent leftover deferral resumes at the furthest step", oddPlan.Step == StoryEscapeStep.ReportToKell && !oddPlan.IsDeferred);
    }

    // ------------------------------------------------------------ facility

    private sealed class World : IDisposable
    {
        private readonly StoryCharacterAssetLibrary _library;
        public readonly DetentionFacilityScene Scene = new();
        public readonly DetentionPopulation Population = new();

        public World(string temp)
        {
            string root = Path.Combine(temp, "no-characters");
            Directory.CreateDirectory(root);
            _library = new StoryCharacterAssetLibrary(new[] { root });
            Enter();
        }

        public void Enter()
        {
            Scene.ResetSession();
            Population.Populate(Scene, _library);
        }

        public OnFootCharacter Guard => Population.Find(Reyes)!;
        public StoryGuardPatrol Patrol => Population.FindPatrol(Reyes)!;

        /// <summary>Runs until the condition holds; false when it did not within the limit.</summary>
        public bool RunUntil(Func<bool> condition, Vector3? player = null, float seconds = 90.0f)
        {
            for (float t = 0; t < seconds; t += Dt)
            {
                if (condition()) return true;
                Population.Update(Dt, player);
            }
            return condition();
        }

        public void Dispose()
        {
            Population.Dispose();
            _library.Dispose();
            Scene.Dispose();
        }
    }

    private void Interactions(string temp)
    {
        using World w = new(temp);
        StoryOpeningObjective o = CompletedOpening();
        StoryEscapePlanning p = new(o);
        List<StoryInteractionResult> results = new();
        List<string> talks = new();
        StoryChoicePrompt? prompt = null;
        int watches = 0;
        List<StationInteraction> Build() => StoryOpeningInteractions.Build(w.Scene.BuildInteractions(_ => { }), w.Population.Characters, o, results.Add,
            new StoryPlanningHooks(p, x => prompt = x, talks.Add, () => watches++));

        List<StationInteraction> list = Build();
        Check("The watch spot is not offered before Adam agrees to it", list.All(i => i.Id != StoryEscapeIds.WatchSpotId));
        Vector3 stand = new(1.9f, 0, 8.6f);
        Vector3 toKell = Vector3.Normalize(w.Population.Find(Kell)!.Position - stand);
        StoryInteractionTargeting.FindTarget(list, stand, toKell)?.Action();
        Check("Pressing E at Kell opens the choice instead of a line", prompt != null && results.Count == 0 && talks.SequenceEqual(new[] { Kell }));
        p.Choose(StoryEscapeIds.ExploreChoiceId);
        list = Build();
        StationInteraction? spot = StoryInteractionTargeting.FindTarget(list, StoryRoundWatch.SpotPosition, Vector3.UnitZ);
        Check("Standing at the bars outside cell A-3 selects the watch spot", spot?.Id == StoryEscapeIds.WatchSpotId, spot?.Id ?? "none");
        spot?.Action();
        Check("Starting to watch does not complete anything by itself", watches == 1 && p.Step == StoryEscapeStep.WatchTheRound);
        Check("The watch spot is in a prisoner area and clear of walls, characters and patrols",
            w.Scene.AreaAt(StoryRoundWatch.SpotPosition)?.PrisonerAccessible == true
            && !w.Scene.Geometry.OverlapsSolid(StoryRoundWatch.SpotPosition, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out _)
            && !w.Scene.OverlapsCharacter(StoryRoundWatch.SpotPosition, CapsuleControllerMath.Radius, out _));

        StationInteraction reyes = list.First(i => i.Id == Reyes);
        Vector3 before = reyes.Position;
        w.RunUntil(() => Vector3.Distance(w.Guard.Position, before) > 3.0f);
        Check("The talk prompt moves with the patrolling guard", reyes.Position == w.Guard.Position && Vector3.Distance(reyes.Position, before) > 3.0f);
        reyes.Action();
        Check("Reyes still has his own dialogue", results.Count == 1 && results[0].Speaker == "Sgt. Reyes" && talks.Last() == Reyes);
        p.RecordRoundWatched();
        Check("The watch spot disappears once the round has been watched", Build().All(i => i.Id != StoryEscapeIds.WatchSpotId));
        Check("Interactions stay unique", Build().Select(i => i.Id).Distinct().Count() == Build().Count);
    }

    /// <summary>Watches with the given behaviour until something is reported, or the time limit.</summary>
    private static StoryWatchEvent Watch(World w, StoryRoundWatch watch, Func<Vector3> look, Func<Vector3> position, float seconds = 120.0f)
    {
        for (float t = 0; t < seconds; t += Dt)
        {
            w.Population.Update(Dt, position());
            StoryWatchEvent e = watch.Update(Dt, position(), look(), w.Guard, w.Patrol, w.Scene);
            if (e != StoryWatchEvent.None) return e;
        }
        return StoryWatchEvent.None;
    }

    private void Observation(string temp)
    {
        using World w = new(temp);
        StoryRoundWatch watch = new();
        Vector3 spot = StoryRoundWatch.SpotPosition;
        Vector3 AtGuard() => w.Guard.Position - spot;

        Check("Nothing is observed unless Adam starts watching", Watch(w, watch, AtGuard, () => spot, 60.0f) == StoryWatchEvent.None && !watch.IsWatching);

        w.Enter();
        watch.Begin();
        float seconds = 0;
        StoryWatchEvent e = StoryWatchEvent.None;
        while (e == StoryWatchEvent.None && seconds < 120.0f)
        {
            e = Watch(w, watch, AtGuard, () => spot, Dt);
            seconds += Dt;
        }
        Check("Keeping Reyes in view through his stop at the arch succeeds", e == StoryWatchEvent.Learned && !watch.IsWatching && seconds > StoryGuardPatrolPlan.ArchPauseSeconds, $"{seconds:0.0} s");

        w.Enter();
        watch.Begin();
        Check("Looking the other way does not count", Watch(w, watch, () => -AtGuard(), () => spot) == StoryWatchEvent.MissedPause && watch.IsWatching);
        Check("A missed stop can be made up on the next round without starting over", Watch(w, watch, AtGuard, () => spot) == StoryWatchEvent.Learned);

        w.Enter();
        w.RunUntil(() => w.Patrol.CurrentPostId == StoryGuardPatrolPlan.ArchPostId, spot);
        w.RunUntil(() => false, spot, 5.0f);
        watch.Begin();
        Check("Joining for only the end of the stop is not enough", Watch(w, watch, AtGuard, () => spot) == StoryWatchEvent.MissedPause);

        w.Enter();
        watch.Begin();
        Check("Walking away stops the observation", Watch(w, watch, AtGuard, () => spot + new Vector3(0, 0, -3.0f)) == StoryWatchEvent.LeftSpot && !watch.IsWatching);
        watch.Begin();
        w.Scene.InspectionOverride = true;
        Check("The dev inspection override cancels the observation", Watch(w, watch, AtGuard, () => spot) == StoryWatchEvent.OverrideActive && !watch.IsWatching);
        w.Scene.InspectionOverride = false;

        bool visible = true;
        w.Enter();
        for (float t = 0; t < 45.0f; t += Dt)
        {
            w.Population.Update(Dt, spot);
            visible &= w.Scene.Geometry.IsSegmentClear(spot + new Vector3(0, 1.6f, 0), w.Guard.Position + new Vector3(0, 1.5f, 0));
        }
        Check("The whole round is visible from the watch spot", visible);
    }

    // ------------------------------------------------------------ patrols

    private void PatrolRoutes(string temp)
    {
        using World w = new(temp);
        Check("Exactly two guards patrol; everyone else keeps his post", w.Population.Patrols.Count == 2 && w.Population.Patrols.Select(p => p.NpcId).Distinct().Count() == 2);
        foreach (StoryPatrolRoute route in StoryGuardPatrolPlan.Routes)
        {
            StoryNpcPlacement placement = w.Population.Find(route.NpcId)!.Placement;
            List<string> problems = new();
            float length = Vector3.Distance(route.First.Position, route.Second.Position);
            string? area = w.Scene.AreaAt(route.First.Position)?.Id;
            for (float d = 0; d <= length; d += 0.1f)
            {
                Vector3 p = Vector3.Lerp(route.First.Position, route.Second.Position, d / length);
                if (w.Scene.Geometry.OverlapsSolid(p, OnFootCharacter.CollisionRadius, OnFootCharacter.Height, out string hit)) problems.Add($"solid {hit}");
                if (w.Scene.AreaAt(p)?.Id != area) problems.Add("leaves its area");
                problems.AddRange(w.Scene.Doors.Values.Where(x => Flat(p, x.InteractionPoint) < 1.0f + OnFootCharacter.CollisionRadius).Select(x => $"near {x.Id}"));
                problems.AddRange(w.Scene.CharacterObstacles.Where(c => c.Id != route.NpcId && Flat(p, c.Position) < 2 * OnFootCharacter.CollisionRadius + 0.1f).Select(c => $"near {c.Id}"));
            }
            Check($"{route.NpcId}: the route stays in {area}, clear of walls, doors and other characters", problems.Count == 0, string.Join("; ", problems.Distinct()));
            float t = Vector3.Dot(placement.Position - route.First.Position, route.Second.Position - route.First.Position) / (length * length);
            Check($"{route.NpcId}: the starting place is on the route", t is >= 0.0f and <= 1.0f && Vector3.Distance(placement.Position, Vector3.Lerp(route.First.Position, route.Second.Position, t)) < 0.01f);
            Check($"{route.NpcId}: Adam can always pass beside the guard", PassableBeside(w, route), "both sides checked along the route");
        }

        // Two full rounds, checked every step.
        foreach (StoryPatrolRoute patrol in StoryGuardPatrolPlan.Routes)
        {
            w.Enter();
            StoryGuardPatrol current = w.Population.FindPatrol(patrol.NpcId)!;
            OnFootCharacter guard = w.Population.Find(patrol.NpcId)!;
            HashSet<string> posts = new();
            int arrivals = 0;
            string? last = null;
            float maxStep = 0, atFirst = 0;
            bool synced = true, clear = true;
            for (float t = 0; t < 100.0f; t += Dt)
            {
                Vector3 before = guard.Position;
                w.Population.Update(Dt);
                maxStep = MathF.Max(maxStep, Vector3.Distance(before, guard.Position));
                synced &= w.Scene.CharacterObstacles.Single(c => c.Id == guard.Id).Position == guard.Position;
                clear &= !w.Scene.Geometry.OverlapsSolid(guard.Position, OnFootCharacter.CollisionRadius, OnFootCharacter.Height, out _);
                if (current.CurrentPostId != null && current.CurrentPostId != last) arrivals++;
                if (current.CurrentPostId == current.Route.First.Id && arrivals == 1) atFirst += Dt;
                last = current.CurrentPostId;
                if (last != null) posts.Add(last);
            }
            Check($"{patrol.NpcId}: keeps walking between both posts", posts.Count == 2 && arrivals >= 4, $"{arrivals} arrivals in 100 s");
            Check($"{patrol.NpcId}: moves smoothly and its collision moves with it", maxStep <= current.Route.MetresPerSecond * Dt + 0.001f && synced && clear, $"max step {maxStep:0.000} m");
            Check($"{patrol.NpcId}: stops as long as the route says", MathF.Abs(atFirst - current.Route.First.PauseSeconds) < 0.15f, $"{atFirst:0.00} s");
        }

        w.Enter();
        Check("Re-entry restarts the patrols without duplicating them", w.Population.Patrols.Count == 2 && w.Population.Characters.All(c => c.Position == c.Placement.Position) && w.Scene.CharacterObstacles.Count == w.Population.Characters.Count);
        w.Population.Clear();
        Check("Leaving removes the patrols", w.Population.Patrols.Count == 0 && w.Scene.CharacterObstacles.Count == 0);
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    /// <summary>At every point of the route there is a free standing place level with the guard on at least one side, joined to the next one.</summary>
    private static bool PassableBeside(World w, StoryPatrolRoute route)
    {
        Vector3 along = Vector3.Normalize(route.Second.Position - route.First.Position);
        Vector3 side = new(-along.Z, 0, along.X);
        float length = Vector3.Distance(route.First.Position, route.Second.Position);
        float gap = OnFootCharacter.CollisionRadius + CapsuleControllerMath.Radius + 0.05f;
        bool Free(float d, float s) => !w.Scene.Geometry.OverlapsSolid(route.First.Position + along * d + side * s, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out _);
        return new[] { -gap, gap }.Any(s => Enumerable.Range(0, (int)(length / 0.1f)).All(i => Free(i * 0.1f, s)));
    }

    private void PatrolSafety(string temp)
    {
        using World w = new(temp);
        float minimum = OnFootCharacter.CollisionRadius + CapsuleControllerMath.Radius;

        // Adam stands in the guard's path: he stops short, waits, then turns back.
        Vector3 blocking = new(1.1f, 0, 20.0f);
        float closest = float.MaxValue;
        bool gaveWay = false, turnedBack = false;
        for (float t = 0; t < 60.0f; t += Dt)
        {
            w.Population.Update(Dt, blocking);
            closest = MathF.Min(closest, Flat(w.Guard.Position, blocking));
            gaveWay |= w.Patrol.State == StoryPatrolState.GivingWay;
            turnedBack |= w.Patrol.CurrentPostId == StoryGuardPatrolPlan.GatePostId;
        }
        Check("A guard never walks into Adam", closest >= minimum, $"closest {closest:0.00} m, contact at {minimum:0.00} m");
        Check("A blocked guard gives way and turns back instead of pushing", gaveWay && turnedBack);
        Check("Once Adam moves, the guard finishes his round", w.RunUntil(() => w.Patrol.CurrentPostId == StoryGuardPatrolPlan.ArchPostId, new Vector3(-1.9f, 0, 11.0f)));

        // Every spot the player needs is usable for the whole round.
        (string Name, Vector3 At)[] needed =
        {
            ("Kell's cell front", new Vector3(1.9f, 0, 8.6f)), ("outside cell A-3", new Vector3(-0.9f, 0, 13.1f)), ("the corridor's centre line", new Vector3(0, 0, 16.0f)),
            ("the north arch", new Vector3(0, 0, 23.5f)), ("the watch spot", StoryRoundWatch.SpotPosition), ("the mess arch", new Vector3(10.0f, 0, 31.0f)),
        };
        foreach ((string name, Vector3 at) in needed)
        {
            w.Enter();
            bool blocked = false, delayed = false;
            for (float t = 0; t < 60.0f; t += Dt)
            {
                w.Population.Update(Dt, at);
                blocked |= w.Scene.OverlapsCharacter(at, CapsuleControllerMath.Radius, out _);
                delayed |= w.Population.Patrols.Any(p => p.State == StoryPatrolState.GivingWay);
            }
            Check($"Adam can stand at {name} for whole rounds without contact or stopping a guard", !blocked && !delayed, $"blocked={blocked} delayed={delayed}");
        }

        // Adam walks straight at the guard along his line, with the real collision rules, and must get by with a sidestep.
        w.Enter();
        Vector3 player = new(1.1f, 0, 22.0f);
        for (float t = 0; t < 40.0f && player.Z > 4.0f; t += Dt)
        {
            bool near = Flat(player, w.Guard.Position) < 1.0f && player.Z > w.Guard.Position.Z;
            Vector3 step = (near ? new Vector3(-1, 0, -0.3f) : new Vector3(0, 0, -1)) * 3.0f * Dt;
            player = w.Scene.ResolveMovement(player, player + step, CapsuleControllerMath.StandingHeight, true, Vector3.Up, out _);
            w.Population.Update(Dt, player);
        }
        Check("Adam can walk past an oncoming guard in the corridor", player.Z <= 4.0f, $"reached z={player.Z:0.0}");

        // A talk only delays the round.
        w.Enter();
        w.RunUntil(() => w.Patrol.State == StoryPatrolState.Walking, null, 1.0f);
        Vector3 speaker = w.Guard.Position + new Vector3(-1.5f, 0, 0);
        Vector3 held = w.Guard.Position;
        w.Patrol.HoldForTalk(speaker, 4.0f);
        w.RunUntil(() => false, speaker, 2.0f);
        Check("A guard stops and faces Adam while they talk", w.Guard.Position == held && w.Patrol.State == StoryPatrolState.Talking && MathF.Abs(w.Guard.YawDegrees + 90.0f) < 1.5f, $"yaw {w.Guard.YawDegrees:0}");
        Check("After the talk the round goes on", w.RunUntil(() => w.Patrol.CurrentPostId != null, speaker, 60.0f));
    }

    private void RestrictedAccess(string temp)
    {
        using World w = new(temp);
        StoryOpeningObjective o = CompletedOpening();
        StoryEscapePlanning p = new(o);
        p.Choose(StoryEscapeIds.ExploreChoiceId);
        StoryRoundWatch watch = new();
        watch.Begin();
        if (Watch(w, watch, () => w.Guard.Position - StoryRoundWatch.SpotPosition, () => StoryRoundWatch.SpotPosition) == StoryWatchEvent.Learned) p.RecordRoundWatched();
        p.Talk(Kell);
        w.RunUntil(() => false, null, 60.0f);
        string[] restricted = w.Scene.Doors.Values.Where(d => d.Restricted).Select(d => d.Id).ToArray();
        Check("Completing STORY3 leaves every restricted door shut and locked", p.IsComplete && !w.Scene.InspectionOverride
            && restricted.All(id => w.Scene.GetDoorController(id).State == StationDoorState.Closed && !w.Scene.TryOperateDoor(id, out _)), $"{restricted.Length} restricted doors");
        Check("Adam's own cell door still works", w.Scene.TryOperateDoor(DetentionFacilityScene.AdamCellDoorId, out _));
    }
}
