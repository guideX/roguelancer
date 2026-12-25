#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>Steps of STORY3, "Whispers of Escape". Locked until "Settling In" is complete.</summary>
public enum StoryEscapeStep
{
    Locked,
    TalkToKell,
    WatchTheRound,
    ReportToKell,
    Completed,
}

/// <summary>Stable STORY3 ids. Saves and later phases key on these.</summary>
public static class StoryEscapeIds
{
    public const string ObjectiveId = "story3.objective.whispers_of_escape";
    public const string ObjectiveTitle = "Whispers of Escape";

    /// <summary>Adam put the talk off. Informational only; it never blocks anything.</summary>
    public const string DeferredFlag = "story3.flag.escape_talk_deferred";
    public const string AcceptedFlag = "story3.flag.escape_talk_accepted";
    public const string RoundWatchedFlag = "story3.flag.reyes_round_watched";
    /// <summary>The planning detail a later escape phase can test for.</summary>
    public const string ArchPauseKnownFlag = "story3.knowledge.reyes_arch_pause";

    public const string WatchSpotId = "story3.watch.cell_a3_bars";
    public const string ExploreChoiceId = "story3.choice.explore";
    public const string DeferChoiceId = "story3.choice.defer";
}

public sealed record StoryChoice(string Id, string Text);

/// <summary>One line with a small set of replies. Not a dialogue tree: choosing always ends the prompt.</summary>
public sealed record StoryChoicePrompt(string Speaker, string Line, IReadOnlyList<StoryChoice> Choices);

/// <summary>
/// Adam's first, quiet step toward escape:
///
///   1. talk to Kell and choose to explore the idea (or put it off, any number of times);
///   2. watch Sergeant Reyes's round from the bars outside cell A-3;
///   3. tell Kell what he saw.
///
/// The step is derived from flags kept in the existing story progress
/// (<see cref="StoryOpeningObjective"/>), so a STORY2 save needs no conversion
/// and the schema version is unchanged. It never touches doors.
/// </summary>
public sealed class StoryEscapePlanning
{
    public const int StepCount = 3;
    private readonly StoryOpeningObjective _progress;
    private int _afterCursor; // transient

    public StoryEscapePlanning(StoryOpeningObjective progress)
    {
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    }

    public StoryEscapeStep Step =>
        !_progress.IsComplete ? StoryEscapeStep.Locked
        : _progress.IsObjectiveCompleted(StoryEscapeIds.ObjectiveId) ? StoryEscapeStep.Completed
        : _progress.HasFlag(StoryEscapeIds.RoundWatchedFlag) ? StoryEscapeStep.ReportToKell
        : _progress.HasFlag(StoryEscapeIds.AcceptedFlag) ? StoryEscapeStep.WatchTheRound
        : StoryEscapeStep.TalkToKell;

    public bool IsUnlocked => Step != StoryEscapeStep.Locked;
    public bool IsComplete => Step == StoryEscapeStep.Completed;
    public bool IsDeferred => Step == StoryEscapeStep.TalkToKell && _progress.HasFlag(StoryEscapeIds.DeferredFlag);
    public int StepNumber => Math.Clamp((int)Step, 1, StepCount);

    public string StepText => Step switch
    {
        StoryEscapeStep.TalkToKell => IsDeferred
            ? "Whenever you are ready, talk to Kell about leaving"
            : "Talk to Kell in cell B-2 about leaving",
        StoryEscapeStep.WatchTheRound => "Watch Sergeant Reyes's round from the bars outside your cell",
        StoryEscapeStep.ReportToKell => "Quietly tell Kell what you saw",
        StoryEscapeStep.Completed => $"Learned: Reyes stops at the arch for {PauseText} seconds, back to the block",
        _ => string.Empty,
    };

    public string? TargetId => Step switch
    {
        StoryEscapeStep.TalkToKell or StoryEscapeStep.ReportToKell => StoryOpeningIds.NeighbourNpcId,
        StoryEscapeStep.WatchTheRound => StoryEscapeIds.WatchSpotId,
        _ => null,
    };

    private static string PauseText => ((int)StoryGuardPatrolPlan.ArchPauseSeconds) switch
    {
        8 => "eight",
        int seconds => seconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>The choice Kell offers, or null when talking to this character needs no choice.</summary>
    public StoryChoicePrompt? BeginConversation(string npcId)
    {
        if (npcId != StoryOpeningIds.NeighbourNpcId || Step != StoryEscapeStep.TalkToKell) return null;
        string line = IsDeferred
            ? "Still here, same as you. Thought any more about that talk?"
            : "Keep your voice down, Reyes is on his round. Some of us think about leaving. You asking, or just passing?";
        return new StoryChoicePrompt("Kell", line, new[]
        {
            new StoryChoice(StoryEscapeIds.ExploreChoiceId, "I'm asking. How would it start?"),
            new StoryChoice(StoryEscapeIds.DeferChoiceId, "Not now. Maybe later."),
        });
    }

    public StoryInteractionResult Choose(string choiceId)
    {
        if (Step != StoryEscapeStep.TalkToKell) return default;
        switch (choiceId)
        {
            case StoryEscapeIds.ExploreChoiceId:
                _progress.RemoveFlag(StoryEscapeIds.DeferredFlag);
                _progress.AddFlag(StoryEscapeIds.AcceptedFlag);
                return new("Kell", "With patience. Reyes walks this block all day, gate to arch and back. Stand at the bars outside your cell and watch one round. Where does he stop, and for how long? Only watch.", true, false);
            case StoryEscapeIds.DeferChoiceId:
                bool changed = _progress.AddFlag(StoryEscapeIds.DeferredFlag);
                return new("Kell", "Smart to think it over. I'm not going anywhere. Come find me when you want to talk.", changed, false);
            default:
                return default;
        }
    }

    /// <summary>STORY3 lines, or null when the character has nothing new and the STORY2 dialogue applies.</summary>
    public StoryInteractionResult? Talk(string npcId)
    {
        if (npcId != StoryOpeningIds.NeighbourNpcId) return null;
        switch (Step)
        {
            case StoryEscapeStep.WatchTheRound:
                return new("Kell", "Not in here. Watch his round from the bars outside your cell, then come back.", false, false);
            case StoryEscapeStep.ReportToKell:
                _progress.AddFlag(StoryEscapeIds.ArchPauseKnownFlag);
                _progress.CompleteObjective(StoryEscapeIds.ObjectiveId);
                return new("Kell", $"{Capitalize(PauseText)} seconds at the arch with his back to us. So for that long only the gate post is watching this block. That's not a plan, but it's where one starts. Not a word to anyone. OBJECTIVE COMPLETE: {StoryEscapeIds.ObjectiveTitle}.", true, true);
            case StoryEscapeStep.Completed:
                string[] lines =
                {
                    $"{Capitalize(PauseText)} seconds. Keep it in your head, never on paper.",
                    "One gap isn't a way out. We wait, and we keep looking.",
                };
                return new("Kell", lines[_afterCursor++ % lines.Length], false, false);
            default:
                return null;
        }
    }

    /// <summary>Records a round watched to its end (see <see cref="StoryRoundWatch"/>).</summary>
    public StoryInteractionResult RecordRoundWatched()
    {
        if (Step != StoryEscapeStep.WatchTheRound) return default;
        _progress.AddFlag(StoryEscapeIds.RoundWatchedFlag);
        return new(string.Empty, $"Reyes stopped at the arch and looked into the common area, his back to the block. You counted {PauseText} seconds before he turned. Kell will want to hear that.", true, false);
    }

    public void ResetTransientState() => _afterCursor = 0;

    private static string Capitalize(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}

public enum StoryWatchEvent { None, LeftSpot, MissedPause, OverrideActive, Learned }

/// <summary>
/// The observation itself (transient, never saved). Adam has to stay at the
/// watch spot and actually keep Reyes in view for most of one full stop at the
/// arch. The dev inspection override cancels it, so an override can never
/// complete the objective.
/// </summary>
public sealed class StoryRoundWatch
{
    /// <summary>In the corridor by the fixed bars of Adam's own cell; sees the whole block.</summary>
    public static readonly Vector3 SpotPosition = new(-1.9f, 0.0f, 11.0f);
    public const float SpotRadius = 1.3f;
    public const float StayRadius = 2.0f;
    public const float RequiredSeconds = StoryGuardPatrolPlan.ArchPauseSeconds * 0.75f;
    /// <summary>cos(50 degrees): Reyes must be roughly on screen, not dead centre.</summary>
    public const float ViewDot = 0.64f;

    private float _seen;
    private bool _pauseStarted;

    public bool IsWatching { get; private set; }
    public bool SeesGuard { get; private set; }
    public string Status { get; private set; } = string.Empty;

    public void Begin()
    {
        Stop();
        IsWatching = true;
        Status = "Watching: keep Reyes in view";
    }

    public void Stop()
    {
        IsWatching = false;
        SeesGuard = false;
        Status = string.Empty;
        _seen = 0.0f;
        _pauseStarted = false;
    }

    public StoryWatchEvent Update(float dt, Vector3 playerPosition, Vector3 viewForward, OnFootCharacter guard, StoryGuardPatrol patrol, DetentionFacilityScene scene)
    {
        if (!IsWatching) return StoryWatchEvent.None;
        if (scene.InspectionOverride)
        {
            Stop();
            return StoryWatchEvent.OverrideActive;
        }
        if (Vector2.Distance(new Vector2(playerPosition.X, playerPosition.Z), new Vector2(SpotPosition.X, SpotPosition.Z)) > StayRadius)
        {
            Stop();
            return StoryWatchEvent.LeftSpot;
        }

        Vector3 toGuard = guard.Position - playerPosition;
        toGuard.Y = 0.0f;
        Vector3 forward = new(viewForward.X, 0.0f, viewForward.Z);
        SeesGuard = toGuard.LengthSquared() > 0.0001f && forward.LengthSquared() > 0.0001f
            && Vector3.Dot(Vector3.Normalize(toGuard), Vector3.Normalize(forward)) >= ViewDot
            && scene.Geometry.IsSegmentClear(playerPosition + new Vector3(0, 1.6f, 0), guard.Position + new Vector3(0, 1.5f, 0));

        if (patrol.CurrentPostId == StoryGuardPatrolPlan.ArchPostId)
        {
            _pauseStarted = true;
            if (SeesGuard && patrol.State == StoryPatrolState.AtPost) _seen += dt;
            Status = SeesGuard ? $"Watching: Reyes has stopped at the arch ({(int)_seen}s)" : "Reyes is out of view";
            return StoryWatchEvent.None;
        }
        if (_pauseStarted)
        {
            bool learned = _seen >= RequiredSeconds;
            _pauseStarted = false;
            _seen = 0.0f;
            if (!learned) return StoryWatchEvent.MissedPause; // keep watching: the next round counts
            Stop();
            return StoryWatchEvent.Learned;
        }
        Status = SeesGuard ? "Watching: Reyes is walking the block" : "Reyes is out of view";
        return StoryWatchEvent.None;
    }
}

/// <summary>What the facility interactions need for STORY3 and, with a barter model, STORY4; omitted, they behave exactly as in STORY2.</summary>
public sealed record StoryPlanningHooks(
    StoryEscapePlanning Planning,
    Action<StoryChoicePrompt> OnPrompt,
    Action<string> OnTalk,
    Action OnWatch,
    StoryBarter? Barter = null,
    StoryBrawl? Brawl = null);
