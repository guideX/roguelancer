#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>Stable STORY5 ids. Saves and later phases key on these.</summary>
public static class StoryBrawlIds
{
    public const string ObjectiveId = "story5.objective.drays_toll";
    public const string ObjectiveTitle = "Dray's Toll";

    /// <summary>An existing STORY2 prisoner, by the newsfeed screen in the common area.</summary>
    public const string DrayNpcId = "npc.prisoner.common_screen";
    public const string DrayName = "Dray (prisoner)";
    public const string AdamFighterId = "story.fighter.adam";

    /// <summary>Adam has beaten Dray at least once.</summary>
    public const string WonFlag = "story5.flag.beat_dray";
    /// <summary>Dray has beaten Adam at least once.</summary>
    public const string LostFlag = "story5.flag.beaten_by_dray";

    public const string FightChoiceId = "story5.choice.fight";
    public const string LeaveChoiceId = "story5.choice.leave";
}

/// <summary>
/// STORY5, "Dray's Toll": word of Adam's trades has reached the prisoner who
/// taxes them. Adam refuses to pay and they fight. Winning and losing both
/// finish the objective, so nothing in the campaign can ever depend on being
/// good at fighting; the characters remember which it was.
///
/// Like STORY3 and STORY4 it keeps no state of its own: the result is two
/// flags and an objective id in the existing story progress. The fight itself
/// (<see cref="MeleeEncounter"/>) is never saved. It never touches possessions
/// or doors.
/// </summary>
public sealed class StoryBrawl
{
    private readonly StoryOpeningObjective _progress;
    private readonly StoryBarter _barter;
    private readonly HashSet<string> _acknowledged = new(StringComparer.Ordinal); // transient

    public StoryBrawl(StoryOpeningObjective progress, StoryBarter barter)
    {
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _barter = barter ?? throw new ArgumentNullException(nameof(barter));
    }

    /// <summary>Dray only takes notice once the trades are done ("Everything Has a Price").</summary>
    public bool IsUnlocked => _barter.IsComplete;
    public bool IsComplete => _progress.IsObjectiveCompleted(StoryBrawlIds.ObjectiveId);
    public bool HasWon => _progress.HasFlag(StoryBrawlIds.WonFlag);
    public bool HasLost => _progress.HasFlag(StoryBrawlIds.LostFlag);
    public string? TargetId => IsUnlocked && !IsComplete ? StoryBrawlIds.DrayNpcId : null;

    public string StepText =>
        !IsUnlocked ? string.Empty
        : !IsComplete ? "Dray wants a cut of your trades. Face him by the newsfeed screen"
        : HasWon ? "Dray went down. Nobody else is asking for a cut"
        : "Dray put you down and calls the toll settled. A rematch is up to you";

    /// <summary>Dray's challenge, or null when he has nothing to say to Adam.</summary>
    public StoryChoicePrompt? BeginConversation(string npcId)
    {
        if (npcId != StoryBrawlIds.DrayNpcId || !IsUnlocked) return null;
        string line = HasWon ? "Back again? I still owe you one. No toll this time, just you and me."
            : HasLost ? "On your feet already? That squares the toll. Unless you want another lesson."
            : "You're the one trading with Kell and Vasko. Nobody trades on this block without paying me. So pay.";
        return new StoryChoicePrompt("Dray", line, new[]
        {
            new StoryChoice(StoryBrawlIds.FightChoiceId, HasWon || HasLost ? "Let's go. (Fight)" : "I'm not paying. (Fight)"),
            new StoryChoice(StoryBrawlIds.LeaveChoiceId, "Not today. (Walk away)"),
        });
    }

    public static bool OwnsChoice(string choiceId) => choiceId.StartsWith("story5.", StringComparison.Ordinal);

    /// <summary>The line for a reply. Walking away costs nothing and changes nothing.</summary>
    public StoryInteractionResult Choose(string choiceId) => choiceId switch
    {
        StoryBrawlIds.FightChoiceId when IsUnlocked => new("Dray", HasWon || HasLost ? "Hands up, then." : "Then I'll take it out of you.", false, false),
        StoryBrawlIds.LeaveChoiceId when IsUnlocked => new("Dray", HasWon ? "Another time." : "Walk, then. I'm here all day. So are you.", false, false),
        _ => default,
    };

    /// <summary>Records a finished fight. Repeating a result changes nothing further.</summary>
    public StoryInteractionResult RecordOutcome(bool won)
    {
        if (!IsUnlocked) return default;
        bool changed = _progress.AddFlag(won ? StoryBrawlIds.WonFlag : StoryBrawlIds.LostFlag);
        bool completed = _progress.CompleteObjective(StoryBrawlIds.ObjectiveId);
        if (changed) _acknowledged.Clear(); // everyone has something new to say
        string suffix = completed ? $" OBJECTIVE COMPLETE: {StoryBrawlIds.ObjectiveTitle}." : string.Empty;
        return won
            ? new(string.Empty, "Dray is down and not getting up in a hurry. He is breathing; he will be fine." + suffix, changed || completed, completed)
            : new(string.Empty, "Your legs go. The last thing you see is Dray stepping back." + suffix, changed || completed, completed);
    }

    public string DrayGetsUpLine => "Dray: Enough. Enough. Keep your trades. You and your friends don't pay.";
    public string DarkText => "Hands under your arms. Boots on the block. A cell door.";
    public string WakeLine => "You come to in cell A-3, sore and in one piece. Reyes had you carried back. Everything you own is where you left it.";

    /// <summary>Each character mentions the fight once per visit, then goes back to ordinary conversation.</summary>
    public StoryInteractionResult? Talk(string npcId)
    {
        if (!IsComplete || _acknowledged.Contains(npcId)) return null;
        (string Speaker, string Line)? said = npcId switch
        {
            StoryOpeningIds.NeighbourNpcId => ("Kell", HasWon
                ? "Dray on the floor. I'd have paid two blankets to see it. Keep those hands ready. The day we go, we may need them."
                : "Heard Dray put you down. Heard you got up, too. That counts for more in here. Watch his shoulder: it drops before the big one."),
            StoryOpeningIds.GossipNpcId => ("Vasko", HasWon
                ? "Over before the gate man could run up the block. Dray's toll is finished, and people know who finished it."
                : "Short fight. Nobody even came running. Next time keep your arms up, and step back when he kicks."),
            StoryOpeningIds.BlockGuardNpcId => ("Sgt. Reyes", HasWon
                ? "Dray says he slipped. You say he slipped. So he slipped. Once."
                : "I had two men carry you home. I won't make a habit of it. Stay out of his reach."),
            StoryOpeningIds.WardenNpcId => ("Warden Hollis", HasWon
                ? "I hear Dray has stopped collecting. I do not thank prisoners for that sort of thing, Adam."
                : "Prisoners settle things. I prefer that they settle them quietly. Rest, Adam."),
            _ => null,
        };
        if (said is not { } reply) return null;
        _acknowledged.Add(npcId);
        return new StoryInteractionResult(reply.Speaker, reply.Line, false, false);
    }

    public void ResetTransientState() => _acknowledged.Clear();

    /// <summary>A recorded result always counts as finished; a finished objective without a result keeps what is known.</summary>
    internal static void Repair(StoryOpeningObjective progress, List<string> warnings)
    {
        bool fought = progress.HasFlag(StoryBrawlIds.WonFlag) || progress.HasFlag(StoryBrawlIds.LostFlag);
        if (fought && progress.CompleteObjective(StoryBrawlIds.ObjectiveId)) warnings.Add("a finished fight with Dray was not recorded as complete; recorded it");
    }

    /// <summary>Heavier than Adam: punches alone take long to unbalance him, so his strikes have to be answered.</summary>
    public static readonly MeleeProfile DrayProfile = new(MaxHealth: 120.0f, MaxPoise: 130.0f, PoisePerSecond: 14.0f, HitSeconds: 0.20f);
    public static readonly MeleeBrainProfile DrayTemper = new(MinPause: 0.15f, MaxPause: 0.60f, GuardChance: 0.45f, HookChance: 0.70f, KickChance: 0.20f);

    /// <summary>Dray keeps his STORY2 place; the open floor in front of the screen is the ring.</summary>
    public static MeleeEncounterSettings Settings(StoryNpcPlacement dray) => new(dray.Position, dray.YawDegrees);
}
