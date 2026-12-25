#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roguelancer;

/// <summary>Stable STORY4 ids. Saves and later phases key on these.</summary>
public static class StoryBarterIds
{
    public const string ObjectiveId = "story4.objective.everything_has_a_price";
    public const string ObjectiveTitle = "Everything Has a Price";

    public const string BlanketItemId = "story.item.navy_blanket";
    public const string RationItemId = "story.item.ration_bar";
    public const string ShimItemId = "story.item.steel_shim";

    /// <summary>One-time grants, recorded in the save's granted rewards.</summary>
    public const string BlanketGrantId = "story4.grant.bunk_blanket";
    public const string RationGrantId = "story4.grant.mess_ration";
    public const string ShimGrantId = "story4.grant.kell_shim";

    /// <summary>Existing STORY1 interactions that now hand something out once.</summary>
    public const string BunkInteractionId = "adam.bunk";
    public const string CounterInteractionId = "mess.counter";

    /// <summary>A traded item moves to the other prisoner; it is not deleted.</summary>
    public const string KellLocation = "story.person.kell";
    public const string VaskoLocation = "story.person.vasko";

    // What a later escape phase can test for. Nothing in STORY4 acts on them.
    public const string GateGuardKnownFlag = "story4.knowledge.gate_guard_answers_trouble";
    public const string DiversionOwedFlag = "story4.favor.vasko_diversion";
    public const string ShimTradedFlag = "story4.trade.kell_shim";

    public const string StoreChoicePrefix = "story4.store:";
    public const string TakeChoicePrefix = "story4.take:";
    public const string TradeChoicePrefix = "story4.trade:";
    public const string CloseChoiceId = "story4.close";
}

/// <summary>
/// One barter offer. <paramref name="DoneFlag"/> is both the outcome and the
/// record that the trade happened, so an offer can only ever be taken once.
/// </summary>
public sealed record StoryBarterOffer(
    string DoneFlag,
    string NpcId,
    string Speaker,
    string TraderLocation,
    string CostItemId,
    string Gain,
    string Pitch,
    string Closing,
    string? RequiredFlag = null,
    string? GainItemId = null,
    string? GainGrantId = null);

public enum StoryOfferState
{
    /// <summary>Prerequisites are not met yet; not mentioned.</summary>
    Locked,
    /// <summary>Offered, but Adam is not carrying the price.</summary>
    NeedsItem,
    Ready,
    Done,
    /// <summary>The price was spent on someone else.</summary>
    Closed,
}

/// <summary>
/// STORY4: what Adam carries, what he keeps in locker A-3, and what two
/// prisoners will trade for. A focused model for a handful of prison items, not
/// a general inventory or economy.
///
/// It holds no state of its own. Items are the possessions in the existing
/// story progress (<see cref="StoryOpeningObjective"/>), each in exactly one
/// location; trades and grants are ids in the same record. Every operation is
/// a move or a one-time grant, so repeating it, reloading or re-entering the
/// facility cannot duplicate or lose anything. It never touches doors.
/// </summary>
public sealed class StoryBarter
{
    public const int CarryCapacity = 2;
    public const int LockerCapacity = 4;
    public const int StepCount = 2;

    private readonly StoryOpeningObjective _progress;
    private readonly StoryEscapePlanning _planning;
    private int _lineCursor; // transient

    public StoryBarter(StoryOpeningObjective progress, StoryEscapePlanning planning)
    {
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _planning = planning ?? throw new ArgumentNullException(nameof(planning));
    }

    // ------------------------------------------------------------ items

    private static readonly Dictionary<string, string> ItemNames = new(StringComparer.Ordinal)
    {
        [StoryOpeningIds.PhotoItemId] = StoryOpeningIds.PhotoItemName,
        [StoryBarterIds.BlanketItemId] = "Navy-issue blanket",
        [StoryBarterIds.RationItemId] = "Ration bar",
        [StoryBarterIds.ShimItemId] = "Steel shim",
    };

    public static string NameOf(string itemId) => ItemNames.TryGetValue(itemId, out string? name) ? name : "Unfamiliar item";
    private static string LowerName(string itemId) => itemId == StoryBarterIds.BlanketItemId ? "Navy-issue blanket" : NameOf(itemId).ToLowerInvariant();

    public IReadOnlyList<string> Carried => ItemsAt(StoryOpeningIds.AdamLocation);
    public IReadOnlyList<string> Stored => ItemsAt(StoryOpeningIds.LockerLocation);
    private List<string> ItemsAt(string location) => _progress.Possessions.Where(p => p.Location == location).Select(p => p.ItemId).ToList();
    private bool Carries(string itemId) => _progress.LocationOf(itemId) == StoryOpeningIds.AdamLocation;

    /// <summary>The locker becomes storage once "Settling In" has emptied it.</summary>
    public bool CanUseStorage => _progress.IsComplete && _progress.LockerReleased;

    public StoryInteractionResult Store(string itemId)
    {
        if (!CanUseStorage) return Refuse("Locker A-3 is not yours to use yet.");
        if (!Carries(itemId)) return Refuse("You are not carrying that.");
        if (Stored.Count >= LockerCapacity) return Refuse($"The locker is full ({Stored.Count}/{LockerCapacity}).");
        _progress.MoveItem(itemId, StoryOpeningIds.LockerLocation);
        return new(string.Empty, $"Stored: {LowerName(itemId)}. It stays in the locker until you take it.", true, false);
    }

    public StoryInteractionResult Take(string itemId)
    {
        if (!CanUseStorage) return Refuse("Locker A-3 is not yours to use yet.");
        if (_progress.LocationOf(itemId) != StoryOpeningIds.LockerLocation) return Refuse("That is not in the locker.");
        if (Carried.Count >= CarryCapacity) return Refuse($"You can only carry {CarryCapacity} things. Store something first.");
        _progress.MoveItem(itemId, StoryOpeningIds.AdamLocation);
        return new(string.Empty, $"Taken: {LowerName(itemId)}.", true, false);
    }

    /// <summary>The bunk or the mess counter still has something for Adam.</summary>
    public bool CanCollectFrom(string interactionId) => CanUseStorage && GrantAt(interactionId) is { } grant && !_progress.WasRewardGranted(grant.GrantId);

    public StoryInteractionResult Collect(string interactionId)
    {
        if (!CanCollectFrom(interactionId)) return Refuse("There is nothing here for you to take.");
        (string itemId, string grantId) = GrantAt(interactionId)!.Value;
        if (Carried.Count >= CarryCapacity)
            return Refuse($"You are already carrying {CarryCapacity} things. Leave one in locker A-3 and come back for the {LowerName(itemId)}.");
        _progress.GrantItem(grantId, itemId);
        return new(string.Empty, itemId == StoryBarterIds.BlanketItemId
            ? "You fold up the Navy-issue blanket. It is yours to use, or to trade. There is only the one."
            : "You take your one ration bar from the line and save it instead of eating it.", true, false);
    }

    private static (string ItemId, string GrantId)? GrantAt(string interactionId) => interactionId switch
    {
        StoryBarterIds.BunkInteractionId => (StoryBarterIds.BlanketItemId, StoryBarterIds.BlanketGrantId),
        StoryBarterIds.CounterInteractionId => (StoryBarterIds.RationItemId, StoryBarterIds.RationGrantId),
        _ => null,
    };

    private static StoryInteractionResult Refuse(string line) => new(string.Empty, line, false, false);

    // ------------------------------------------------------------ offers

    /// <summary>
    /// The blanket is wanted twice and exists once: the steel shim and the
    /// diversion exclude each other, and that choice is permanent.
    /// </summary>
    public static IReadOnlyList<StoryBarterOffer> Offers { get; } = new[]
    {
        new StoryBarterOffer(StoryBarterIds.GateGuardKnownFlag, StoryOpeningIds.GossipNpcId, "Vasko", StoryBarterIds.VaskoLocation, StoryBarterIds.RationItemId,
            "what he knows about the gate guard",
            "The gate post? I've watched that man longer than he's watched me. Talk costs a ration bar. They hand you one at the mess counter.",
            "He never leaves that gate for a noise in the cells. But trouble in the common area, he answers himself. I've seen him run up the block for it and leave the gate standing."),
        new StoryBarterOffer(StoryBarterIds.DiversionOwedFlag, StoryOpeningIds.GossipNpcId, "Vasko", StoryBarterIds.VaskoLocation, StoryBarterIds.BlanketItemId,
            "one diversion, when you ask for it",
            "Trouble in the common area can be arranged. Once. My price is your blanket. Kell wants one too, and you only have the one, so think.",
            "Warm at last. When the day comes, give me the word and I'll start a row they'll hear at the gate. One time only.",
            RequiredFlag: StoryBarterIds.GateGuardKnownFlag),
        new StoryBarterOffer(StoryBarterIds.ShimTradedFlag, StoryOpeningIds.NeighbourNpcId, "Kell", StoryBarterIds.KellLocation, StoryBarterIds.BlanketItemId,
            "a steel shim",
            "These nights are cold. Give me your blanket and I'll give you a steel shim. It slips a simple latch, never a Navy lock. Vasko trades favors for blankets too, and you only have the one.",
            "Good trade. Took me a month to file that down. Keep it out of sight, and don't waste it.",
            GainItemId: StoryBarterIds.ShimItemId, GainGrantId: StoryBarterIds.ShimGrantId),
    };

    /// <summary>Trading opens once Kell has said that the gate post is the problem (end of STORY3).</summary>
    public bool IsUnlocked => _planning.IsComplete;

    public StoryOfferState StateOf(StoryBarterOffer offer)
    {
        if (_progress.HasFlag(offer.DoneFlag)) return StoryOfferState.Done;
        if (SpentOn(offer.CostItemId) != null) return StoryOfferState.Closed;
        if (!IsUnlocked || (offer.RequiredFlag != null && !_progress.HasFlag(offer.RequiredFlag))) return StoryOfferState.Locked;
        return Carries(offer.CostItemId) ? StoryOfferState.Ready : StoryOfferState.NeedsItem;
    }

    /// <summary>The trade the item was used for, if any.</summary>
    private StoryBarterOffer? SpentOn(string itemId) => Offers.FirstOrDefault(o => o.CostItemId == itemId && _progress.HasFlag(o.DoneFlag));

    private StoryBarterOffer? OpenOffer(string npcId) =>
        Offers.FirstOrDefault(o => o.NpcId == npcId && StateOf(o) is StoryOfferState.Ready or StoryOfferState.NeedsItem);

    /// <summary>Where to get an item Adam is not carrying.</summary>
    private string WhereIs(string itemId) => _progress.LocationOf(itemId) == StoryOpeningIds.LockerLocation
        ? "it is in your locker"
        : itemId == StoryBarterIds.BlanketItemId ? "it is on your bunk" : "ask at the mess counter";

    /// <summary>The offer this character makes now, or null when they have nothing to trade.</summary>
    public StoryChoicePrompt? BeginConversation(string npcId)
    {
        if (OpenOffer(npcId) is not { } offer) return null;
        string trade = $"Trade: give {LowerName(offer.CostItemId)}, get {offer.Gain}";
        if (StateOf(offer) == StoryOfferState.NeedsItem) trade += $"  (not carrying it: {WhereIs(offer.CostItemId)})";
        return new StoryChoicePrompt(offer.Speaker, offer.Pitch, new[]
        {
            new StoryChoice(StoryBarterIds.TradeChoicePrefix + offer.DoneFlag, trade),
            new StoryChoice(StoryBarterIds.CloseChoiceId, "Not now."),
        });
    }

    public StoryInteractionResult Trade(string doneFlag)
    {
        StoryBarterOffer? offer = Offers.FirstOrDefault(o => o.DoneFlag == doneFlag);
        if (offer == null) return default;
        switch (StateOf(offer))
        {
            case StoryOfferState.NeedsItem:
                return new(offer.Speaker, $"No {LowerName(offer.CostItemId)}, no deal. Bring it with you: {WhereIs(offer.CostItemId)}.", false, false);
            case StoryOfferState.Ready:
                break;
            default:
                return default; // done, closed or not offered: nothing changes
        }
        // One item leaves before the other arrives, so a swap always fits what Adam can carry.
        _progress.MoveItem(offer.CostItemId, offer.TraderLocation);
        _progress.AddFlag(offer.DoneFlag);
        if (offer.GainItemId != null) _progress.GrantItem(offer.GainGrantId!, offer.GainItemId);
        bool completed = AllSettled && _progress.CompleteObjective(StoryBarterIds.ObjectiveId);
        return new(offer.Speaker, offer.Closing + (completed ? $" OBJECTIVE COMPLETE: {StoryBarterIds.ObjectiveTitle}." : string.Empty), true, completed);
    }

    /// <summary>Lines that remember what Adam did, or null when the earlier dialogue applies.</summary>
    public StoryInteractionResult? Talk(string npcId)
    {
        if (SpentOn(StoryBarterIds.BlanketItemId) is not { } spent) return null;
        bool toKell = spent.NpcId == StoryOpeningIds.NeighbourNpcId;
        string[]? lines = npcId switch
        {
            StoryOpeningIds.NeighbourNpcId => toKell
                ? new[] { "First warm night in a year. You keep that shim out of sight.", "A simple latch, remember. Not a Navy lock." }
                : new[] { "Vasko got the blanket, did he? Then make sure his noise counts.", "One gap isn't a way out. We wait, and we keep looking." },
            StoryOpeningIds.GossipNpcId when _progress.HasFlag(StoryBarterIds.GateGuardKnownFlag) => toKell
                ? new[] { "Kell's sleeping warm, I hear. No blanket, no row. What I told you about the gate still stands." }
                : new[] { "I haven't forgotten. One row, on your word, and not before.", "Best blanket I ever owned." },
            _ => null,
        };
        return lines == null ? null : new StoryInteractionResult(npcId == StoryOpeningIds.NeighbourNpcId ? "Kell" : "Vasko", lines[_lineCursor++ % lines.Length], false, false);
    }

    public void ResetTransientState() => _lineCursor = 0;

    // ------------------------------------------------------------ objective

    private bool AllSettled => _progress.HasFlag(StoryBarterIds.GateGuardKnownFlag) && SpentOn(StoryBarterIds.BlanketItemId) != null;
    public bool IsComplete => _progress.IsObjectiveCompleted(StoryBarterIds.ObjectiveId);
    public int StepNumber => _progress.HasFlag(StoryBarterIds.GateGuardKnownFlag) ? 2 : 1;

    public string StepText
    {
        get
        {
            if (!IsUnlocked) return string.Empty;
            if (IsComplete)
                return _progress.HasFlag(StoryBarterIds.DiversionOwedFlag) ? "Vasko owes you one diversion. Keep it for the right day." : "You have Kell's steel shim. Keep it for the right day.";
            bool ration = StepNumber == 1;
            string item = ration ? StoryBarterIds.RationItemId : StoryBarterIds.BlanketItemId;
            if (Carries(item)) return ration ? "Trade the ration bar to Vasko for word of the gate guard" : "Trade your blanket: Kell's steel shim, or Vasko's diversion";
            if (_progress.LocationOf(item) == StoryOpeningIds.LockerLocation) return $"Fetch the {LowerName(item)} from locker A-3";
            return ration ? "Vasko knows the gate guard. Get him a ration bar at the mess counter" : "Take the blanket from your bunk. Kell and Vasko both want it";
        }
    }

    /// <summary>Interaction or NPC ids the current step points at. The blanket step can point at both traders.</summary>
    public IReadOnlyList<string> TargetIds
    {
        get
        {
            if (!IsUnlocked || IsComplete) return Array.Empty<string>();
            bool ration = StepNumber == 1;
            string item = ration ? StoryBarterIds.RationItemId : StoryBarterIds.BlanketItemId;
            if (Carries(item)) return Offers.Where(o => o.CostItemId == item).Select(o => o.NpcId).ToArray();
            if (_progress.LocationOf(item) == StoryOpeningIds.LockerLocation) return new[] { StoryOpeningIds.LockerInteractionId };
            return new[] { ration ? StoryBarterIds.CounterInteractionId : StoryBarterIds.BunkInteractionId };
        }
    }

    // ------------------------------------------------------------ choices

    /// <summary>The locker panel: what Adam has on him, what is stored, and one reply per possible move.</summary>
    public StoryChoicePrompt? OpenLocker(string note = "")
    {
        if (!CanUseStorage) return null;
        IReadOnlyList<string> carried = Carried, stored = Stored;
        static string List(IReadOnlyList<string> items) => items.Count == 0 ? "nothing" : string.Join(", ", items.Select(NameOf));
        string line = $"On you ({carried.Count}/{CarryCapacity}): {List(carried)}.  In the locker ({stored.Count}/{LockerCapacity}): {List(stored)}.";
        List<StoryChoice> choices = new();
        choices.AddRange(carried.Select(i => new StoryChoice(StoryBarterIds.StoreChoicePrefix + i, $"Store: {NameOf(i)}")));
        choices.AddRange(stored.Select(i => new StoryChoice(StoryBarterIds.TakeChoicePrefix + i, $"Take: {NameOf(i)}")));
        choices.Add(new StoryChoice(StoryBarterIds.CloseChoiceId, "Close the locker"));
        return new StoryChoicePrompt("Locker A-3", string.IsNullOrEmpty(note) ? line : $"{note}  {line}", choices);
    }

    public static bool OwnsChoice(string choiceId) => choiceId.StartsWith("story4.", StringComparison.Ordinal);

    /// <summary>Applies a STORY4 reply. A locker move returns the refreshed panel, so several items can be moved in one visit.</summary>
    public StoryInteractionResult Choose(string choiceId, out StoryChoicePrompt? next)
    {
        next = null;
        if (choiceId.StartsWith(StoryBarterIds.TradeChoicePrefix, StringComparison.Ordinal))
            return Trade(choiceId[StoryBarterIds.TradeChoicePrefix.Length..]);
        StoryInteractionResult result;
        if (choiceId.StartsWith(StoryBarterIds.StoreChoicePrefix, StringComparison.Ordinal)) result = Store(choiceId[StoryBarterIds.StoreChoicePrefix.Length..]);
        else if (choiceId.StartsWith(StoryBarterIds.TakeChoicePrefix, StringComparison.Ordinal)) result = Take(choiceId[StoryBarterIds.TakeChoicePrefix.Length..]);
        else return default;
        next = OpenLocker(result.Line);
        return result;
    }

    // ------------------------------------------------------------ repair

    /// <summary>
    /// Makes STORY4 data consistent on load, with the same rules as the STORY2
    /// repair: recorded trades and grants stay done, and Adam never loses an
    /// item he did not trade. Saves without STORY4 data are left alone.
    /// </summary>
    internal static void Repair(StoryOpeningObjective progress, List<string> warnings)
    {
        // Owning the shim is evidence that Kell's trade happened.
        if (progress.LocationOf(StoryBarterIds.ShimItemId) != null && !progress.HasFlag(StoryBarterIds.ShimTradedFlag))
        {
            warnings.Add("the steel shim is owned but its trade was not recorded; recorded it");
            progress.AddFlag(StoryBarterIds.ShimTradedFlag);
        }
        foreach (StoryBarterOffer offer in Offers.Where(o => progress.HasFlag(o.DoneFlag)))
        {
            string? at = progress.LocationOf(offer.CostItemId);
            bool withTrader = Offers.Any(o => o.CostItemId == offer.CostItemId && progress.HasFlag(o.DoneFlag) && o.TraderLocation == at);
            if (!withTrader)
            {
                warnings.Add($"{offer.CostItemId} was already traded; moved to {offer.TraderLocation}");
                progress.PutItem(offer.CostItemId, offer.TraderLocation);
            }
            if (offer.GainItemId != null) RestoreGranted(progress, offer.GainItemId, offer.GainGrantId!, warnings, granted: true);
        }
        foreach ((string item, string grant) in new[] { (StoryBarterIds.BlanketItemId, StoryBarterIds.BlanketGrantId), (StoryBarterIds.RationItemId, StoryBarterIds.RationGrantId) })
        {
            bool traded = Offers.Any(o => o.CostItemId == item && progress.HasFlag(o.DoneFlag));
            if (traded) progress.RecordGrant(grant);
            else RestoreGranted(progress, item, grant, warnings, progress.WasRewardGranted(grant));
        }
        if (progress.HasFlag(StoryBarterIds.GateGuardKnownFlag) && Offers.Any(o => o.CostItemId == StoryBarterIds.BlanketItemId && progress.HasFlag(o.DoneFlag)))
            progress.CompleteObjective(StoryBarterIds.ObjectiveId);
    }

    /// <summary>An item Adam was given and did not trade is either on him or in his locker.</summary>
    private static void RestoreGranted(StoryOpeningObjective progress, string itemId, string grantId, List<string> warnings, bool granted)
    {
        string? at = progress.LocationOf(itemId);
        if (at == null && !granted) return;
        progress.RecordGrant(grantId);
        if (at is StoryOpeningIds.AdamLocation or StoryOpeningIds.LockerLocation) return;
        warnings.Add(at == null ? $"{itemId} was granted but missing; restored to Adam" : $"{itemId} had unexpected location '{at}'; returned to Adam");
        progress.PutItem(itemId, StoryOpeningIds.AdamLocation);
    }
}
