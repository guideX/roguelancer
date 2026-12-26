#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>Steps of Adam's first objective, "Settling In" (STORY2).</summary>
public enum StoryOpeningStep
{
    TalkToNeighbour = 0,
    AskGuardToReleaseLocker = 1,
    CollectEffects = 2,
    Completed = 3,
}

/// <summary>Stable ids used by the STORY2 opening. Saves and later phases key on these.</summary>
public static class StoryOpeningIds
{
    public const string CampaignId = "story.campaign.adam";
    public const string ObjectiveId = "story2.objective.settling_in";
    public const string ObjectiveTitle = "Settling In";

    public const string NeighbourNpcId = "npc.prisoner.cell_b2";
    public const string BlockGuardNpcId = "npc.guard.cellblock_patrol";
    public const string WardenNpcId = DetentionPopulationPlan.WardenNpcId;
    public const string GossipNpcId = "npc.prisoner.common_table_1";

    /// <summary>The existing STORY1 locker interaction in cell A-3.</summary>
    public const string LockerInteractionId = "adam.locker";
    public const string LockerReleasedFlag = "story2.flag.locker_a3_released";

    public const string PhotoItemId = "story.item.adam.holo_photo";
    public const string PhotoItemName = "Faded holo-photo";
    public const string PhotoRewardId = "story2.reward.locker_a3_effects";

    /// <summary>Possession locations. An item is in exactly one of them.</summary>
    public const string LockerLocation = "story.storage.locker_a3";
    public const string AdamLocation = "story.person.adam";
}

/// <summary>One owned item and where it currently is.</summary>
public sealed class StoryPossessionData
{
    [JsonPropertyName("item_id")]
    public string ItemId { get; set; } = string.Empty;

    [JsonPropertyName("location")]
    public string Location { get; set; } = string.Empty;
}

/// <summary>
/// Persisted Story Mode progress. It lives in its own save slot
/// (<see cref="StoryProgressStore"/>), not in the open-world
/// <see cref="SaveGameData"/>, so open-world saves are unchanged. Only
/// persistent campaign state is stored; transient state (door positions, the
/// dev override, dialogue cycling, messages) is rebuilt on every visit, and an
/// escape attempt (<see cref="StoryEscapeAttempt"/>) is never written.
/// </summary>
public sealed class StoryProgressData
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("campaign_id")]
    public string CampaignId { get; set; } = StoryOpeningIds.CampaignId;

    /// <summary>
    /// STORY6: the named checkpoint this save stands at (<see cref="StoryCheckpoints"/>).
    /// Optional: STORY2 to STORY5 saves do not have it, and it is then worked out
    /// from the completed objectives. An id this build does not know means a newer build wrote the save.
    /// </summary>
    [JsonPropertyName("checkpoint_id")]
    public string? CheckpointId { get; set; }

    [JsonPropertyName("objective_id")]
    public string ObjectiveId { get; set; } = StoryOpeningIds.ObjectiveId;

    [JsonPropertyName("objective_step")]
    public string ObjectiveStep { get; set; } = nameof(StoryOpeningStep.TalkToNeighbour);

    [JsonPropertyName("completed_objectives")]
    public List<string> CompletedObjectives { get; set; } = new();

    [JsonPropertyName("flags")]
    public List<string> Flags { get; set; } = new();

    /// <summary>Reward ids already granted. A reward id is granted at most once.</summary>
    [JsonPropertyName("granted_rewards")]
    public List<string> GrantedRewards { get; set; } = new();

    [JsonPropertyName("possessions")]
    public List<StoryPossessionData> Possessions { get; set; } = new();

    [JsonPropertyName("saved_utc")]
    public DateTime SavedUtc { get; set; }
}

/// <summary>What one interaction produced: a line to show and whether persistent progress changed.</summary>
public readonly record struct StoryInteractionResult(string Speaker, string Line, bool ProgressChanged, bool ObjectiveCompleted)
{
    public string Display => string.IsNullOrEmpty(Speaker) ? Line : $"{Speaker}: {Line}";
}

/// <summary>
/// Adam's first objective in LNDF-04, as a small state machine driven only by
/// real interactions (talking to an NPC, opening the locker):
///
///   1. talk to Kell, the neighbour in open cell B-2;
///   2. ask Sergeant Reyes, the block guard, to release locker A-3;
///   3. collect Adam's one permitted personal item from the locker.
///
/// It never touches doors or the dev inspection override, so restricted areas
/// stay restricted. The reward is a single owned item that moves from the
/// locker to Adam; it exists in exactly one place and is granted once.
/// </summary>
public sealed class StoryOpeningObjective
{
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);
    private readonly HashSet<string> _completedObjectives = new(StringComparer.Ordinal);
    private readonly HashSet<string> _grantedRewards = new(StringComparer.Ordinal);
    private readonly List<StoryPossessionData> _possessions = new();
    private readonly Dictionary<string, int> _lineCursor = new(StringComparer.Ordinal); // transient

    private StoryOpeningObjective() { }

    public StoryOpeningStep Step { get; private set; }
    public bool LockerReleased => _flags.Contains(StoryOpeningIds.LockerReleasedFlag);
    public bool IsComplete => Step == StoryOpeningStep.Completed;
    public IReadOnlyList<StoryPossessionData> Possessions => _possessions;
    /// <summary>Increments whenever persistent state changes (the caller saves on change).</summary>
    public int Revision { get; private set; }

    public const int StepCount = 3;
    public int StepNumber => Math.Min((int)Step + 1, StepCount);

    /// <summary>Interactive characters. Everyone else in the facility is background.</summary>
    public static IReadOnlyDictionary<string, string> InteractiveNpcNames { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [StoryOpeningIds.NeighbourNpcId] = "Kell (prisoner, cell B-2)",
        [StoryOpeningIds.BlockGuardNpcId] = "Sergeant Reyes (block guard)",
        [StoryOpeningIds.WardenNpcId] = "Warden Hollis",
        [StoryOpeningIds.GossipNpcId] = "Vasko (prisoner)",
    };

    public static bool IsInteractive(string npcId) => InteractiveNpcNames.ContainsKey(npcId);

    public string StepText => Step switch
    {
        StoryOpeningStep.TalkToNeighbour => "Talk to Kell, your neighbour in cell B-2",
        StoryOpeningStep.AskGuardToReleaseLocker => "Ask Sergeant Reyes to release your locker",
        StoryOpeningStep.CollectEffects => "Collect your personal effects from locker A-3",
        _ => "Complete. Keep your head down and listen for ways out.",
    };

    /// <summary>Interaction or NPC id the current step points at, or null when complete.</summary>
    public string? TargetId => Step switch
    {
        StoryOpeningStep.TalkToNeighbour => StoryOpeningIds.NeighbourNpcId,
        StoryOpeningStep.AskGuardToReleaseLocker => StoryOpeningIds.BlockGuardNpcId,
        StoryOpeningStep.CollectEffects => StoryOpeningIds.LockerInteractionId,
        _ => null,
    };

    public static StoryOpeningObjective CreateNew()
    {
        StoryOpeningObjective objective = new() { Step = StoryOpeningStep.TalkToNeighbour };
        objective._possessions.Add(new StoryPossessionData { ItemId = StoryOpeningIds.PhotoItemId, Location = StoryOpeningIds.LockerLocation });
        return objective;
    }

    public string? LocationOf(string itemId) => _possessions.FirstOrDefault(p => p.ItemId == itemId)?.Location;
    public int CopiesOf(string itemId) => _possessions.Count(p => p.ItemId == itemId);
    public bool HasFlag(string flag) => _flags.Contains(flag);
    public bool WasRewardGranted(string rewardId) => _grantedRewards.Contains(rewardId);

    public bool IsObjectiveCompleted(string objectiveId) => _completedObjectives.Contains(objectiveId);

    // Later objectives (StoryEscapePlanning) keep their progress in this same
    // record, as flags and completed objective ids. STORY2 builds already
    // round-trip ids they do not know, so the schema version is unchanged.
    internal bool AddFlag(string flag) => Changed(_flags.Add(Durable(flag)));
    internal bool RemoveFlag(string flag) => Changed(_flags.Remove(flag));
    internal bool CompleteObjective(string objectiveId) => Changed(_completedObjectives.Add(Durable(objectiveId)));

    // STORY4 (StoryBarter) items. An item is always in exactly one location.
    internal bool RecordGrant(string rewardId) => Changed(_grantedRewards.Add(Durable(rewardId)));

    /// <summary>Moves an item that already exists; an unknown item is never created here.</summary>
    internal bool MoveItem(string itemId, string location)
    {
        StoryPossessionData? item = _possessions.FirstOrDefault(p => p.ItemId == itemId);
        if (item == null || item.Location == location) return false;
        item.Location = location;
        return Changed(true);
    }

    /// <summary>Gives Adam a new item once per reward id, and never a second copy.</summary>
    internal bool GrantItem(string rewardId, string itemId)
    {
        Durable(itemId);
        if (!RecordGrant(rewardId) || CopiesOf(itemId) > 0) return false;
        _possessions.Add(new StoryPossessionData { ItemId = itemId, Location = StoryOpeningIds.AdamLocation });
        return true;
    }

    /// <summary>Load repair only: moves the item, creating it if the save lost it.</summary>
    internal void PutItem(string itemId, string location)
    {
        if (CopiesOf(itemId) > 0) MoveItem(itemId, location);
        else
        {
            _possessions.Add(new StoryPossessionData { ItemId = itemId, Location = location });
            Changed(true);
        }
    }

    /// <summary>STORY6: anything recorded here is saved, so ids of a temporary escape attempt are refused.</summary>
    private static string Durable(string id) => StoryEscapeAttempt.OwnsId(id)
        ? throw new ArgumentException($"'{id}' belongs to an escape attempt and must not enter the campaign", nameof(id))
        : id;

    private bool Changed(bool changed)
    {
        if (changed) Revision++;
        return changed;
    }

    /// <summary>Forgets per-visit dialogue cycling; persistent progress is untouched.</summary>
    public void ResetTransientState() => _lineCursor.Clear();

    // ------------------------------------------------------------ interactions

    public StoryInteractionResult Talk(string npcId)
    {
        switch (npcId)
        {
            case StoryOpeningIds.NeighbourNpcId:
                if (Step == StoryOpeningStep.TalkToNeighbour)
                {
                    Advance(StoryOpeningStep.AskGuardToReleaseLocker);
                    return new("Kell", "Morning, new fish. Intake bagged your things. Whatever they didn't confiscate is in your locker, under a block seal. Ask Sergeant Reyes up the corridor to release it.", true, false);
                }
                return Cycle("Kell", npcId, Step switch
                {
                    StoryOpeningStep.AskGuardToReleaseLocker => new[] { "Reyes. Middle of the block, armour, bad mood. Ask nicely.", "The seal stays on until a guard signs it off. That's the rule." },
                    StoryOpeningStep.CollectEffects => new[] { "Go on, check your locker before they change their minds." },
                    _ => new[]
                    {
                        "Kept something, did you? Hang on to it. Everything has a price in here.",
                        "Some of us think about more than breakfast. When you're ready to talk about leaving, find me.",
                    },
                });

            case StoryOpeningIds.BlockGuardNpcId:
                if (Step == StoryOpeningStep.AskGuardToReleaseLocker)
                {
                    _flags.Add(StoryOpeningIds.LockerReleasedFlag);
                    Advance(StoryOpeningStep.CollectEffects);
                    return new("Sgt. Reyes", "Locker A-3? Fine. Personal effects only; the rest stays confiscated. Seal's off.", true, false);
                }
                return Cycle("Sgt. Reyes", npcId, Step switch
                {
                    StoryOpeningStep.TalkToNeighbour => new[] { "Eyes front, prisoner. The corridor is for walking, not loitering." },
                    StoryOpeningStep.CollectEffects => new[] { "It's unsealed. Don't make me regret it." },
                    _ => new[] { "Lights out at twenty-two hundred. Stay out of trouble.", "Past the gate is Navy country. You don't go there." },
                });

            case StoryOpeningIds.WardenNpcId:
                return Cycle("Warden Hollis", npcId, new[]
                {
                    "You're in my facility now, Adam. Follow the routine and you will find it bearable.",
                    "The doors past the checkpoint stay locked. Don't test them.",
                });

            case StoryOpeningIds.GossipNpcId:
                return Cycle("Vasko", npcId, new[]
                {
                    "The checkpoint changes shift twice a day. Not that I'm counting.",
                    "Everybody in here wants out. Most of them just talk about it.",
                });

            default:
                return new(string.Empty, string.Empty, false, false); // background characters do not talk
        }
    }

    public StoryInteractionResult UseLocker()
    {
        if (!LockerReleased)
            return new(string.Empty, "Locker A-3 is held shut by a Navy block seal. A guard has to release it.", false, false);

        if (Step == StoryOpeningStep.CollectEffects && !WasRewardGranted(StoryOpeningIds.PhotoRewardId)
            && LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.LockerLocation)
        {
            // Move, never copy: the one owned item changes location.
            StoryPossessionData item = _possessions.First(p => p.ItemId == StoryOpeningIds.PhotoItemId);
            item.Location = StoryOpeningIds.AdamLocation;
            _grantedRewards.Add(StoryOpeningIds.PhotoRewardId);
            _completedObjectives.Add(StoryOpeningIds.ObjectiveId);
            Advance(StoryOpeningStep.Completed);
            return new(string.Empty, $"You take your {StoryOpeningIds.PhotoItemName.ToLowerInvariant()} from the locker. Everything else you owned is gone. OBJECTIVE COMPLETE: {StoryOpeningIds.ObjectiveTitle}.", true, true);
        }

        return LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.AdamLocation
            ? new(string.Empty, $"Locker A-3. Empty; your {StoryOpeningIds.PhotoItemName.ToLowerInvariant()} is with you.", false, false)
            : new(string.Empty, "Locker A-3. Unsealed.", false, false);
    }

    private void Advance(StoryOpeningStep next)
    {
        if (next <= Step) return;
        Step = next;
        Revision++;
    }

    private StoryInteractionResult Cycle(string speaker, string npcId, string[] lines)
    {
        _lineCursor.TryGetValue(npcId, out int cursor);
        _lineCursor[npcId] = cursor + 1;
        return new(speaker, lines[cursor % lines.Length], false, false);
    }

    // ------------------------------------------------------------ persistence

    public StoryProgressData ToData() => new()
    {
        SchemaVersion = StoryProgressData.CurrentSchemaVersion,
        CampaignId = StoryOpeningIds.CampaignId,
        CheckpointId = StoryCheckpoints.Reached(this).Id,
        ObjectiveId = StoryOpeningIds.ObjectiveId,
        ObjectiveStep = Step.ToString(),
        CompletedObjectives = _completedObjectives.OrderBy(x => x, StringComparer.Ordinal).ToList(),
        Flags = _flags.OrderBy(x => x, StringComparer.Ordinal).ToList(),
        GrantedRewards = _grantedRewards.OrderBy(x => x, StringComparer.Ordinal).ToList(),
        Possessions = _possessions.Select(p => new StoryPossessionData { ItemId = p.ItemId, Location = p.Location }).ToList(),
        SavedUtc = DateTime.UtcNow,
    };

    /// <summary>
    /// Restores progress and repairs inconsistent data conservatively: an item
    /// is never duplicated and never taken away from Adam, a granted reward
    /// stays granted, and completed progress is never reset.
    /// </summary>
    public static StoryOpeningObjective FromData(StoryProgressData? data, List<string> warnings)
    {
        if (data == null) return CreateNew();
        StoryOpeningObjective o = new();

        if (!Enum.TryParse(data.ObjectiveStep, ignoreCase: false, out StoryOpeningStep step) || !Enum.IsDefined(step))
        {
            warnings.Add($"unknown objective step '{data.ObjectiveStep}'; starting from the first step");
            step = StoryOpeningStep.TalkToNeighbour;
        }
        o.Step = step;
        foreach (string f in data.Flags ?? new()) if (!string.IsNullOrWhiteSpace(f)) o._flags.Add(f);
        foreach (string c in data.CompletedObjectives ?? new()) if (!string.IsNullOrWhiteSpace(c)) o._completedObjectives.Add(c);
        foreach (string r in data.GrantedRewards ?? new()) if (!string.IsNullOrWhiteSpace(r)) o._grantedRewards.Add(r);

        // One entry per item id. Adam's possession wins over storage so a
        // repaired save never removes an item from the player.
        foreach (IGrouping<string, StoryPossessionData> group in (data.Possessions ?? new())
                     .Where(p => p != null && !string.IsNullOrWhiteSpace(p.ItemId))
                     .GroupBy(p => p.ItemId, StringComparer.Ordinal))
        {
            List<StoryPossessionData> entries = group.ToList();
            if (entries.Count > 1) warnings.Add($"{group.Key} was listed {entries.Count} times; kept one copy");
            string location = entries.Any(p => p.Location == StoryOpeningIds.AdamLocation)
                ? StoryOpeningIds.AdamLocation
                : entries.First().Location;
            o._possessions.Add(new StoryPossessionData { ItemId = group.Key, Location = location });
        }

        bool photoWithAdam = o.LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.AdamLocation;
        // STORY4: once "Settling In" is recorded as finished, the locker is
        // storage and the holo-photo may be kept there.
        bool photoStored = o.Step == StoryOpeningStep.Completed && o._grantedRewards.Contains(StoryOpeningIds.PhotoRewardId)
                           && o.LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.LockerLocation;
        bool completed = o.Step == StoryOpeningStep.Completed || o._completedObjectives.Contains(StoryOpeningIds.ObjectiveId)
                         || o._grantedRewards.Contains(StoryOpeningIds.PhotoRewardId) || photoWithAdam;
        if (completed)
        {
            if (o.Step != StoryOpeningStep.Completed) warnings.Add("objective evidence shows completion; step restored to Completed");
            o.Step = StoryOpeningStep.Completed;
            o._completedObjectives.Add(StoryOpeningIds.ObjectiveId);
            o._grantedRewards.Add(StoryOpeningIds.PhotoRewardId);
            o._flags.Add(StoryOpeningIds.LockerReleasedFlag);
            if (o.LocationOf(StoryOpeningIds.PhotoItemId) == null)
            {
                warnings.Add("granted holo-photo missing from possessions; restored to Adam");
                o._possessions.Add(new StoryPossessionData { ItemId = StoryOpeningIds.PhotoItemId, Location = StoryOpeningIds.AdamLocation });
            }
            else if (!photoWithAdam && !photoStored)
            {
                warnings.Add("granted holo-photo was still in storage; moved to Adam");
                o._possessions.First(p => p.ItemId == StoryOpeningIds.PhotoItemId).Location = StoryOpeningIds.AdamLocation;
            }
        }
        else
        {
            if (o.LocationOf(StoryOpeningIds.PhotoItemId) == null)
                o._possessions.Add(new StoryPossessionData { ItemId = StoryOpeningIds.PhotoItemId, Location = StoryOpeningIds.LockerLocation });
            else if (o.LocationOf(StoryOpeningIds.PhotoItemId) != StoryOpeningIds.LockerLocation)
            {
                warnings.Add($"holo-photo had unknown location '{o.LocationOf(StoryOpeningIds.PhotoItemId)}'; returned to locker A-3");
                o._possessions.First(p => p.ItemId == StoryOpeningIds.PhotoItemId).Location = StoryOpeningIds.LockerLocation;
            }
            if (o.Step == StoryOpeningStep.CollectEffects) o._flags.Add(StoryOpeningIds.LockerReleasedFlag);
            if (o.Step < StoryOpeningStep.CollectEffects && o._flags.Contains(StoryOpeningIds.LockerReleasedFlag))
            {
                warnings.Add("locker already released; step advanced to collecting effects");
                o.Step = StoryOpeningStep.CollectEffects;
            }
        }
        StoryBarter.Repair(o, warnings);
        StoryBrawl.Repair(o, warnings);
        // The facts decide; the stored id only names them. STORY5 and older saves have none.
        StoryCheckpoint reached = StoryCheckpoints.Reached(o);
        if (StoryCheckpoints.Find(data.CheckpointId)?.IsReached(o) == false)
            warnings.Add($"checkpoint '{data.CheckpointId}' is ahead of the completed objectives; using '{reached.Id}'");
        o.Revision = 0; // loading is not progress
        return o;
    }
}

/// <summary>Outcome of reading the story save slot.</summary>
public enum StoryProgressLoadStatus
{
    NotFound,
    Loaded,
    /// <summary>A newer schema, or a checkpoint this build does not know.</summary>
    NewerVersion,
    Corrupt,
    /// <summary>Only from <see cref="StoryProgressStore.Inspect"/>: the file could not be opened.</summary>
    Unavailable,
}

/// <summary>
/// Story Mode save slot: a single JSON file beside the open-world save
/// (<c>%LOCALAPPDATA%\Roguelancer\Saves\story_save.json</c>). Writes use the
/// same write-temp-then-replace pattern as <see cref="SaveGameManager"/>.
/// A file from a newer build is never overwritten (the store becomes
/// read-only); an unreadable file is preserved under a <c>.corrupt-*</c> name
/// before a fresh start. A replaced campaign is kept as <c>.previous-*</c>.
/// </summary>
public sealed class StoryProgressStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public StoryProgressStore(string? path = null)
    {
        SavePath = string.IsNullOrWhiteSpace(path) ? GetDefaultPath() : path;
    }

    public string SavePath { get; }
    public bool IsReadOnly { get; private set; }
    public string? PreservedCorruptPath { get; private set; }

    public static string GetDefaultPath()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(root)) root = AppContext.BaseDirectory;
        return Path.Combine(root, "Roguelancer", "Saves", "story_save.json");
    }

    public bool Exists => File.Exists(SavePath);

    /// <summary>Reads the slot without changing anything: no copies, no read-only switch (STORY6 menu).</summary>
    public StoryProgressLoadStatus Inspect(out StoryProgressData? data, out string detail)
    {
        data = null;
        detail = string.Empty;
        if (!File.Exists(SavePath)) return StoryProgressLoadStatus.NotFound;
        try
        {
            StoryProgressData? parsed = JsonSerializer.Deserialize<StoryProgressData>(File.ReadAllText(SavePath), JsonOptions);
            if (parsed == null || parsed.SchemaVersion <= 0) throw new JsonException("missing or invalid schema version");
            if (parsed.SchemaVersion > StoryProgressData.CurrentSchemaVersion)
            {
                detail = $"story save version {parsed.SchemaVersion} is newer than supported version {StoryProgressData.CurrentSchemaVersion}; it will not be overwritten";
                return StoryProgressLoadStatus.NewerVersion;
            }
            if (!string.IsNullOrEmpty(parsed.CheckpointId) && StoryCheckpoints.Find(parsed.CheckpointId) == null)
            {
                detail = $"story save checkpoint '{parsed.CheckpointId}' is unknown to this build; it will not be overwritten";
                return StoryProgressLoadStatus.NewerVersion;
            }
            data = parsed;
            return StoryProgressLoadStatus.Loaded;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            detail = ex.Message;
            return StoryProgressLoadStatus.Corrupt;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            detail = ex.Message;
            return StoryProgressLoadStatus.Unavailable;
        }
    }

    public StoryProgressLoadStatus TryLoad(out StoryProgressData? data, out string detail)
    {
        StoryProgressLoadStatus status = Inspect(out data, out detail);
        if (status == StoryProgressLoadStatus.NewerVersion) IsReadOnly = true;
        if (status is not (StoryProgressLoadStatus.Corrupt or StoryProgressLoadStatus.Unavailable)) return status;

        string reason = detail;
        string preserved = SiblingPath($"corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}");
        try
        {
            File.Copy(SavePath, preserved, overwrite: false);
            PreservedCorruptPath = preserved;
            detail = $"unreadable story save ({reason}); preserved as {preserved}";
        }
        catch (Exception copyEx) when (copyEx is IOException or UnauthorizedAccessException)
        {
            IsReadOnly = true; // could not keep a copy: do not overwrite it either
            detail = $"unreadable story save ({reason}) and it could not be preserved ({copyEx.Message}); it will not be overwritten";
        }
        return StoryProgressLoadStatus.Corrupt;
    }

    /// <summary>
    /// STORY6 New: puts a new campaign in the slot. An existing file, readable
    /// or not, is first copied to <c>.previous-*</c>; if that copy or the write
    /// fails, the slot is left exactly as it was. The caller has asked the player.
    /// </summary>
    public bool TryReplace(StoryProgressData fresh, out string? backupPath, out string failure)
    {
        backupPath = null;
        failure = string.Empty;
        if (File.Exists(SavePath))
        {
            string backup = SiblingPath($"previous-{DateTime.UtcNow:yyyyMMddHHmmssfff}");
            try
            {
                File.Copy(SavePath, backup, overwrite: false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failure = $"the existing save could not be backed up ({ex.Message})";
                return false;
            }
            backupPath = backup;
        }
        if (!TryWrite(fresh, out failure)) return false;
        IsReadOnly = false;
        return true;
    }

    public bool TrySave(StoryProgressData data, out string failure)
    {
        if (!IsReadOnly) return TryWrite(data, out failure);
        failure = "story save slot is read-only for this session";
        return false;
    }

    private string SiblingPath(string tag) => Path.Combine(Path.GetDirectoryName(SavePath) ?? string.Empty,
        $"{Path.GetFileNameWithoutExtension(SavePath)}.{tag}{Path.GetExtension(SavePath)}");

    /// <summary>Writes a complete temporary file, flushes it to disk, then swaps it in. An interruption leaves the old save.</summary>
    private bool TryWrite(StoryProgressData data, out string failure)
    {
        failure = string.Empty;
        string? temp = null;
        try
        {
            data.SchemaVersion = StoryProgressData.CurrentSchemaVersion;
            string directory = Path.GetDirectoryName(SavePath) ?? string.Empty;
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            temp = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(SavePath)}_{Guid.NewGuid():N}.tmp");
            using (FileStream stream = new(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, data, JsonOptions);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, SavePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            failure = ex.Message;
            try { if (temp != null) File.Delete(temp); } catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }
}

/// <summary>
/// Facility target selection. Same in-range rule as
/// <see cref="StationInteractionResolver"/>, but what the player looks at
/// wins: in the cell block a prisoner stands right beside his open cell door,
/// and looking at the prisoner must select the prisoner, not the closer door.
/// Targets inside the look cone are preferred and ranked by how directly they
/// are looked at; only when none is in front of the player does the nearest
/// in-range target (facing-weighted) apply.
/// </summary>
public static class StoryInteractionTargeting
{
    public const float FacingWeight = 2.5f;
    /// <summary>cos(~37 degrees): a target this close to the view direction counts as looked at.</summary>
    public const float LookConeDot = 0.8f;
    public const float LookAngleWeight = 20.0f;

    public static StationInteraction? FindTarget(IReadOnlyList<StationInteraction> interactions, Vector3 playerPosition, Vector3 forward)
    {
        Vector3 flatForward = new(forward.X, 0.0f, forward.Z);
        bool hasForward = flatForward.LengthSquared() > 0.0001f;
        if (hasForward) flatForward.Normalize();

        StationInteraction? bestLooked = null, bestAny = null;
        float bestLookedScore = float.MaxValue, bestAnyScore = float.MaxValue;
        foreach (StationInteraction interaction in interactions)
        {
            if (!interaction.IsInRange(playerPosition)) continue;
            Vector3 offset = interaction.Position - playerPosition;
            float score = offset.LengthSquared();
            offset.Y = 0.0f;
            float dot = 1.0f; // standing on top of a target counts as looking at it
            if (offset.LengthSquared() > 0.0001f && hasForward) dot = Vector3.Dot(Vector3.Normalize(offset), flatForward);
            score += FacingWeight * (1.0f - dot);
            if (score < bestAnyScore)
            {
                bestAny = interaction;
                bestAnyScore = score;
            }
            // Inside the cone the direction looked at dominates; distance only breaks near-ties.
            float lookedScore = LookAngleWeight * (1.0f - dot) + 0.25f * offset.LengthSquared();
            if (dot >= LookConeDot && lookedScore < bestLookedScore)
            {
                bestLooked = interaction;
                bestLookedScore = lookedScore;
            }
        }
        return bestLooked ?? bestAny;
    }
}

/// <summary>
/// Builds the on-foot interactions for the STORY2 opening on top of the
/// facility's own interactions: one "Press E to talk" entry per interactive
/// NPC (the station convention) and the objective-aware cell locker. Nothing
/// is added for background NPCs.
/// </summary>
public static class StoryOpeningInteractions
{
    public const float TalkRadius = 2.4f;
    /// <summary>The bunk's own 1.3 m barely clears its frame; picking something up needs a comfortable reach.</summary>
    public const float CollectRadius = 1.8f;

    public static List<StationInteraction> Build(
        IReadOnlyList<StationInteraction> sceneInteractions,
        IReadOnlyList<OnFootCharacter> population,
        StoryOpeningObjective objective,
        Action<StoryInteractionResult> onResult,
        StoryPlanningHooks? planning = null)
    {
        List<StationInteraction> result = new();
        foreach (StationInteraction interaction in sceneInteractions)
        {
            StoryBarter? barter = planning?.Barter;
            if (interaction.Id == StoryOpeningIds.LockerInteractionId && barter?.CanUseStorage == true)
            {
                result.Add(new StationInteraction(interaction.Id, interaction.Position, interaction.Radius, "Personal locker A-3", "Press E to store or take items",
                    () => planning!.OnPrompt(barter.OpenLocker()!)));
            }
            else if (barter?.CanCollectFrom(interaction.Id) == true)
            {
                string item = interaction.Id == StoryBarterIds.BunkInteractionId ? "Press E to take the blanket" : "Press E to take a ration bar";
                result.Add(new StationInteraction(interaction.Id, interaction.Position, MathF.Max(interaction.Radius, CollectRadius), interaction.DisplayLabel, item,
                    () => onResult(barter.Collect(interaction.Id))));
            }
            else if (interaction.Id == StoryOpeningIds.LockerInteractionId)
            {
                string action = objective.LockerReleased && objective.LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.LockerLocation
                    ? "Press E to open"
                    : "Press E to inspect";
                result.Add(new StationInteraction(interaction.Id, interaction.Position, interaction.Radius, "Personal locker A-3", action,
                    () => onResult(objective.UseLocker())));
            }
            else
            {
                result.Add(interaction);
            }
        }
        foreach (OnFootCharacter npc in population)
        {
            // STORY5: Dray is an ordinary background prisoner until he has a reason to talk to Adam.
            string? name = npc.Id == StoryBrawlIds.DrayNpcId && planning?.Brawl?.IsUnlocked == true ? StoryBrawlIds.DrayName
                : StoryOpeningObjective.InteractiveNpcNames.GetValueOrDefault(npc.Id);
            if (name == null) continue;
            string id = npc.Id;
            OnFootCharacter character = npc;
            result.Add(new StationInteraction(id, npc.Position, TalkRadius, name, "Press E to talk", () =>
            {
                planning?.OnTalk(id);
                if ((planning?.Planning.BeginConversation(id) ?? planning?.Barter?.BeginConversation(id) ?? planning?.Brawl?.BeginConversation(id)) is { } prompt) planning!.OnPrompt(prompt);
                else onResult(planning?.Brawl?.Talk(id) ?? planning?.Barter?.Talk(id) ?? planning?.Planning.Talk(id) ?? objective.Talk(id));
            }, () => character.Position)); // patrolling guards keep their prompt with them
        }
        if (planning?.Planning.Step == StoryEscapeStep.WatchTheRound)
            result.Add(new StationInteraction(StoryEscapeIds.WatchSpotId, StoryRoundWatch.SpotPosition, StoryRoundWatch.SpotRadius,
                "Bars outside your cell", "Press E to watch the block", planning.OnWatch));
        return result;
    }
}
