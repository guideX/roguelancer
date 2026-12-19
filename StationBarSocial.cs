using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Roguelancer;

public readonly record struct StationBarLayout(
    Vector3 Minimum,
    Vector3 Maximum,
    float CeilingHeight,
    Vector3 DoorPosition)
{
    public float Width => Maximum.X - Minimum.X;
    public float Depth => Maximum.Z - Minimum.Z;
    public bool IsCompactSocialRoom => Width >= 12.0f && Width <= 16.0f && Depth >= 10.0f && Depth <= 14.0f && CeilingHeight >= 3.5f && CeilingHeight <= 4.5f;
}

public sealed record StationSocialNpcDefinition(
    string Id,
    string DisplayName,
    Vector3 Position,
    float YawDegrees,
    float InteractionRadius,
    StationDialogue Dialogue,
    float IdleOffset,
    StationNpcInteractionRole InteractionRole = StationNpcInteractionRole.Dialogue,
    bool HasFutureMissionHook = false,
    string ReputationContactProfileName = null,
    bool IsStaff = false);

/// <summary>
/// A security officer (prison staff, SWAT model) standing guard at a fixed post.
/// </summary>
public sealed record StationSecurityPost(
    string Id,
    string DisplayName,
    Vector3 Position,
    float YawDegrees,
    float InteractionRadius,
    string Dialogue,
    float IdleOffset);

/// <summary>
/// Bounded Phase 10 social-role data. The shared asset id is intentionally
/// explicit so future role additions cannot accidentally introduce per-NPC
/// model parsing or a story-character dependency.
/// </summary>
public static class StationBarSocial
{
    public const string SharedCharacterAssetId = "prototype-adam";

    /// <summary>
    /// Temporary staff model (Alex, a prison warden). Every staff role shares
    /// this one parsed asset; the player, patrons and inmates keep Adam.
    /// </summary>
    public const string StaffCharacterAssetId = "prototype-alex";

    /// <summary>Temporary security model (SWAT) shared by every security officer.</summary>
    public const string SecurityCharacterAssetId = "prototype-swat";

    /// <summary>
    /// Guard posts: one on the hangar side of the airlock, one in the
    /// concourse beside the bar entrance. Both stand clear of walkways.
    /// </summary>
    public static IReadOnlyList<StationSecurityPost> CreateSecurityPosts()
    {
        return new[]
        {
            new StationSecurityPost(
                "security-airlock",
                "Security Officer",
                new Vector3(-6.4f, 0.0f, 15.0f),
                180.0f,
                2.3f,
                "Keep moving. Station security is watching.",
                0.83f),
            new StationSecurityPost(
                "security-bar",
                "Security Officer",
                new Vector3(-9.2f, 0.0f, 45.6f),
                90.0f,
                2.3f,
                "No weapons drawn in the bar. No exceptions.",
                1.91f),
        };
    }

    public static string GetCharacterAssetId(bool isStaff) =>
        isStaff ? StaffCharacterAssetId : SharedCharacterAssetId;

    public static string GetBartenderMissionLine(Mission mission)
    {
        if (mission?.Type == MissionType.CourierDelivery && mission.IsActive)
        {
            return "Better not lose that package.";
        }

        if (mission?.Status == MissionStatus.Completed && !mission.RewardPaid)
        {
            return mission.Type == MissionType.CourierDelivery
                ? "Delivery made? Nice work. Collect your pay."
                : "Looks like you handled it. Collect your pay.";
        }

        return mission?.IsActive == true
            ? "Finish the job first. Then we'll talk."
            : "Check the board if you're looking for work.";
    }

    public static readonly StationBarLayout Layout = new(
        new Vector3(-14.5f, 0.0f, 48.8f),
        new Vector3(0.0f, 4.25f, 62.0f),
        4.25f,
        new Vector3(-7.25f, 0.0f, 42.0f));

    public static IReadOnlyList<StationSocialNpcDefinition> CreateRoles()
    {
        return new[]
        {
            new StationSocialNpcDefinition(
                "bartender",
                "Bartender",
                new Vector3(-7.25f, 0.0f, 59.8f),
                180.0f,
                3.1f,
                new StationDialogue("Bartender", "Drinks are cheap. Trouble costs extra."),
                2.61f,
                HasFutureMissionHook: true,
                ReputationContactProfileName: "Elena Vasquez",
                IsStaff: true),
            new StationSocialNpcDefinition(
                "rogue-pilot",
                "Rogue Pilot",
                new Vector3(-13.0f, 0.0f, 54.0f),
                35.0f,
                2.3f,
                new StationDialogue("Rogue Pilot", "Heard the trade lanes are getting rough."),
                3.17f),
            new StationSocialNpcDefinition(
                "dockhand",
                "Dockhand",
                new Vector3(-2.7f, 0.0f, 54.5f),
                -90.0f,
                2.3f,
                new StationDialogue("Dockhand", "You'd be surprised what comes through this bay."),
                3.83f,
                ReputationContactProfileName: "Rex \"Ironjaw\" Torren",
                IsStaff: true),
            new StationSocialNpcDefinition(
                "smuggler",
                "Smuggler",
                new Vector3(-4.15f, 0.0f, 57.0f),
                145.0f,
                2.3f,
                new StationDialogue("Smuggler", "If you're looking for work, ask around."),
                4.41f,
                ReputationContactProfileName: "Zara \"Six-Shot\" Mendez"),
        };
    }

    public static BarNpc GetReputationContactProfile(string roleId)
    {
        StationSocialNpcDefinition role = CreateRoles().FirstOrDefault(candidate =>
            string.Equals(candidate.Id, roleId, StringComparison.OrdinalIgnoreCase));
        if (role == null || string.IsNullOrWhiteSpace(role.ReputationContactProfileName))
            return null;

        return BarNpc.GenerateBarNpcs().FirstOrDefault(contact =>
            string.Equals(contact.Name, role.ReputationContactProfileName, StringComparison.OrdinalIgnoreCase));
    }
}
