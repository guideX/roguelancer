#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Roguelancer;

/// <summary>
/// Static placement data for one on-foot NPC. The id is stable across runs
/// and sessions: future dialogue, inventories, relationships, schedules and
/// mission hooks attach to <see cref="NpcId"/>.
/// </summary>
public sealed record StoryNpcPlacement(
    string NpcId,
    StoryNpcRole Role,
    string FactionId,
    string DefinitionId,
    string? MarkerId,
    string AreaId,
    Vector3 Position,
    float YawDegrees,
    float IdleOffsetSeconds,
    string Notes);

/// <summary>
/// STORY2 population plan for LNDF-04. Every STORY1 future-NPC marker is
/// used (16), plus seven extra prisoner placements so the cell block, common
/// area and mess hall read as inhabited. Positions are validated by the
/// STORY2 smoke suite against the real collision geometry.
/// </summary>
public static class DetentionPopulationPlan
{
    public const string PopulationId = "story2.population.lndf04.general";

    // Marker placements that are moved slightly from the STORY1 marker so the
    // NPC does not stand in a doorway or on furniture. The marker id is kept.
    private static readonly Dictionary<string, (Vector3 Position, float Yaw, string Reason)> MarkerAdjustments = new(StringComparer.Ordinal)
    {
        // The STORY1 patrol anchor stood 1.4 m from Adam's cell door; the
        // stationary guard watches the block from mid-corridor instead.
        ["npc.guard.cellblock_patrol"] = (new Vector3(1.1f, 0.0f, 17.6f), 200.0f, "stands mid-block, clear of cell A-3's door"),
        // The gate marker sat on the east vestibule walkway used to reach the
        // east wall; the post moves to the matching west side of the gate.
        ["npc.guard.cellblock_gate"] = (new Vector3(-4.4f, 0.0f, 1.0f), 20.0f, "west side of the gate, keeps the east vestibule clear"),
        // The booth marker stood on the common area's north-east walkway;
        // the guard stands beside the booth instead.
        ["npc.guard.observation"] = (new Vector3(5.2f, 0.0f, 38.0f), 200.0f, "beside the observation booth, off the north walkway"),
    };

    private static readonly (string Id, string AreaId, Vector3 Position, float Yaw, string Notes)[] ExtraPrisoners =
    {
        ("npc.prisoner.cell_a1", "lndf04.cellblock_a.cell_a1", new Vector3(-3.9f, 0.0f, 4.6f), 90.0f, "Behind the bars of locked cell A-1."),
        ("npc.prisoner.cell_a5", "lndf04.cellblock_a.cell_a5", new Vector3(-3.8f, 0.0f, 20.6f), 90.0f, "Behind the bars of locked cell A-5."),
        ("npc.prisoner.cell_b5", "lndf04.cellblock_a.cell_b5", new Vector3(3.9f, 0.0f, 20.4f), -90.0f, "Behind the bars of locked cell B-5."),
        ("npc.prisoner.common_table_3", "lndf04.common", new Vector3(-3.2f, 0.0f, 34.5f), -90.0f, "Standing at the north-west recreation table."),
        ("npc.prisoner.common_screen", "lndf04.common", new Vector3(-1.8f, 0.0f, 38.3f), 0.0f, "Watching the news screen."),
        ("npc.prisoner.mess_table_1", "lndf04.mess_hall", new Vector3(17.0f, 0.0f, 29.0f), 180.0f, "Between the first two dining tables."),
        ("npc.prisoner.mess_table_2", "lndf04.mess_hall", new Vector3(20.0f, 0.0f, 29.0f), 200.0f, "Between the first two dining tables, east end."),
    };

    /// <summary>
    /// STORY2 opening: staff placed where the prisoner can actually see them.
    /// The only officer marker is in restricted administration, so the warden
    /// (Alex model) also walks rounds at the common-area entrance, off the
    /// cell-block-to-common walkway.
    /// </summary>
    public const string WardenNpcId = "npc.officer.warden_rounds";

    private static readonly (string Id, StoryNpcRole Role, string AreaId, Vector3 Position, float Yaw, string Notes)[] ExtraStaff =
    {
        (WardenNpcId, StoryNpcRole.NavyOfficer, "lndf04.common", new Vector3(-2.6f, 0.0f, 26.0f), 128.0f, "Warden on inspection rounds, watching the cell-block entrance."),
    };

    public static IReadOnlyList<StoryNpcPlacement> Create(DetentionFacilityScene scene)
    {
        if (scene == null) throw new ArgumentNullException(nameof(scene));
        List<StoryNpcPlacement> placements = new();
        int prisonerOrdinal = 0;
        int index = 0;
        foreach (DetentionNpcMarker marker in scene.NpcMarkers)
        {
            StoryNpcRole role = StoryCharacterCatalog.RoleFromMarker(marker.Role);
            Vector3 position = marker.Position;
            float yaw = marker.YawDegrees;
            string notes = marker.Notes;
            if (MarkerAdjustments.TryGetValue(marker.Id, out var adjustment))
            {
                position = adjustment.Position;
                yaw = adjustment.Yaw;
                notes = $"{marker.Notes} STORY2: {adjustment.Reason}.";
            }
            placements.Add(Make(marker.Id, role, marker.Id, scene.AreaAt(position)?.Id ?? "(outside)", position, yaw, notes, ref prisonerOrdinal, index++));
        }
        foreach (var extra in ExtraPrisoners)
            placements.Add(Make(extra.Id, StoryNpcRole.Prisoner, null, extra.AreaId, extra.Position, extra.Yaw, extra.Notes, ref prisonerOrdinal, index++));
        foreach (var staff in ExtraStaff)
            placements.Add(Make(staff.Id, staff.Role, null, staff.AreaId, staff.Position, staff.Yaw, staff.Notes, ref prisonerOrdinal, index++));
        return placements;
    }

    private static StoryNpcPlacement Make(string id, StoryNpcRole role, string? markerId, string areaId, Vector3 position, float yaw, string notes, ref int prisonerOrdinal, int index)
    {
        int ordinal = role == StoryNpcRole.Prisoner ? prisonerOrdinal++ : 0;
        // Deterministic, well-spread idle offsets (golden-ratio sequence) so
        // characters sharing one clip never animate in lock-step.
        float offset = (index * 0.618034f) % 1.0f * 4.0f;
        return new StoryNpcPlacement(id, role, StoryCharacterCatalog.FactionFor(role), StoryCharacterCatalog.DefaultDefinitionFor(role, ordinal),
            markerId, areaId, position, yaw, offset, notes);
    }
}

/// <summary>A placement problem found by <see cref="DetentionPopulation.Validate"/>.</summary>
public sealed record StoryPlacementIssue(string NpcId, string Problem);

/// <summary>
/// Runtime population of the detention facility: builds one
/// <see cref="OnFootCharacter"/> per placement, registers their collision
/// footprints with the scene, and tears everything down on exit. Populate is
/// idempotent, so re-entering the facility never duplicates NPCs.
/// </summary>
public sealed class DetentionPopulation : IDisposable
{
    private readonly List<OnFootCharacter> _characters = new();
    private readonly List<StoryGuardPatrol> _patrols = new();
    private DetentionFacilityScene? _scene;

    public IReadOnlyList<OnFootCharacter> Characters => _characters;
    public IReadOnlyList<StoryGuardPatrol> Patrols => _patrols;
    public bool IsPopulated => _characters.Count > 0;
    public int PopulateCount { get; private set; }
    public int GenuineCount => _characters.Count(c => c.HasGenuineModel);
    public int StandInCount => _characters.Count(c => c.IsStandIn);
    public int PlaceholderCount => _characters.Count(c => c.IsPlaceholder);

    public void Populate(DetentionFacilityScene scene, StoryCharacterAssetLibrary library, GraphicsDevice? graphicsDevice = null, Effect? skinningEffect = null, CharacterAsset? standInAsset = null)
    {
        if (scene == null) throw new ArgumentNullException(nameof(scene));
        if (library == null) throw new ArgumentNullException(nameof(library));
        Clear();
        _scene = scene;
        foreach (StoryNpcPlacement placement in DetentionPopulationPlan.Create(scene))
        {
            StoryCharacterResolution resolution = library.Resolve(placement.DefinitionId);
            CharacterAsset? asset = resolution.IsGenuine ? library.GetAsset(placement.DefinitionId) : null;
            OnFootCharacter character = new(placement, resolution, asset, skinningEffect, standInAsset);
            if (graphicsDevice != null) character.LoadGraphics(graphicsDevice);
            _characters.Add(character);
        }
        scene.SetCharacterObstacles(_characters.Select(c => new CharacterObstacle(c.Id, c.Position, OnFootCharacter.CollisionRadius, OnFootCharacter.Height)));
        foreach (StoryPatrolRoute route in StoryGuardPatrolPlan.Routes)
            if (Find(route.NpcId) is { } guard) _patrols.Add(new StoryGuardPatrol(route, guard, scene));
        PopulateCount++;
    }

    /// <param name="playerPosition">Where Adam is, so patrolling guards give way to him.</param>
    public void Update(float deltaSeconds, Vector3? playerPosition = null)
    {
        foreach (StoryGuardPatrol patrol in _patrols) patrol.Update(deltaSeconds, playerPosition);
        foreach (OnFootCharacter character in _characters) character.Update(deltaSeconds);
    }

    public StoryGuardPatrol? FindPatrol(string npcId) => _patrols.FirstOrDefault(p => p.NpcId == npcId);

    public OnFootCharacter? Find(string npcId) => _characters.FirstOrDefault(c => c.Id == npcId);

    /// <summary>Removes every NPC and its collision footprint; shared assets stay cached for re-entry.</summary>
    public void Clear()
    {
        foreach (OnFootCharacter character in _characters) character.Dispose();
        _characters.Clear();
        _patrols.Clear();
        _scene?.SetCharacterObstacles(Array.Empty<CharacterObstacle>());
        _scene = null;
    }

    /// <summary>
    /// Validates placements against the scene's production collision and
    /// layout: inside a defined area, standing on the floor, not inside walls
    /// or furniture, not overlapping each other, and clear of every door.
    /// </summary>
    public static IReadOnlyList<StoryPlacementIssue> Validate(DetentionFacilityScene scene, IReadOnlyList<StoryNpcPlacement> placements, float doorClearance = 1.0f)
    {
        List<StoryPlacementIssue> issues = new();
        foreach (IGrouping<string, StoryNpcPlacement> duplicate in placements.GroupBy(p => p.NpcId).Where(g => g.Count() > 1))
            issues.Add(new StoryPlacementIssue(duplicate.Key, "duplicate NPC id"));
        foreach (StoryNpcPlacement p in placements)
        {
            DetentionArea? area = scene.AreaAt(p.Position);
            if (area == null) issues.Add(new StoryPlacementIssue(p.NpcId, "outside every defined area"));
            else if (area.Id != p.AreaId) issues.Add(new StoryPlacementIssue(p.NpcId, $"declared area {p.AreaId} but stands in {area.Id}"));
            if (scene.IsOutOfBounds(p.Position)) issues.Add(new StoryPlacementIssue(p.NpcId, "outside the facility bounds"));
            StationGroundHit ground = scene.GetGround(p.Position);
            if (!ground.Found || MathF.Abs(ground.Point.Y - p.Position.Y) > 0.01f) issues.Add(new StoryPlacementIssue(p.NpcId, $"not grounded (y={p.Position.Y:0.###}, floor={ground.Point.Y:0.###})"));
            if (scene.Geometry.OverlapsSolid(p.Position, OnFootCharacter.CollisionRadius, OnFootCharacter.Height, out string label))
                issues.Add(new StoryPlacementIssue(p.NpcId, $"overlaps solid '{label}'"));
            foreach (DetentionDoor door in scene.Doors.Values)
            {
                Vector2 a = new(p.Position.X, p.Position.Z);
                Vector2 b = new(door.InteractionPoint.X, door.InteractionPoint.Z);
                if (Vector2.Distance(a, b) < doorClearance + OnFootCharacter.CollisionRadius)
                    issues.Add(new StoryPlacementIssue(p.NpcId, $"within {doorClearance:0.0} m of {door.Id}"));
            }
        }
        for (int i = 0; i < placements.Count; i++)
            for (int j = i + 1; j < placements.Count; j++)
            {
                float d = Vector2.Distance(new Vector2(placements[i].Position.X, placements[i].Position.Z), new Vector2(placements[j].Position.X, placements[j].Position.Z));
                if (d < OnFootCharacter.CollisionRadius * 2.0f + 0.1f) issues.Add(new StoryPlacementIssue(placements[i].NpcId, $"overlaps {placements[j].NpcId}"));
            }
        return issues;
    }

    public void Dispose() => Clear();
}
