#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roguelancer;

/// <summary>
/// Stable checkpoint ids, written to the story save as <c>checkpoint_id</c>.
/// Never rename, reuse or remove one: existing saves name them.
/// </summary>
public static class StoryCheckpointIds
{
    public const string WakeInCell = "story.checkpoint.wake_in_cell";
    public const string SettledIn = "story.checkpoint.settled_in";
    public const string WhispersOfEscape = "story.checkpoint.whispers_of_escape";
    public const string TradesSettled = "story.checkpoint.trades_settled";
    /// <summary>Everything before the escape is done. STORY7 starts its attempts from here.</summary>
    public const string ReadyForEscape = "story.checkpoint.ready_for_escape";
}

/// <summary>
/// A named point in the campaign. It is reached when every objective in
/// <paramref name="RequiredObjectives"/> is complete, so it is always backed by
/// durable campaign facts and never by scene order or runtime state.
/// </summary>
public sealed record StoryCheckpoint(string Id, string Title, string Summary, string SpawnId, IReadOnlyList<string> RequiredObjectives)
{
    public bool IsReached(StoryOpeningObjective progress) => RequiredObjectives.All(progress.IsObjectiveCompleted);
}

/// <summary>
/// The checkpoint catalog, in campaign order. Adding one is a new id and a new
/// entry here; saves without it still load, because the checkpoint is worked
/// out from completed objectives (docs/story/STORY6_CAMPAIGN_AND_CHECKPOINTS.md).
/// </summary>
public static class StoryCheckpoints
{
    public static IReadOnlyList<StoryCheckpoint> All { get; } = new[]
    {
        InCell(StoryCheckpointIds.WakeInCell, "A New Prisoner", "Adam wakes in cell A-3."),
        InCell(StoryCheckpointIds.SettledIn, "Settled In", "Adam has his locker and his holo-photo back.",
            StoryOpeningIds.ObjectiveId),
        InCell(StoryCheckpointIds.WhispersOfEscape, "Whispers of Escape", "Adam and Kell know when Reyes looks away.",
            StoryOpeningIds.ObjectiveId, StoryEscapeIds.ObjectiveId),
        InCell(StoryCheckpointIds.TradesSettled, "Everything Has a Price", "Adam has traded for what he needs.",
            StoryOpeningIds.ObjectiveId, StoryEscapeIds.ObjectiveId, StoryBarterIds.ObjectiveId),
        InCell(StoryCheckpointIds.ReadyForEscape, "The Toll Is Settled", "Dray is dealt with. The way out is next.",
            StoryOpeningIds.ObjectiveId, StoryEscapeIds.ObjectiveId, StoryBarterIds.ObjectiveId, StoryBrawlIds.ObjectiveId),
    };

    private static StoryCheckpoint InCell(string id, string title, string summary, params string[] required) =>
        new(id, title, summary, DetentionFacilityScene.AdamSpawnId, required);

    public static StoryCheckpoint? Find(string? id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>The furthest checkpoint the campaign facts support. The first one always applies.</summary>
    public static StoryCheckpoint Reached(StoryOpeningObjective progress) => All.Last(c => c.IsReached(progress));
}

/// <summary>
/// Everything that belongs to one escape attempt and to nothing else: alarm
/// raised, key taken, door forced. It exists only in memory and is never saved.
///
/// The rule for STORY7: a fact that must outlast a failed attempt goes into the
/// campaign (<see cref="StoryOpeningObjective"/>) and is saved at once;
/// everything else is a mark here and is gone when the attempt ends. The prefix
/// keeps the two apart: the campaign refuses attempt ids, and an attempt
/// refuses campaign ids. How an attempt ends, and what it costs, is not decided here.
/// </summary>
public sealed class StoryEscapeAttempt
{
    public const string IdPrefix = "story.attempt.";
    private readonly HashSet<string> _marks = new(StringComparer.Ordinal);

    public bool IsActive { get; private set; }
    public IReadOnlyCollection<string> Marks => _marks;

    public static bool OwnsId(string id) => id.StartsWith(IdPrefix, StringComparison.Ordinal);
    public static bool CanBegin(StoryOpeningObjective progress) => StoryCheckpoints.Find(StoryCheckpointIds.ReadyForEscape)!.IsReached(progress);

    /// <summary>Starts clean. Marks of an earlier attempt never carry over.</summary>
    public bool Begin(StoryOpeningObjective progress)
    {
        End();
        IsActive = CanBegin(progress);
        return IsActive;
    }

    public bool Mark(string id)
    {
        if (!OwnsId(id)) throw new ArgumentException($"'{id}' is not an attempt id ({IdPrefix}*)", nameof(id));
        return IsActive && _marks.Add(id);
    }

    public bool Has(string id) => _marks.Contains(id);

    /// <summary>Ends the attempt, whatever the reason. The campaign is not touched.</summary>
    public void End()
    {
        IsActive = false;
        _marks.Clear();
    }
}

public enum StoryCampaignSlotStatus
{
    Empty,
    Ready,
    /// <summary>From a newer build, or from another campaign.</summary>
    Unsupported,
    Damaged,
    /// <summary>The file exists but could not be opened now.</summary>
    Unavailable,
}

/// <summary>
/// What the Story Mode menu knows about the save slot. Reading it changes
/// nothing on disk. Continue is offered only for <see cref="StoryCampaignSlotStatus.Ready"/>,
/// so a save is either loaded whole or not at all.
/// </summary>
public sealed record StoryCampaignSlot(StoryCampaignSlotStatus Status, StoryProgressData? Data, StoryCheckpoint? Checkpoint, string Message, string Detail = "")
{
    public bool CanContinue => Status == StoryCampaignSlotStatus.Ready;
    public bool HasFile => Status != StoryCampaignSlotStatus.Empty;

    public static StoryCampaignSlot Read(StoryProgressStore store)
    {
        StoryProgressLoadStatus status = store.Inspect(out StoryProgressData? data, out string detail);
        switch (status)
        {
            case StoryProgressLoadStatus.NotFound:
                return new(StoryCampaignSlotStatus.Empty, null, null, "No saved campaign yet. Choose New to begin.");
            case StoryProgressLoadStatus.NewerVersion:
                return new(StoryCampaignSlotStatus.Unsupported, null, null, "This campaign was saved by a newer version of the game and cannot be continued here. The file has not been changed.", detail);
            case StoryProgressLoadStatus.Unavailable:
                return new(StoryCampaignSlotStatus.Unavailable, null, null, "The saved campaign cannot be read right now. Another program may be using the file. It has not been changed.", detail);
            case StoryProgressLoadStatus.Corrupt:
                return Damaged(detail);
        }
        if (data!.CampaignId != StoryOpeningIds.CampaignId)
            return new(StoryCampaignSlotStatus.Unsupported, null, null, "The saved file belongs to a different campaign and cannot be continued here. It has not been changed.", $"campaign id '{data.CampaignId}'");
        if (FindDamage(data) is { } damage) return Damaged(damage);
        StoryCheckpoint checkpoint = StoryCheckpoints.Reached(StoryOpeningObjective.FromData(data, new List<string>()));
        return new(StoryCampaignSlotStatus.Ready, data, checkpoint, string.Empty);
    }

    private static StoryCampaignSlot Damaged(string detail) =>
        new(StoryCampaignSlotStatus.Damaged, null, null, "The saved campaign is damaged and cannot be continued. The file has not been changed.", detail);

    /// <summary>
    /// Valid JSON that no build would write: loading it would quietly reset part
    /// of the campaign. Every build since STORY2 writes all lists and at least
    /// the holo-photo.
    /// </summary>
    private static string? FindDamage(StoryProgressData data)
    {
        if (!Enum.TryParse(data.ObjectiveStep, ignoreCase: false, out StoryOpeningStep step) || step.ToString() != data.ObjectiveStep) return $"unknown objective step '{data.ObjectiveStep}'";
        if (data.Flags == null || data.CompletedObjectives == null || data.GrantedRewards == null || data.Possessions == null) return "a progress list is missing";
        if (data.Flags.Concat(data.CompletedObjectives).Concat(data.GrantedRewards).Any(string.IsNullOrWhiteSpace)) return "a progress entry is empty";
        if (data.Possessions.Any(p => p == null || string.IsNullOrWhiteSpace(p.ItemId) || string.IsNullOrWhiteSpace(p.Location))) return "a possession is incomplete";
        return data.Possessions.Any(p => p.ItemId == StoryOpeningIds.PhotoItemId) ? null : "the possessions are missing";
    }
}
