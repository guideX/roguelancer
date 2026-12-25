#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Roguelancer;

/// <summary>A named, axis-aligned walkable area of the facility.</summary>
public sealed record DetentionArea(string Id, string DisplayName, float MinX, float MinZ, float MaxX, float MaxZ, float CeilingHeight, bool PrisonerAccessible)
{
    public bool Contains(Vector3 p) => p.X >= MinX && p.X <= MaxX && p.Z >= MinZ && p.Z <= MaxZ;
    public Vector3 Center => new((MinX + MaxX) * 0.5f, 0.0f, (MinZ + MaxZ) * 0.5f);
}

/// <summary>Future NPC placement. STORY1 records positions only; no behaviour is attached.</summary>
/// <summary>A standing character's collision footprint (STORY2 NPCs); a vertical capsule on the floor.</summary>
public readonly record struct CharacterObstacle(string Id, Vector3 Position, float Radius, float Height);

public sealed record DetentionNpcMarker(string Id, string Role, Vector3 Position, float YawDegrees, string Notes);

/// <summary>World-space sign text drawn by the HUD pass when visible.</summary>
public sealed record DetentionSign(string Text, Vector3 Position, Color Color);

/// <summary>A door the player can operate, with its access policy.</summary>
public sealed record DetentionDoor(string Id, string DisplayName, Vector3 InteractionPoint, bool Restricted, string LockedMessage);

/// <summary>Development-only waypoint used by the scripted inspection tour and traversal smoke.</summary>
public sealed record DetentionViewpoint(string Id, string Caption, Vector3 Position, float YawDegrees, float PitchDegrees, bool RequiresInspectionOverride);

/// <summary>
/// STORY1 — Liberty Navy Detention Facility LNDF-04.
///
/// Adam's campaign begins here, in cell A-3. The facility is a compact,
/// connected interior built on <see cref="InteriorGeometry"/> and driven by the
/// same <see cref="PlayerCharacter"/> controller and <see cref="CharacterCamera"/>
/// used by docked stations. Layout (metres, +Z north, +X east):
///
///                    [Maintenance]--(svc door, restricted)--[Common / Recreation]--(arch)--[Mess Hall]
///                                                                   |  (open arch)
///                                                          [Cell Block A: cells A-1..A-5 west, B-1..B-5 east]
///                                                                   |  (cell-block gate, restricted)
///                                    [Administration]--(door)--[Security Checkpoint]
///                                                                   |  (hangar access gate, restricted)
///                                                          [Hangar connector]
///                                                                   |  (blast door, restricted)
///                                                               [Hangar 2]
///
/// Restricted doors stay locked for the prisoner; the development-only
/// inspection override (F8) unlocks them so the owner can inspect the whole
/// facility. That override is not the campaign escape system.
/// </summary>
public sealed class DetentionFacilityScene : IInteriorEnvironment, IDisposable
{
    public const string FacilityId = "story1.detention.lndf04";
    public const string FacilityDisplayName = "Liberty Navy Detention Facility LNDF-04";
    /// <summary>Stable identifier for Adam's first dwelling.</summary>
    public const string AdamDwellingId = "story.dwelling.adam.cell_a3";
    public const string AdamCellAreaId = "lndf04.cellblock_a.cell_a3";
    public const string AdamCellDoorId = "door.cell_a3";
    public const string AdamSpawnId = "spawn.adam.cell_a3";

    public const string CellBlockGateId = "door.cellblock_south_gate";
    public const string AdminDoorId = "door.security_admin";
    public const string HangarAccessGateId = "door.hangar_access_gate";
    public const string HangarBlastDoorId = "door.hangar_blast_door";
    public const string MaintenanceDoorId = "door.maintenance_service";

    private const float WallThickness = 0.3f;
    private const float CellBlockHeight = 4.2f;
    private const float CommonHeight = 5.0f;
    private const float MessHeight = 4.2f;
    private const float MaintenanceHeight = 4.5f;
    private const float SecurityHeight = 3.6f;
    private const float ConnectorHeight = 3.6f;
    private const float HangarHeight = 11.0f;
    private const float CellDepth = 4.0f;
    private const float CellFrontX = 2.5f;
    private const float CellBlockHalfWidth = 6.5f;
    private const float CellDoorStart = 2.5f; // relative to the cell's south partition
    private const float CellDoorEnd = 3.7f;

    private readonly InteriorGeometry _geometry = new();
    private readonly List<DetentionArea> _areas = new();
    private readonly List<DetentionNpcMarker> _npcMarkers = new();
    private readonly List<DetentionSign> _signs = new();
    private readonly Dictionary<string, DetentionDoor> _doors = new(StringComparer.Ordinal);
    private readonly List<DetentionViewpoint> _viewpoints = new();
    private readonly List<Texture2D> _ownedTextures = new();
    private readonly List<string> _cellDoorIds = new();
    private GraphicsDevice? _graphicsDevice;
    private BasicEffect? _placeholderEffect;
    private VertexPositionColor[]? _placeholderVertices;
    private short[]? _placeholderIndices;
    private readonly Dictionary<string, (VertexPositionColor[] Vertices, short[] Indices)> _characterPlaceholders = new(StringComparer.Ordinal);
    private CharacterObstacle[] _characterObstacles = Array.Empty<CharacterObstacle>();

    public DetentionFacilityScene()
    {
        Build();
    }

    // ------------------------------------------------------------------
    // Public layout data
    // ------------------------------------------------------------------

    public Vector3 SpawnPosition { get; } = new(-4.35f, 0.0f, 11.6f);
    /// <summary>Adam wakes facing his cell door (east, toward the corridor).</summary>
    public float SpawnYawDegrees { get; } = 90.0f;
    public float SpawnPitchDegrees { get; } = -6.0f;

    public IReadOnlyList<DetentionArea> Areas => _areas;
    public IReadOnlyList<DetentionNpcMarker> NpcMarkers => _npcMarkers;
    public IReadOnlyList<DetentionSign> Signs => _signs;
    public IReadOnlyDictionary<string, DetentionDoor> Doors => _doors;
    public IReadOnlyList<DetentionViewpoint> Viewpoints => _viewpoints;
    public IReadOnlyList<string> CellDoorIds => _cellDoorIds;
    public InteriorGeometry Geometry => _geometry;

    /// <summary>Hangar pad reserved for the future stolen spacecraft.</summary>
    public Vector3 HangarCraftPosition { get; } = new(0.0f, 0.05f, -36.0f);

    /// <summary>
    /// Development-only. When true, restricted doors can be operated so the
    /// owner can inspect the full facility. Never consulted by campaign logic.
    /// </summary>
    public bool InspectionOverride { get; set; }

    public float MinX => -22.5f;
    public float MaxX => 26.5f;
    public float MinZ => -46.5f;
    public float MaxZ => 40.5f;

    public DetentionArea? AreaAt(Vector3 position)
    {
        // Adam's cell is listed before the cell block so the more specific area wins.
        foreach (DetentionArea area in _areas)
            if (area.Contains(position)) return area;
        return null;
    }

    public StationDoorController GetDoorController(string doorId) => _geometry.GetDoor(doorId);

    // ------------------------------------------------------------------
    // IInteriorEnvironment
    // ------------------------------------------------------------------

    public Vector3 ResolveMovement(Vector3 current, Vector3 desired, float capsuleHeight, bool grounded, Vector3 groundNormal, out Vector3 wallNormal)
    {
        Vector3 resolved = _geometry.ResolveMovement(current, desired, capsuleHeight, grounded, groundNormal, out wallNormal);
        if (_characterObstacles.Length == 0) return resolved;

        // STORY2: standing NPCs block the player like solid pillars. Axes are
        // resolved separately (same rule as the AABB resolver) so the player
        // slides around a character instead of sticking to it. A move that
        // starts overlapping a character is never blocked from leaving it.
        Vector3 result = current;
        Vector3 xCandidate = new(resolved.X, resolved.Y, current.Z);
        if (!BlockedByCharacter(current, xCandidate, capsuleHeight, ref wallNormal)) result.X = resolved.X;
        Vector3 zCandidate = new(result.X, resolved.Y, resolved.Z);
        if (!BlockedByCharacter(new Vector3(result.X, current.Y, current.Z), zCandidate, capsuleHeight, ref wallNormal)) result.Z = resolved.Z;
        result.Y = resolved.Y;
        return result;
    }

    /// <summary>Collision footprints of the current NPC population (empty when the facility is unpopulated).</summary>
    public IReadOnlyList<CharacterObstacle> CharacterObstacles => _characterObstacles;

    /// <summary>Replaces the NPC collision footprints. Called by <see cref="DetentionPopulation"/>.</summary>
    public void SetCharacterObstacles(IEnumerable<CharacterObstacle> obstacles) => _characterObstacles = obstacles.ToArray();

    /// <summary>Moves one NPC footprint with its patrolling character.</summary>
    public void MoveCharacterObstacle(string id, Vector3 position)
    {
        for (int i = 0; i < _characterObstacles.Length; i++)
            if (_characterObstacles[i].Id == id) _characterObstacles[i] = _characterObstacles[i] with { Position = position };
    }

    /// <summary>True when a standing capsule at <paramref name="position"/> overlaps an NPC footprint.</summary>
    public bool OverlapsCharacter(Vector3 position, float radius, out string npcId)
    {
        foreach (CharacterObstacle obstacle in _characterObstacles)
        {
            float reach = radius + obstacle.Radius;
            if (Vector2.DistanceSquared(new Vector2(position.X, position.Z), new Vector2(obstacle.Position.X, obstacle.Position.Z)) < reach * reach)
            {
                npcId = obstacle.Id;
                return true;
            }
        }
        npcId = string.Empty;
        return false;
    }

    private bool BlockedByCharacter(Vector3 from, Vector3 to, float capsuleHeight, ref Vector3 wallNormal)
    {
        float radius = CapsuleControllerMath.Radius;
        foreach (CharacterObstacle obstacle in _characterObstacles)
        {
            if (to.Y >= obstacle.Position.Y + obstacle.Height || to.Y + capsuleHeight <= obstacle.Position.Y) continue;
            Vector2 c = new(obstacle.Position.X, obstacle.Position.Z);
            float reach = radius + obstacle.Radius;
            float before = Vector2.Distance(new Vector2(from.X, from.Z), c);
            float after = Vector2.Distance(new Vector2(to.X, to.Z), c);
            if (after < reach && after < before)
            {
                Vector2 away = new Vector2(to.X, to.Z) - c;
                if (away.LengthSquared() > 0.00001f)
                {
                    away.Normalize();
                    wallNormal = new Vector3(away.X, 0.0f, away.Y);
                }
                return true;
            }
        }
        return false;
    }

    public StationGroundHit GetGround(Vector3 position)
    {
        DetentionArea? area = AreaAt(position);
        bool insideFacility = !IsOutOfBounds(position);
        return new StationGroundHit(insideFacility, new Vector3(position.X, 0.0f, position.Z), Vector3.Up, 0.0f, area?.DisplayName ?? "Threshold");
    }

    public bool IsOutOfBounds(Vector3 position) =>
        position.X < MinX || position.X > MaxX || position.Z < MinZ || position.Z > MaxZ;

    public StationCameraCollision ResolveCameraPosition(Vector3 pivot, Vector3 desired, float cameraRadius = 0.30f, float safetyOffset = 0.12f, float minimumDistance = 0.58f)
        => _geometry.ResolveCameraPosition(pivot, desired, cameraRadius, safetyOffset, minimumDistance);

    // ------------------------------------------------------------------
    // Session and doors
    // ------------------------------------------------------------------

    /// <summary>Restores every door to its initial state for a fresh visit.</summary>
    public void ResetSession()
    {
        _geometry.ResetDoors();
        InspectionOverride = false;
        // A couple of neighbouring cells stand open during general population
        // hours so the block reads as inhabited rather than sealed.
        foreach (string doorId in new[] { "door.cell_b2", "door.cell_b4" })
        {
            StationDoorController door = _geometry.GetDoor(doorId);
            door.TryOpen();
            door.Update(10.0f);
        }
    }

    public void Update(float deltaSeconds) => _geometry.Update(deltaSeconds);

    /// <summary>
    /// Opens or closes a door, enforcing the prisoner access policy unless the
    /// development inspection override is active.
    /// </summary>
    public bool TryOperateDoor(string doorId, out string message)
    {
        if (!_doors.TryGetValue(doorId, out DetentionDoor? door))
        {
            message = "Nothing to operate.";
            return false;
        }
        StationDoorController controller = _geometry.GetDoor(doorId);
        if (door.Restricted && !InspectionOverride)
        {
            message = door.LockedMessage;
            return false;
        }
        if (controller.State == StationDoorState.Closed)
        {
            controller.TryOpen();
            message = door.Restricted ? $"{door.DisplayName}: opened (DEV INSPECTION OVERRIDE)" : $"{door.DisplayName}: opening";
            return true;
        }
        if (controller.State == StationDoorState.Open)
        {
            controller.TryClose();
            message = $"{door.DisplayName}: closing";
            return true;
        }
        message = $"{door.DisplayName}: moving...";
        return false;
    }

    /// <summary>Instantly opens every door (development inspection and scripted tour only).</summary>
    public void OpenAllDoorsImmediately()
    {
        foreach (string doorId in _doors.Keys)
        {
            StationDoorController controller = _geometry.GetDoor(doorId);
            if (controller.State == StationDoorState.Closed) controller.TryOpen();
            controller.Update(10.0f);
        }
        _geometry.Update(0.0f);
    }

    public string DoorPrompt(string doorId)
    {
        DetentionDoor door = _doors[doorId];
        StationDoorController controller = _geometry.GetDoor(doorId);
        string verb = controller.State switch
        {
            StationDoorState.Closed => "open",
            StationDoorState.Open => "close",
            _ => "wait",
        };
        if (door.Restricted && !InspectionOverride) return "Locked (security)";
        return verb == "wait" ? "Moving..." : $"Press E to {verb}";
    }

    /// <summary>
    /// Builds the on-foot interaction list (reusing <see cref="StationInteraction"/>
    /// and <see cref="StationInteractionResolver"/>). <paramref name="say"/> receives
    /// short feedback lines for the HUD.
    /// </summary>
    public List<StationInteraction> BuildInteractions(Action<string> say)
    {
        List<StationInteraction> interactions = new();
        foreach (DetentionDoor door in _doors.Values)
        {
            DetentionDoor captured = door;
            interactions.Add(new StationInteraction(
                captured.Id,
                captured.InteractionPoint,
                1.7f,
                captured.DisplayName,
                DoorPrompt(captured.Id),
                () =>
                {
                    TryOperateDoor(captured.Id, out string message);
                    say(message);
                }));
        }

        interactions.Add(new StationInteraction("adam.bunk", new Vector3(-5.6f, 0.0f, 11.3f), 1.3f, "Your bunk",
            "Press E to inspect", () => say("Your bunk, cell A-3. Thin mattress, Navy-issue blanket. This is home for now.")));
        interactions.Add(new StationInteraction("adam.locker", new Vector3(-5.6f, 0.0f, 13.4f), 1.2f, "Personal locker",
            "Press E to inspect", () => say("Personal locker A-3. Empty. (Possessions and trading arrive in a later STORY phase.)")));
        interactions.Add(new StationInteraction("adam.sink", new Vector3(-3.3f, 0.0f, 10.65f), 1.0f, "Steel washbasin",
            "Press E to inspect", () => say("Cold water only. The mirror is polished steel, bolted to the wall.")));
        interactions.Add(new StationInteraction("common.screen", new Vector3(0.0f, 0.0f, 38.2f), 2.5f, "Newsfeed screen",
            "Press E to watch", () => say("LIBERTY NAVY NEWSFEED: Patrols increased near Buffalo. Rogue activity reported in the outer belt.")));
        interactions.Add(new StationInteraction("mess.counter", new Vector3(22.6f, 0.0f, 32.0f), 2.2f, "Serving counter",
            "Press E to inspect", () => say("Mess serving line. One ration bar per prisoner, and the server is counting.")));
        interactions.Add(new StationInteraction("maintenance.vent", new Vector3(-20.9f, 0.0f, 31.0f), 1.6f, "Ventilation shaft",
            "Press E to inspect", () => say("A wide ventilation shaft, grille bolted shut. Reserved for a future escape route.")));
        interactions.Add(new StationInteraction("security.terminal", new Vector3(3.6f, 0.0f, -3.7f), 1.6f, "Checkpoint terminal",
            "Press E to inspect", () => say("SECURITY TERMINAL — Liberty Navy credentials required. (Future security interaction point.)")));
        interactions.Add(new StationInteraction("hangar.craft", HangarCraftPosition + new Vector3(7.3f, 0.0f, 0.0f), 2.6f, "Parked craft",
            "Press E to inspect", () => say("PLACEHOLDER craft on Pad 1. Ship theft and launch are deferred beyond STORY1.")));
        return interactions;
    }

    // ------------------------------------------------------------------
    // Graphics
    // ------------------------------------------------------------------

    public IReadOnlyList<string> LoadGraphics(ContentManager content, GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        Dictionary<string, Texture2D> procedural = new(StringComparer.Ordinal)
        {
            ["hazard"] = CreateHazardTexture(graphicsDevice),
            ["grate"] = CreateGrateTexture(graphicsDevice),
        };
        _ownedTextures.AddRange(procedural.Values);
        IReadOnlyList<string> report = _geometry.LoadGraphics(content, graphicsDevice, procedural);
        _placeholderEffect = new BasicEffect(graphicsDevice) { VertexColorEnabled = true, LightingEnabled = false, TextureEnabled = false };
        BuildPlaceholderBody();
        BuildCharacterPlaceholders();
        return report;
    }

    public void Draw(Matrix view, Matrix projection) => _geometry.Draw(view, projection);

    /// <summary>
    /// Draws the TEMPORARY placeholder body used when no Adam character model
    /// is available: a plain mannequin in a prisoner jumpsuit colour. It is a
    /// development stand-in, not a character asset.
    /// </summary>
    public void DrawPlaceholderBody(Matrix world, Matrix view, Matrix projection)
    {
        if (_graphicsDevice == null || _placeholderEffect == null || _placeholderVertices == null || _placeholderIndices == null) return;
        _placeholderEffect.World = world;
        _placeholderEffect.View = view;
        _placeholderEffect.Projection = projection;
        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _placeholderEffect.CurrentTechnique.Passes[0].Apply();
        _graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _placeholderVertices, 0, _placeholderVertices.Length, _placeholderIndices, 0, _placeholderIndices.Length / 3);
    }

    /// <summary>
    /// Draws a TEMPORARY role placeholder body for an NPC whose genuine model
    /// is missing (STORY2). Each look is a distinct, clearly artificial
    /// mannequin in the role's uniform colours; see <see cref="BuildCharacterPlaceholders"/>.
    /// </summary>
    public void DrawCharacterPlaceholder(string look, Matrix world, Matrix view, Matrix projection)
    {
        if (_graphicsDevice == null || _placeholderEffect == null) return;
        if (!_characterPlaceholders.TryGetValue(look, out var mesh) && !_characterPlaceholders.TryGetValue("prisoner-a", out mesh)) return;
        _placeholderEffect.World = world;
        _placeholderEffect.View = view;
        _placeholderEffect.Projection = projection;
        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.RasterizerState = RasterizerState.CullNone;
        _placeholderEffect.CurrentTechnique.Passes[0].Apply();
        _graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, mesh.Vertices, 0, mesh.Vertices.Length, mesh.Indices, 0, mesh.Indices.Length / 3);
    }

    /// <summary>Placeholder look keys available to <see cref="DrawCharacterPlaceholder"/>.</summary>
    public static IReadOnlyList<string> CharacterPlaceholderLooks { get; } = new[]
    {
        "prisoner-adam", "guard", "armored", "officer", "maintenance", "medical", "prisoner-a", "prisoner-b",
    };

    /// <summary>Draws development NPC markers as coloured posts (toggle in the facility with F6).</summary>
    public void DrawNpcMarkers(Matrix view, Matrix projection)
    {
        if (_graphicsDevice == null || _placeholderEffect == null) return;
        List<VertexPositionColor> vertices = new();
        List<short> indices = new();
        foreach (DetentionNpcMarker marker in _npcMarkers)
        {
            Color color = MarkerColor(marker.Role);
            AddColorBox(vertices, indices, marker.Position + new Vector3(0, 0.9f, 0), new Vector3(0.18f, 1.8f, 0.18f), color);
            Vector3 forward = new(MathF.Sin(MathHelper.ToRadians(marker.YawDegrees)), 0, MathF.Cos(MathHelper.ToRadians(marker.YawDegrees)));
            AddColorBox(vertices, indices, marker.Position + new Vector3(0, 1.6f, 0) + forward * 0.25f, new Vector3(0.12f, 0.12f, 0.12f), Color.White);
            AddColorBox(vertices, indices, marker.Position + new Vector3(0, 0.02f, 0), new Vector3(0.7f, 0.04f, 0.7f), color * 0.6f);
        }
        if (vertices.Count == 0) return;
        _placeholderEffect.World = Matrix.Identity;
        _placeholderEffect.View = view;
        _placeholderEffect.Projection = projection;
        _placeholderEffect.CurrentTechnique.Passes[0].Apply();
        _graphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, vertices.ToArray(), 0, vertices.Count, indices.ToArray(), 0, indices.Count / 3);
    }

    public static Color MarkerColor(string role) => role switch
    {
        "security-guard" => new Color(70, 140, 255),
        "armored-response" => new Color(30, 60, 200),
        "navy-officer" => new Color(240, 240, 255),
        "maintenance" => new Color(255, 170, 40),
        "prisoner" => new Color(255, 110, 30),
        "medical" => new Color(80, 230, 120),
        _ => Color.Magenta,
    };

    public bool IsSignVisibleFrom(Vector3 eye, DetentionSign sign)
    {
        Vector3 toEye = eye - sign.Position;
        if (toEye.LengthSquared() < 0.01f) return true;
        // Start slightly in front of the sign surface so its own wall does not occlude it.
        Vector3 start = sign.Position + Vector3.Normalize(toEye) * 0.45f;
        return _geometry.IsSegmentClear(start, eye);
    }

    public void Dispose()
    {
        _geometry.Dispose();
        foreach (Texture2D texture in _ownedTextures) texture.Dispose();
        _ownedTextures.Clear();
        _placeholderEffect?.Dispose();
        _placeholderEffect = null;
        _graphicsDevice = null;
    }

    // ------------------------------------------------------------------
    // Construction
    // ------------------------------------------------------------------

    private void Build()
    {
        DefineMaterials();
        DefineAreas();
        DefineDoors();

        BuildCellBlock();
        BuildCommonArea();
        BuildMessHall();
        BuildMaintenance();
        BuildSecurityAndAdministration();
        BuildHangarConnection();
        BuildLighting();
        DefineNpcMarkers();
        DefineViewpoints();
        _geometry.SetAmbient(new Vector3(0.34f, 0.36f, 0.41f));
    }

    private void DefineMaterials()
    {
        const string Tex = "STORY/Detention/Textures/";
        _geometry.DefineMaterial("floor_cell", Tex + "detention_floor_dark", new Color(235, 235, 240), 2.0f);
        _geometry.DefineMaterial("floor_corridor", Tex + "detention_floor_dark", new Color(220, 225, 235), 3.0f);
        _geometry.DefineMaterial("floor_hangar", Tex + "detention_floor_dark", new Color(215, 218, 225), 5.0f);
        _geometry.DefineMaterial("wall_cell", Tex + "detention_wall_grey", new Color(235, 237, 242), 3.0f);
        _geometry.DefineMaterial("wall_admin", Tex + "detention_wall_grey", new Color(245, 243, 235), 3.0f);
        _geometry.DefineMaterial("wall_navy", Tex + "detention_navy_blue", new Color(240, 245, 255), 3.0f);
        _geometry.DefineMaterial("trim_navy", Tex + "detention_navy_blue", new Color(200, 210, 235), 1.5f);
        _geometry.DefineMaterial("steel", Tex + "detention_wall_grey", new Color(185, 190, 200), 1.0f);
        _geometry.DefineMaterial("steel_dark", Tex + "detention_floor_dark", new Color(215, 218, 226), 1.0f);
        _geometry.DefineMaterial("security_red", Tex + "detention_security_red", new Color(245, 235, 235), 2.0f);
        _geometry.DefineMaterial("sand_panel", Tex + "detention_sand_panel", new Color(250, 245, 235), 3.0f);
        _geometry.DefineMaterial("rust", Tex + "detention_rust", new Color(240, 235, 230), 2.5f);
        _geometry.DefineMaterial("ceiling", Tex + "detention_floor_dark", new Color(170, 174, 182), 3.0f);
        _geometry.DefineMaterial("fabric", Tex + "detention_navy_blue", new Color(215, 222, 235), 0.8f);
        _geometry.DefineMaterial("linen", null, new Color(205, 205, 198), 1.0f);
        _geometry.DefineMaterial("hazard", "procedural:hazard", Color.White, 1.0f);
        _geometry.DefineMaterial("grate", "procedural:grate", new Color(235, 235, 240), 1.0f);
        _geometry.DefineMaterial("light_cool", null, new Color(225, 238, 255), 1.0f, unlit: true);
        _geometry.DefineMaterial("light_warm", null, new Color(255, 222, 175), 1.0f, unlit: true);
        _geometry.DefineMaterial("light_red", null, new Color(255, 70, 55), 1.0f, unlit: true);
        _geometry.DefineMaterial("screen", null, new Color(80, 170, 255), 1.0f, unlit: true);
    }

    private void DefineAreas()
    {
        // Order matters: specific sub-areas first (see AreaAt).
        _areas.Add(new DetentionArea(AdamCellAreaId, "Cell A-3 (Adam)", -CellBlockHalfWidth, 10.0f, -CellFrontX, 14.0f, CellBlockHeight, true));
        for (int i = 0; i < 5; i++)
        {
            float z0 = 2.0f + i * CellDepth;
            if (i != 2) _areas.Add(new DetentionArea($"lndf04.cellblock_a.cell_a{i + 1}", $"Cell A-{i + 1}", -CellBlockHalfWidth, z0, -CellFrontX, z0 + CellDepth, CellBlockHeight, true));
            _areas.Add(new DetentionArea($"lndf04.cellblock_a.cell_b{i + 1}", $"Cell B-{i + 1}", CellFrontX, z0, CellBlockHalfWidth, z0 + CellDepth, CellBlockHeight, true));
        }
        _areas.Add(new DetentionArea("lndf04.cellblock_a", "Cell Block A", -CellBlockHalfWidth, 0.0f, CellBlockHalfWidth, 24.0f, CellBlockHeight, true));
        _areas.Add(new DetentionArea("lndf04.common", "Common & Recreation", -10.0f, 24.0f, 10.0f, 40.0f, CommonHeight, true));
        _areas.Add(new DetentionArea("lndf04.mess_hall", "Mess Hall", 10.0f, 24.0f, 26.0f, 40.0f, MessHeight, true));
        _areas.Add(new DetentionArea("lndf04.maintenance", "Maintenance & Utilities (restricted)", -22.0f, 24.0f, -10.0f, 40.0f, MaintenanceHeight, false));
        _areas.Add(new DetentionArea("lndf04.security_checkpoint", "Security Checkpoint (restricted)", -CellBlockHalfWidth, -10.0f, CellBlockHalfWidth, 0.0f, SecurityHeight, false));
        _areas.Add(new DetentionArea("lndf04.administration", "Administration (restricted)", -14.0f, -10.0f, -CellBlockHalfWidth, 0.0f, SecurityHeight, false));
        _areas.Add(new DetentionArea("lndf04.hangar_connector", "Hangar Access Corridor (restricted)", -2.0f, -22.0f, 2.0f, -10.0f, ConnectorHeight, false));
        _areas.Add(new DetentionArea("lndf04.hangar", "Hangar 2 (restricted)", -16.0f, -46.0f, 16.0f, -22.0f, HangarHeight, false));
    }

    private void DefineDoors()
    {
        const string CellLocked = "Locked. This cell's occupant is on work detail.";
        for (int i = 0; i < 5; i++)
        {
            float z0 = 2.0f + i * CellDepth;
            float doorCenterZ = z0 + (CellDoorStart + CellDoorEnd) * 0.5f;
            string aId = $"door.cell_a{i + 1}";
            string bId = $"door.cell_b{i + 1}";
            _geometry.AddDoor(aId, new Vector3(0, 0, -1.25f), 0.8f);
            _geometry.AddDoor(bId, new Vector3(0, 0, -1.25f), 0.8f);
            bool isAdam = i == 2;
            _doors[aId] = new DetentionDoor(aId, isAdam ? "Your cell door (A-3)" : $"Cell A-{i + 1} door", new Vector3(-CellFrontX, 0.0f, doorCenterZ), !isAdam, CellLocked);
            _doors[bId] = new DetentionDoor(bId, $"Cell B-{i + 1} door", new Vector3(CellFrontX, 0.0f, doorCenterZ), true, CellLocked);
            _cellDoorIds.Add(aId);
            _cellDoorIds.Add(bId);
        }
        // B-2 and B-4 stand open during general population hours; they are not locked shut.
        _doors["door.cell_b2"] = _doors["door.cell_b2"] with { Restricted = false };
        _doors["door.cell_b4"] = _doors["door.cell_b4"] with { Restricted = false };

        const string Security = "Locked. Liberty Navy security clearance required.";
        _geometry.AddDoor(CellBlockGateId, new Vector3(2.2f, 0, 0), 1.1f);
        _doors[CellBlockGateId] = new DetentionDoor(CellBlockGateId, "Cell block security gate", new Vector3(0.0f, 0.0f, 0.0f), true, Security);
        _geometry.AddDoor(AdminDoorId, new Vector3(0, 2.6f, 0), 0.9f);
        _doors[AdminDoorId] = new DetentionDoor(AdminDoorId, "Administration door", new Vector3(-CellBlockHalfWidth, 0.0f, -5.25f), true, "Locked. Navy officers only.");
        _geometry.AddDoor(HangarAccessGateId, new Vector3(2.6f, 0, 0), 1.1f);
        _doors[HangarAccessGateId] = new DetentionDoor(HangarAccessGateId, "Hangar access gate", new Vector3(0.0f, 0.0f, -10.0f), true, "Locked. Flight deck personnel only.");
        _geometry.AddDoor(HangarBlastDoorId, new Vector3(0, 3.5f, 0), 2.2f);
        _doors[HangarBlastDoorId] = new DetentionDoor(HangarBlastDoorId, "Hangar 2 blast door", new Vector3(0.0f, 0.0f, -22.0f), true, "Sealed. Hangar 2 is under flight-deck lockdown.");
        _geometry.AddDoor(MaintenanceDoorId, new Vector3(0, 0, 1.45f), 1.0f);
        _doors[MaintenanceDoorId] = new DetentionDoor(MaintenanceDoorId, "Maintenance service door", new Vector3(-10.0f, 0.0f, 36.7f), true, "Locked. Maintenance staff only.");
    }

    // ---------------------------- helpers ----------------------------

    private void Floor(float x0, float z0, float x1, float z1, string material)
        => _geometry.AddBoxMinMax(new Vector3(x0, -0.25f, z0), new Vector3(x1, 0.0f, z1), material, solid: false);

    private void Ceiling(float x0, float z0, float x1, float z1, float height, string material = "ceiling")
        => _geometry.AddBoxMinMax(new Vector3(x0, height, z0), new Vector3(x1, height + 0.25f, z1), material, solid: false);

    /// <summary>Wall running along X at fixed Z, with openings (x0, x1, openingHeight).</summary>
    private void WallX(float z, float x0, float x1, float height, string material, params (float A, float B, float Top)[] openings)
    {
        float t = WallThickness * 0.5f;
        float cursor = x0;
        foreach ((float a, float b, float top) in openings.OrderBy(o => o.A))
        {
            if (a > cursor) _geometry.AddBoxMinMax(new Vector3(cursor, 0, z - t), new Vector3(a, height, z + t), material);
            if (top < height) _geometry.AddBoxMinMax(new Vector3(a, top, z - t), new Vector3(b, height, z + t), material);
            Floor(a, z - t, b, z + t, "floor_corridor");
            cursor = b;
        }
        if (cursor < x1) _geometry.AddBoxMinMax(new Vector3(cursor, 0, z - t), new Vector3(x1, height, z + t), material);
    }

    /// <summary>Wall running along Z at fixed X, with openings (z0, z1, openingHeight).</summary>
    private void WallZ(float x, float z0, float z1, float height, string material, params (float A, float B, float Top)[] openings)
    {
        float t = WallThickness * 0.5f;
        float cursor = z0;
        foreach ((float a, float b, float top) in openings.OrderBy(o => o.A))
        {
            if (a > cursor) _geometry.AddBoxMinMax(new Vector3(x - t, 0, cursor), new Vector3(x + t, height, a), material);
            if (top < height) _geometry.AddBoxMinMax(new Vector3(x - t, top, a), new Vector3(x + t, height, b), material);
            Floor(x - t, a, x + t, b, "floor_corridor");
            cursor = b;
        }
        if (cursor < z1) _geometry.AddBoxMinMax(new Vector3(x - t, 0, cursor), new Vector3(x + t, height, z1), material);
    }

    private void Box(float x0, float y0, float z0, float x1, float y1, float z1, string material, bool solid = true, string? door = null, bool emissive = false, string? label = null)
        => _geometry.AddBoxMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), material, solid, door, emissive, label);

    /// <summary>Navy-blue lower wall band: the Liberty Navy institutional livery.</summary>
    private void NavyBandX(float z, float x0, float x1, float side)
        => Box(x0, 0.0f, z + side * 0.15f, x1, 1.1f, z + side * 0.19f, "wall_navy", solid: false);

    private void NavyBandZ(float x, float z0, float z1, float side)
        => Box(x + side * 0.15f, 0.0f, z0, x + side * 0.19f, 1.1f, z1, "wall_navy", solid: false);

    // ---------------------------- rooms ----------------------------

    private void BuildCellBlock()
    {
        float w = CellBlockHalfWidth;
        Floor(-w, 0.0f, w, 24.0f, "floor_corridor");
        Ceiling(-w, 0.0f, w, 24.0f, CellBlockHeight);
        // Cell floors read differently from the corridor.
        for (int i = 0; i < 5; i++)
        {
            float z0 = 2.0f + i * CellDepth;
            Box(-w, 0.0f, z0, -CellFrontX, 0.02f, z0 + CellDepth, "floor_cell", solid: false);
            Box(CellFrontX, 0.0f, z0, w, 0.02f, z0 + CellDepth, "floor_cell", solid: false);
        }
        // Corridor centre line and the yellow "stay behind the line" strip at the gate.
        Box(-0.08f, 0.0f, 0.6f, 0.08f, 0.025f, 23.4f, "trim_navy", solid: false);
        Box(-2.4f, 0.0f, 0.9f, 2.4f, 0.03f, 1.3f, "hazard", solid: false);

        // Outer walls.
        WallZ(-w, 0.0f, 24.0f, CellBlockHeight, "wall_cell");
        WallZ(w, 0.0f, 24.0f, CellBlockHeight, "wall_cell");
        NavyBandZ(-w, 0.0f, 2.0f, 1);
        NavyBandZ(-w, 22.0f, 24.0f, 1);
        NavyBandZ(w, 0.0f, 2.0f, -1);
        NavyBandZ(w, 22.0f, 24.0f, -1);

        // Cell partitions and fronts.
        for (int i = 0; i <= 5; i++)
        {
            float z = 2.0f + i * CellDepth;
            _geometry.AddBoxMinMax(new Vector3(-w, 0, z - 0.15f), new Vector3(-CellFrontX + 0.05f, CellBlockHeight, z + 0.15f), "wall_cell");
            _geometry.AddBoxMinMax(new Vector3(CellFrontX - 0.05f, 0, z - 0.15f), new Vector3(w, CellBlockHeight, z + 0.15f), "wall_cell");
        }
        for (int i = 0; i < 5; i++)
        {
            float z0 = 2.0f + i * CellDepth;
            BuildCellFront(-1, z0, $"door.cell_a{i + 1}");
            BuildCellFront(1, z0, $"door.cell_b{i + 1}");
            BuildCellFurniture(-1, z0, adam: i == 2);
            BuildCellFurniture(1, z0, adam: false);
            float labelZ = z0 + (CellDoorStart + CellDoorEnd) * 0.5f;
            _signs.Add(new DetentionSign(i == 2 ? "A-3  ADAM" : $"A-{i + 1}", new Vector3(-CellFrontX + 0.15f, 3.35f, labelZ), i == 2 ? new Color(255, 210, 120) : new Color(190, 205, 230)));
            _signs.Add(new DetentionSign($"B-{i + 1}", new Vector3(CellFrontX - 0.15f, 3.35f, labelZ), new Color(190, 205, 230)));
        }

        // North end: open archway into the common hall (wall shared with the common area).
        WallX(24.0f, -10.0f, 10.0f, CommonHeight, "wall_cell", (-2.0f, 2.0f, 3.4f));
        Box(-2.3f, 0.0f, 23.75f, -2.0f, 3.4f, 24.25f, "trim_navy");
        Box(2.0f, 0.0f, 23.75f, 2.3f, 3.4f, 24.25f, "trim_navy");
        Box(-2.3f, 3.4f, 23.75f, 2.3f, 3.75f, 24.25f, "trim_navy", solid: false);
        _signs.Add(new DetentionSign("CELL BLOCK A", new Vector3(0.0f, 4.05f, 24.3f), new Color(200, 215, 240)));
        _signs.Add(new DetentionSign("CELL BLOCK A", new Vector3(0.0f, 3.9f, 23.7f), new Color(200, 215, 240)));

        // South end: the security gate (restricted). Bars slide east into the wall pocket.
        WallX(0.0f, -w, w, SecurityHeight + 0.6f, "security_red", (-1.1f, 1.1f, 3.0f));
        for (float x = -1.0f; x <= 1.01f; x += 0.2f)
            Box(x - 0.035f, 0.0f, -0.07f, x + 0.035f, 2.98f, -0.0f, "steel", solid: false, door: CellBlockGateId);
        Box(-1.1f, 1.2f, -0.08f, 1.1f, 1.28f, 0.0f, "steel", solid: false, door: CellBlockGateId);
        Box(-1.1f, 2.4f, -0.08f, 1.1f, 2.48f, 0.0f, "steel", solid: false, door: CellBlockGateId);
        _geometry.AddBoxMinMax(new Vector3(-1.1f, 0, -0.12f), new Vector3(1.1f, 3.0f, 0.12f), "steel", solid: true, doorId: CellBlockGateId, label: "cell block gate");
        Box(-1.6f, 3.0f, 0.15f, 1.6f, 3.12f, 0.2f, "light_red", solid: false, emissive: true);
        _signs.Add(new DetentionSign("SECURITY CHECKPOINT - AUTHORIZED PERSONNEL ONLY", new Vector3(0.0f, 3.45f, 0.25f), new Color(255, 120, 110)));
    }

    /// <summary>Bars, header, and sliding door for one cell. side=-1 west (A), +1 east (B).</summary>
    private void BuildCellFront(int side, float z0, string doorId)
    {
        float x = side * CellFrontX;
        float doorA = z0 + CellDoorStart;
        float doorB = z0 + CellDoorEnd;
        // Header above bars.
        Box(x - 0.12f, 3.0f, z0 + 0.15f, x + 0.12f, CellBlockHeight, z0 + CellDepth - 0.15f, "steel_dark");
        // Fixed bar segments: visible posts plus one smooth collider per segment.
        foreach ((float a, float b) in new[] { (z0 + 0.15f, doorA), (doorB, z0 + CellDepth - 0.15f) })
        {
            for (float z = a + 0.095f; z < b - 0.02f; z += 0.19f)
                Box(x - 0.024f, 0.0f, z - 0.024f, x + 0.024f, 3.0f, z + 0.024f, "steel", solid: false);
            Box(x - 0.05f, 1.15f, a, x + 0.05f, 1.22f, b, "steel", solid: false);
            Box(x - 0.05f, 2.3f, a, x + 0.05f, 2.37f, b, "steel", solid: false);
            Box(x - 0.06f, 0.0f, a, x + 0.06f, 0.08f, b, "steel_dark", solid: false);
            _geometry.AddInvisibleCollider(new Vector3(x - 0.06f, 0.0f, a), new Vector3(x + 0.06f, 3.0f, b), "cell bars");
        }
        // Sliding door on the corridor side of the bar line; it slides south over the fixed bars.
        float doorX = x - side * 0.14f;
        for (float z = doorA + 0.095f; z < doorB - 0.02f; z += 0.19f)
            Box(doorX - 0.024f, 0.0f, z - 0.024f, doorX + 0.024f, 2.95f, z + 0.024f, "steel", solid: false, door: doorId);
        Box(doorX - 0.05f, 1.15f, doorA, doorX + 0.05f, 1.25f, doorB, "steel_dark", solid: false, door: doorId);
        Box(doorX - 0.05f, 2.85f, doorA, doorX + 0.05f, 2.95f, doorB, "steel_dark", solid: false, door: doorId);
        _geometry.AddBoxMinMax(new Vector3(doorX - 0.06f, 0.0f, doorA), new Vector3(doorX + 0.06f, 2.95f, doorB), "steel", solid: true, doorId: doorId, label: "cell door");
        // Door status light.
        Box(x - side * 0.15f - 0.03f, 3.05f, doorB + 0.05f, x - side * 0.15f + 0.03f, 3.2f, doorB + 0.2f, doorId == AdamCellDoorId ? "light_warm" : "light_red", solid: false, emissive: true);
    }

    private void BuildCellFurniture(int side, float z0, bool adam)
    {
        float wall = side * CellBlockHalfWidth;          // back wall
        float inward = -side;                             // direction from back wall toward corridor
        float Bx(float offsetFromWall) => wall + inward * offsetFromWall;
        (float, float) Span(float a, float b) { float p = Bx(a), q = Bx(b); return (MathF.Min(p, q), MathF.Max(p, q)); }

        // Bunk: steel frame, mattress, pillow — along the back wall, south half of the cell.
        (float bx0, float bx1) = Span(0.15f, 1.05f);
        Box(bx0, 0.0f, z0 + 0.3f, bx1, 0.45f, z0 + 2.35f, "steel_dark", label: "bunk");
        Box(bx0 + 0.04f, 0.45f, z0 + 0.34f, bx1 - 0.04f, 0.62f, z0 + 2.31f, "fabric", solid: false);
        Box(bx0 + 0.12f, 0.62f, z0 + 0.42f, bx1 - 0.12f, 0.72f, z0 + 0.82f, "linen", solid: false);
        // Upper bunk frame on the far cells only (keeps Adam's cell feeling personal).
        if (!adam)
        {
            Box(bx0, 1.55f, z0 + 0.3f, bx1, 1.68f, z0 + 2.35f, "steel_dark", solid: false);
            Box(bx0 + 0.04f, 1.68f, z0 + 0.34f, bx1 - 0.04f, 1.82f, z0 + 2.31f, "fabric", solid: false);
            Box(bx0, 0.45f, z0 + 2.28f, bx1, 1.68f, z0 + 2.35f, "steel_dark", solid: false);
        }
        // Locker against the back wall, north of the bunk.
        (float lx0, float lx1) = Span(0.15f, 0.75f);
        Box(lx0, 0.0f, z0 + 2.95f, lx1, 1.9f, z0 + 3.75f, "trim_navy", label: "locker");
        (float lfx0, float lfx1) = Span(0.74f, 0.77f);
        Box(lfx0, 1.2f, z0 + 3.3f, lfx1, 1.6f, z0 + 3.4f, "steel", solid: false);
        // Steel toilet and washbasin by the bars, south corner.
        (float tx0, float tx1) = Span(3.0f, 3.5f);
        Box(tx0, 0.0f, z0 + 0.3f, tx1, 0.45f, z0 + 0.8f, "steel", label: "toilet");
        (float sx0, float sx1) = Span(3.0f, 3.5f);
        Box(sx0, 0.75f, z0 + 0.15f, sx1, 0.95f, z0 + 0.55f, "steel", solid: false);
        Box(sx0 + 0.15f, 1.3f, z0 + 0.15f, sx1 - 0.15f, 1.8f, z0 + 0.18f, "steel", solid: false); // polished steel mirror
        // Wall shelf above the bunk.
        (float shx0, float shx1) = Span(0.15f, 0.45f);
        Box(shx0, 1.95f, z0 + 0.6f, shx1, 2.0f, z0 + 1.8f, "steel_dark", solid: false);
        // Navy band on the back wall and the cell ceiling light.
        (float nx0, float nx1) = Span(0.15f, 0.19f);
        Box(nx0, 0.0f, z0 + 0.15f, nx1, 1.1f, z0 + CellDepth - 0.15f, "wall_navy", solid: false);
        float cx = side * (CellFrontX + CellBlockHalfWidth) * 0.5f;
        Box(cx - 0.5f, CellBlockHeight - 0.08f, z0 + 1.6f, cx + 0.5f, CellBlockHeight, z0 + 2.4f, adam ? "light_warm" : "light_cool", solid: false, emissive: true);
        if (adam)
        {
            // A small fold-down desk and stool: Adam's only furniture of his own.
            (float dx0, float dx1) = Span(0.15f, 0.65f);
            Box(dx0, 0.72f, z0 + 2.45f, dx1, 0.78f, z0 + 2.9f, "steel_dark", solid: false);
            (float px0, float px1) = Span(1.4f, 1.75f);
            Box(px0, 0.0f, z0 + 2.5f, px1, 0.45f, z0 + 2.85f, "steel_dark", label: "stool");
            Box(dx0 + 0.05f, 0.78f, z0 + 2.55f, dx0 + 0.3f, 0.81f, z0 + 2.8f, "linen", solid: false); // a few papers
        }
    }

    private void BuildCommonArea()
    {
        Floor(-10.0f, 24.0f, 10.0f, 40.0f, "floor_corridor");
        Ceiling(-10.0f, 24.0f, 10.0f, 40.0f, CommonHeight);
        WallX(40.0f, -10.0f, 10.0f, CommonHeight, "wall_cell");
        NavyBandX(40.0f, -10.0f, 10.0f, -1);
        NavyBandX(24.0f, -10.0f, -2.3f, 1);
        NavyBandX(24.0f, 2.3f, 10.0f, 1);

        // Newsfeed screen on the north wall.
        Box(-2.6f, 1.6f, 39.7f, 2.6f, 3.2f, 39.85f, "steel_dark");
        Box(-2.4f, 1.75f, 39.65f, 2.4f, 3.05f, 39.7f, "screen", solid: false, emissive: true);
        _signs.Add(new DetentionSign("RECREATION", new Vector3(0.0f, 3.65f, 39.6f), new Color(200, 215, 240)));

        // Four tables with fixed stools (bolted-down institutional furniture).
        foreach ((float tx, float tz) in new[] { (-5.5f, 29.0f), (5.5f, 29.0f), (-5.5f, 34.5f), (5.5f, 34.5f) })
        {
            Box(tx - 0.9f, 0.0f, tz - 0.9f, tx + 0.9f, 0.76f, tz + 0.9f, "steel_dark", label: "table");
            Box(tx - 1.0f, 0.76f, tz - 1.0f, tx + 1.0f, 0.82f, tz + 1.0f, "steel", solid: false);
            foreach ((float sx, float sz) in new[] { (-1.55f, 0.0f), (1.55f, 0.0f), (0.0f, -1.55f), (0.0f, 1.55f) })
                Box(tx + sx - 0.22f, 0.0f, tz + sz - 0.22f, tx + sx + 0.22f, 0.46f, tz + sz + 0.22f, "trim_navy", label: "stool");
        }
        // Raised guard observation booth (north-east corner): solid platform with a window band.
        Box(6.5f, 0.0f, 37.0f, 10.0f, 2.2f, 40.0f, "wall_navy", label: "observation booth");
        Box(6.5f, 2.2f, 37.0f, 10.0f, 3.2f, 37.08f, "light_cool", solid: false, emissive: true);
        Box(6.4f, 3.2f, 36.9f, 10.0f, 3.4f, 40.0f, "steel_dark", solid: false);
        _signs.Add(new DetentionSign("GUARD OBSERVATION", new Vector3(8.25f, 3.6f, 36.85f), new Color(140, 190, 255)));
        // Medical cabinet on the west wall (future medical interaction point).
        Box(-9.85f, 0.9f, 26.0f, -9.45f, 2.1f, 27.4f, "linen", label: "medical cabinet");
        Box(-9.46f, 1.35f, 26.55f, -9.42f, 1.65f, 26.85f, "light_red", solid: false, emissive: true);
        _signs.Add(new DetentionSign("MEDICAL", new Vector3(-9.35f, 2.4f, 26.7f), new Color(120, 240, 150)));
        // Support pillars.
        foreach ((float px, float pz) in new[] { (-3.0f, 32.0f), (3.0f, 32.0f) })
            Box(px - 0.3f, 0.0f, pz - 0.3f, px + 0.3f, CommonHeight, pz + 0.3f, "trim_navy", label: "pillar");
        // Exercise mats.
        Box(-9.0f, 0.0f, 37.0f, -6.0f, 0.04f, 39.2f, "fabric", solid: false);
    }

    private void BuildMessHall()
    {
        Floor(10.0f, 24.0f, 26.0f, 40.0f, "floor_cell");
        Ceiling(10.0f, 24.0f, 26.0f, 40.0f, MessHeight);
        // Shared wall with the common area: open arch.
        WallZ(10.0f, 24.0f, 40.0f, CommonHeight, "sand_panel", (29.0f, 33.0f, 3.4f));
        Box(9.75f, 3.4f, 28.8f, 10.25f, 3.7f, 33.2f, "trim_navy", solid: false);
        WallX(40.0f, 10.0f, 26.0f, MessHeight, "sand_panel");
        WallX(24.0f, 10.0f, 26.0f, MessHeight, "sand_panel");
        WallZ(26.0f, 24.0f, 40.0f, MessHeight, "sand_panel");
        NavyBandX(40.0f, 10.0f, 26.0f, -1);
        NavyBandX(24.0f, 10.0f, 26.0f, 1);
        _signs.Add(new DetentionSign("MESS HALL", new Vector3(10.3f, 3.9f, 31.0f), new Color(255, 225, 170)));
        _signs.Add(new DetentionSign("MESS HALL", new Vector3(9.7f, 3.9f, 31.0f), new Color(255, 225, 170)));

        // Serving line: counter with a sneeze guard, kitchen wall behind.
        Box(23.6f, 0.0f, 26.0f, 24.6f, 0.95f, 38.0f, "steel", label: "serving counter");
        Box(23.6f, 1.35f, 26.0f, 24.6f, 1.4f, 38.0f, "steel_dark", solid: false);
        Box(23.62f, 0.95f, 26.0f, 23.66f, 1.35f, 38.0f, "light_cool", solid: false);
        Box(24.6f, 0.0f, 24.15f, 25.85f, MessHeight, 39.85f, "steel_dark", label: "kitchen wall");
        Box(24.55f, 1.2f, 27.0f, 24.6f, 2.4f, 37.0f, "light_warm", solid: false, emissive: true);
        // Tray rail.
        Box(23.2f, 0.85f, 26.0f, 23.6f, 0.9f, 38.0f, "steel", solid: false);

        // Three long tables with fixed benches.
        foreach (float tz in new[] { 27.0f, 31.0f, 35.5f })
        {
            Box(13.0f, 0.0f, tz - 0.5f, 21.0f, 0.76f, tz + 0.5f, "steel_dark", label: "dining table");
            Box(12.9f, 0.76f, tz - 0.55f, 21.1f, 0.8f, tz + 0.55f, "steel", solid: false);
            Box(13.2f, 0.0f, tz - 1.25f, 20.8f, 0.45f, tz - 0.85f, "trim_navy", label: "bench");
            Box(13.2f, 0.0f, tz + 0.85f, 20.8f, 0.45f, tz + 1.25f, "trim_navy", label: "bench");
        }
        // Tray stacks and a water station.
        Box(22.4f, 0.0f, 38.6f, 23.4f, 1.0f, 39.7f, "steel", label: "tray stack");
        Box(11.0f, 0.0f, 38.8f, 12.2f, 1.3f, 39.7f, "steel", label: "water station");
    }

    private void BuildMaintenance()
    {
        Floor(-22.0f, 24.0f, -10.0f, 40.0f, "grate");
        Ceiling(-22.0f, 24.0f, -10.0f, 40.0f, MaintenanceHeight, "rust");
        // Shared wall with the common area: restricted service door.
        WallZ(-10.0f, 24.0f, 40.0f, CommonHeight, "rust", (36.0f, 37.4f, 2.6f));
        _geometry.AddBoxMinMax(new Vector3(-10.1f, 0.0f, 36.0f), new Vector3(-9.9f, 2.6f, 37.4f), "security_red", solid: true, doorId: MaintenanceDoorId, label: "maintenance door");
        Box(-9.84f, 1.2f, 36.2f, -9.8f, 1.5f, 37.2f, "hazard", solid: false, door: MaintenanceDoorId);
        Box(-9.84f, 2.65f, 36.3f, -9.8f, 2.8f, 37.1f, "light_red", solid: false, emissive: true);
        _signs.Add(new DetentionSign("MAINTENANCE - RESTRICTED", new Vector3(-9.75f, 3.15f, 36.7f), new Color(255, 170, 60)));
        WallX(40.0f, -22.0f, -10.0f, MaintenanceHeight, "rust");
        WallX(24.0f, -22.0f, -10.0f, MaintenanceHeight, "rust");
        WallZ(-22.0f, 24.0f, 40.0f, MaintenanceHeight, "rust");

        // Pipe runs along the north and west walls.
        Box(-21.85f, 3.2f, 24.2f, -21.45f, 3.6f, 39.8f, "steel_dark", solid: false);
        Box(-21.85f, 2.6f, 24.2f, -21.55f, 2.9f, 39.8f, "rust", solid: false);
        Box(-21.8f, 3.6f, 39.45f, -10.2f, 3.95f, 39.8f, "steel_dark", solid: false);
        // Generator / life-support units.
        Box(-20.5f, 0.0f, 34.0f, -17.0f, 2.6f, 38.5f, "steel_dark", label: "life support unit");
        Box(-20.3f, 2.6f, 34.2f, -17.2f, 2.75f, 38.3f, "hazard", solid: false);
        Box(-17.05f, 1.2f, 35.0f, -17.0f, 1.8f, 37.5f, "screen", solid: false, emissive: true);
        Box(-15.5f, 0.0f, 36.5f, -13.0f, 2.2f, 39.5f, "rust", label: "pump housing");
        // Workbench and tool lockers.
        Box(-16.0f, 0.0f, 24.3f, -12.0f, 0.9f, 25.2f, "steel", label: "workbench");
        Box(-16.0f, 0.9f, 24.3f, -12.0f, 0.95f, 25.2f, "rust", solid: false);
        Box(-21.7f, 0.0f, 24.3f, -19.5f, 2.0f, 25.0f, "trim_navy", label: "tool lockers");
        // Ventilation shaft (future alternative escape route) on the west wall.
        Box(-21.85f, 0.4f, 30.0f, -21.75f, 2.0f, 32.0f, "grate", solid: false);
        Box(-21.85f, 2.0f, 29.9f, -21.6f, 2.15f, 32.1f, "hazard", solid: false);
        _signs.Add(new DetentionSign("VENT SHAFT 7", new Vector3(-21.6f, 2.5f, 31.0f), new Color(255, 190, 90)));
        // Crates and a hazard-marked floor hatch.
        Box(-13.5f, 0.0f, 27.0f, -12.3f, 1.2f, 28.2f, "rust", label: "crate");
        Box(-12.2f, 0.0f, 27.2f, -11.3f, 0.9f, 28.1f, "steel_dark", label: "crate");
        Box(-17.0f, 0.0f, 28.0f, -15.0f, 0.03f, 30.0f, "hazard", solid: false);
    }

    private void BuildSecurityAndAdministration()
    {
        float w = CellBlockHalfWidth;
        Floor(-w, -10.0f, w, 0.0f, "floor_corridor");
        Ceiling(-w, -10.0f, w, 0.0f, SecurityHeight);
        Floor(-14.0f, -10.0f, -w, 0.0f, "floor_cell");
        Ceiling(-14.0f, -10.0f, -w, 0.0f, SecurityHeight);

        WallZ(w, -10.0f, 0.0f, SecurityHeight, "wall_admin");
        // Security / administration shared wall with the admin door (slides up).
        WallZ(-w, -10.0f, 0.0f, SecurityHeight, "wall_admin", (-6.0f, -4.5f, 2.6f));
        _geometry.AddBoxMinMax(new Vector3(-w - 0.1f, 0.0f, -6.0f), new Vector3(-w + 0.1f, 2.6f, -4.5f), "trim_navy", solid: true, doorId: AdminDoorId, label: "admin door");
        _signs.Add(new DetentionSign("ADMINISTRATION", new Vector3(-w + 0.2f, 2.95f, -5.25f), new Color(200, 215, 240)));
        WallX(0.0f, -14.0f, -w, SecurityHeight, "wall_admin");
        WallZ(-14.0f, -10.0f, 0.0f, SecurityHeight, "wall_admin");
        // South wall with the hangar access gate (slides east).
        WallX(-10.0f, -14.0f, w, SecurityHeight, "security_red", (-1.25f, 1.25f, 3.0f));
        _geometry.AddBoxMinMax(new Vector3(-1.25f, 0.0f, -10.1f), new Vector3(1.25f, 3.0f, -9.9f), "steel_dark", solid: true, doorId: HangarAccessGateId, label: "hangar access gate");
        Box(-1.1f, 1.3f, -9.9f, 1.1f, 1.6f, -9.86f, "hazard", solid: false, door: HangarAccessGateId);
        _signs.Add(new DetentionSign("HANGAR ACCESS", new Vector3(0.0f, 3.3f, -9.75f), new Color(255, 200, 120)));

        // Restricted line and body scanner arch on the central walkway.
        Box(-w + 0.2f, 0.0f, -1.0f, w - 0.2f, 0.03f, -0.7f, "security_red", solid: false);
        Box(-1.6f, 0.0f, -5.4f, -1.25f, 2.7f, -4.6f, "steel_dark", label: "scanner arch");
        Box(1.25f, 0.0f, -5.4f, 1.6f, 2.7f, -4.6f, "steel_dark", label: "scanner arch");
        Box(-1.6f, 2.7f, -5.4f, 1.6f, 3.0f, -4.6f, "steel_dark", solid: false);
        Box(-1.25f, 2.6f, -5.1f, 1.25f, 2.7f, -4.9f, "light_red", solid: false, emissive: true);
        // Guard desk (east) with terminals; glass-like light band.
        Box(2.2f, 0.0f, -4.5f, 5.2f, 1.1f, -3.6f, "trim_navy", label: "guard desk");
        Box(2.2f, 1.1f, -4.5f, 5.2f, 1.16f, -3.6f, "steel", solid: false);
        Box(3.2f, 1.16f, -4.2f, 4.0f, 1.7f, -4.15f, "screen", solid: false, emissive: true);
        Box(2.2f, 0.0f, -8.5f, 2.35f, 1.1f, -4.5f, "trim_navy", label: "guard desk return");
        // Weapons locker and armoured response staging bay (west).
        Box(-6.2f, 0.0f, -9.7f, -4.2f, 2.3f, -9.0f, "security_red", label: "weapons locker");
        Box(-6.0f, 0.0f, -8.7f, -3.2f, 0.03f, -6.8f, "hazard", solid: false);
        _signs.Add(new DetentionSign("RESPONSE STAGING", new Vector3(-4.6f, 2.6f, -8.95f), new Color(255, 120, 110)));

        // Administration office: desks, filing cabinets, a Liberty Navy wall panel.
        Box(-12.5f, 0.0f, -4.0f, -10.0f, 0.76f, -2.8f, "steel_dark", label: "desk");
        Box(-12.5f, 0.0f, -8.5f, -10.0f, 0.76f, -7.3f, "steel_dark", label: "desk");
        Box(-11.6f, 0.76f, -3.7f, -10.9f, 1.2f, -3.65f, "screen", solid: false, emissive: true);
        Box(-13.85f, 0.0f, -2.0f, -13.25f, 1.4f, -0.3f, "steel", label: "filing cabinet");
        Box(-13.85f, 1.2f, -8.0f, -13.8f, 2.6f, -5.0f, "wall_navy", solid: false);
        _signs.Add(new DetentionSign("LIBERTY NAVY", new Vector3(-13.7f, 2.85f, -6.5f), new Color(200, 215, 240)));
    }

    private void BuildHangarConnection()
    {
        // Connector corridor.
        Floor(-2.0f, -22.0f, 2.0f, -10.0f, "floor_corridor");
        Ceiling(-2.0f, -22.0f, 2.0f, -10.0f, ConnectorHeight);
        WallZ(-2.0f, -22.0f, -10.0f, ConnectorHeight, "wall_cell");
        WallZ(2.0f, -22.0f, -10.0f, ConnectorHeight, "wall_cell");
        NavyBandZ(-2.0f, -22.0f, -10.0f, 1);
        NavyBandZ(2.0f, -22.0f, -10.0f, -1);
        Box(-1.9f, 0.0f, -21.6f, 1.9f, 0.03f, -21.1f, "hazard", solid: false);

        // Hangar 2.
        Floor(-16.0f, -46.0f, 16.0f, -22.0f, "floor_hangar");
        Ceiling(-16.0f, -46.0f, 16.0f, -22.0f, HangarHeight, "steel_dark");
        WallX(-22.0f, -16.0f, 16.0f, HangarHeight, "wall_cell", (-1.5f, 1.5f, 3.4f));
        _geometry.AddBoxMinMax(new Vector3(-1.5f, 0.0f, -22.15f), new Vector3(1.5f, 3.4f, -21.85f), "steel_dark", solid: true, doorId: HangarBlastDoorId, label: "blast door");
        Box(-1.45f, 0.0f, -22.2f, 1.45f, 0.6f, -22.16f, "hazard", solid: false, door: HangarBlastDoorId);
        Box(-1.8f, 3.45f, -22.25f, 1.8f, 3.55f, -22.15f, "light_red", solid: false, emissive: true);
        _signs.Add(new DetentionSign("HANGAR 2", new Vector3(0.0f, 4.1f, -22.3f), new Color(255, 200, 120)));
        _signs.Add(new DetentionSign("HANGAR 2 - FLIGHT DECK", new Vector3(0.0f, 3.95f, -21.7f), new Color(255, 200, 120)));
        WallX(-46.0f, -16.0f, 16.0f, HangarHeight, "wall_cell");
        WallZ(-16.0f, -46.0f, -22.0f, HangarHeight, "wall_cell");
        WallZ(16.0f, -46.0f, -22.0f, HangarHeight, "wall_cell");
        // Space-facing bay door (closed), outlined by hazard paint and lights.
        Box(-12.0f, 0.0f, -45.85f, 12.0f, 8.0f, -45.7f, "steel_dark", solid: false);
        Box(-12.0f, 8.0f, -45.85f, 12.0f, 8.4f, -45.6f, "hazard", solid: false);
        Box(-12.4f, 0.0f, -45.85f, -12.0f, 8.4f, -45.6f, "hazard", solid: false);
        Box(12.0f, 0.0f, -45.85f, 12.4f, 8.4f, -45.6f, "hazard", solid: false);
        _signs.Add(new DetentionSign("BAY DOOR - VACUUM BEYOND", new Vector3(0.0f, 8.9f, -45.5f), new Color(255, 120, 110)));
        // Landing pad with hazard border.
        Box(-8.0f, 0.0f, -42.0f, 8.0f, 0.03f, -30.0f, "steel_dark", solid: false);
        Box(-8.0f, 0.03f, -42.0f, 8.0f, 0.05f, -41.6f, "hazard", solid: false);
        Box(-8.0f, 0.03f, -30.4f, 8.0f, 0.05f, -30.0f, "hazard", solid: false);
        Box(-8.0f, 0.03f, -42.0f, -7.6f, 0.05f, -30.0f, "hazard", solid: false);
        Box(7.6f, 0.03f, -42.0f, 8.0f, 0.05f, -30.0f, "hazard", solid: false);
        _signs.Add(new DetentionSign("PAD 1", new Vector3(-7.8f, 0.6f, -29.8f), new Color(255, 220, 120)));
        // Collision envelope for the parked craft placeholder.
        _geometry.AddInvisibleCollider(new Vector3(-6.0f, 0.0f, -41.0f), new Vector3(6.0f, 3.2f, -31.0f), "parked craft");
        // Service gantry, fuel tanks, crates.
        Box(-14.5f, 0.0f, -40.0f, -14.0f, 6.0f, -39.5f, "steel_dark", label: "gantry leg");
        Box(-14.5f, 0.0f, -32.5f, -14.0f, 6.0f, -32.0f, "steel_dark", label: "gantry leg");
        Box(-14.5f, 6.0f, -40.0f, -10.0f, 6.4f, -32.0f, "steel_dark", solid: false);
        Box(11.5f, 0.0f, -44.5f, 15.5f, 3.0f, -40.5f, "security_red", label: "fuel tank");
        Box(12.0f, 0.0f, -30.0f, 14.0f, 1.6f, -28.0f, "rust", label: "cargo crate");
        Box(13.0f, 0.0f, -27.5f, 15.0f, 1.2f, -25.5f, "steel_dark", label: "cargo crate");
        Box(-15.8f, 0.0f, -27.0f, -13.0f, 2.2f, -23.0f, "wall_navy", label: "flight control booth");
        Box(-13.05f, 1.2f, -26.5f, -13.0f, 2.0f, -23.5f, "screen", solid: false, emissive: true);
    }

    private void BuildLighting()
    {
        Color cool = new(205, 220, 255);
        Color warm = new(255, 215, 165);
        Color red = new(255, 70, 50);
        // Cells.
        for (int i = 0; i < 5; i++)
        {
            float zc = 2.0f + i * CellDepth + 2.0f;
            _geometry.AddLight(new Vector3(-4.5f, 3.8f, zc), i == 2 ? warm : cool, 5.0f, i == 2 ? 0.95f : 0.75f);
            _geometry.AddLight(new Vector3(4.5f, 3.8f, zc), cool, 5.0f, 0.7f);
        }
        // Corridor fixtures and their emissive housings.
        for (float z = 2.0f; z <= 22.0f; z += 4.0f)
        {
            _geometry.AddLight(new Vector3(0.0f, 3.9f, z), cool, 6.5f, 0.85f);
            Box(-0.7f, CellBlockHeight - 0.1f, z - 0.15f, 0.7f, CellBlockHeight, z + 0.15f, "light_cool", solid: false, emissive: true);
        }
        _geometry.AddLight(new Vector3(0.0f, 2.8f, 0.6f), red, 3.5f, 0.6f);
        // Common.
        foreach ((float x, float z) in new[] { (-5.0f, 28.0f), (5.0f, 28.0f), (-5.0f, 35.5f), (5.0f, 35.5f), (0.0f, 32.0f) })
        {
            _geometry.AddLight(new Vector3(x, 4.6f, z), cool, 9.0f, 0.85f);
            Box(x - 1.0f, CommonHeight - 0.1f, z - 0.2f, x + 1.0f, CommonHeight, z + 0.2f, "light_cool", solid: false, emissive: true);
        }
        _geometry.AddLight(new Vector3(0.0f, 2.4f, 38.8f), new Color(90, 170, 255), 5.0f, 0.6f);
        // Mess hall (warmer).
        foreach ((float x, float z) in new[] { (14.0f, 28.0f), (20.0f, 28.0f), (14.0f, 35.0f), (20.0f, 35.0f) })
        {
            _geometry.AddLight(new Vector3(x, 3.9f, z), warm, 8.0f, 0.85f);
            Box(x - 1.0f, MessHeight - 0.1f, z - 0.2f, x + 1.0f, MessHeight, z + 0.2f, "light_warm", solid: false, emissive: true);
        }
        _geometry.AddLight(new Vector3(23.0f, 2.0f, 32.0f), warm, 5.0f, 0.7f);
        // Maintenance (dim, amber work lights).
        Color amber = new(255, 175, 90);
        foreach ((float x, float z) in new[] { (-16.0f, 27.0f), (-16.0f, 33.0f), (-13.0f, 38.0f), (-20.0f, 31.0f) })
        {
            _geometry.AddLight(new Vector3(x, 3.9f, z), amber, 7.0f, 0.75f);
            Box(x - 0.4f, MaintenanceHeight - 0.12f, z - 0.15f, x + 0.4f, MaintenanceHeight, z + 0.15f, "light_warm", solid: false, emissive: true);
        }
        // Security and administration.
        foreach ((float x, float z) in new[] { (0.0f, -2.5f), (0.0f, -7.5f), (-4.0f, -5.0f), (4.0f, -5.0f) })
        {
            _geometry.AddLight(new Vector3(x, 3.4f, z), cool, 6.0f, 0.9f);
            Box(x - 0.6f, SecurityHeight - 0.08f, z - 0.15f, x + 0.6f, SecurityHeight, z + 0.15f, "light_cool", solid: false, emissive: true);
        }
        _geometry.AddLight(new Vector3(0.0f, 2.8f, -5.0f), red, 3.0f, 0.5f);
        foreach ((float x, float z) in new[] { (-10.25f, -2.5f), (-10.25f, -7.5f) })
        {
            _geometry.AddLight(new Vector3(x, 3.4f, z), warm, 6.5f, 0.85f);
            Box(x - 0.6f, SecurityHeight - 0.08f, z - 0.15f, x + 0.6f, SecurityHeight, z + 0.15f, "light_warm", solid: false, emissive: true);
        }
        // Connector.
        foreach (float z in new[] { -13.0f, -19.0f })
        {
            _geometry.AddLight(new Vector3(0.0f, 3.4f, z), cool, 5.5f, 0.8f);
            Box(-0.5f, ConnectorHeight - 0.08f, z - 0.15f, 0.5f, ConnectorHeight, z + 0.15f, "light_cool", solid: false, emissive: true);
        }
        // Hangar floodlights.
        foreach ((float x, float z) in new[] { (-9.0f, -28.0f), (9.0f, -28.0f), (-9.0f, -40.0f), (9.0f, -40.0f), (0.0f, -34.0f) })
        {
            _geometry.AddLight(new Vector3(x, 10.0f, z), cool, 22.0f, 1.0f);
            Box(x - 1.5f, HangarHeight - 0.15f, z - 0.4f, x + 1.5f, HangarHeight, z + 0.4f, "light_cool", solid: false, emissive: true);
        }
        _geometry.AddLight(new Vector3(0.0f, 7.0f, -44.0f), red, 9.0f, 0.5f);
    }

    private void DefineNpcMarkers()
    {
        _npcMarkers.Add(new DetentionNpcMarker("npc.guard.cellblock_gate", "security-guard", new Vector3(4.6f, 0.0f, 1.0f), 0.0f, "Cell block gate post; watches the corridor."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.guard.cellblock_patrol", "security-guard", new Vector3(-0.8f, 0.0f, 12.0f), 0.0f, "Corridor patrol route anchor (patrols deferred)."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.guard.observation", "security-guard", new Vector3(8.25f, 0.0f, 36.2f), 200.0f, "Below the common-area observation booth."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.guard.mess", "security-guard", new Vector3(12.0f, 0.0f, 38.0f), 150.0f, "Mess hall watch position."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.guard.checkpoint_desk", "security-guard", new Vector3(3.7f, 0.0f, -5.6f), 0.0f, "Behind the checkpoint desk."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.armored.response_staging", "armored-response", new Vector3(-4.6f, 0.0f, -7.8f), 45.0f, "Armoured response team staging square."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.officer.administration", "navy-officer", new Vector3(-11.25f, 0.0f, -5.4f), 90.0f, "Duty officer between the admin desks."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.guard.hangar_deck", "security-guard", new Vector3(5.5f, 0.0f, -25.0f), 180.0f, "Flight deck sentry inside the blast door."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.maintenance.technician", "maintenance", new Vector3(-14.0f, 0.0f, 26.2f), 0.0f, "At the workbench."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.maintenance.hangar_tech", "maintenance", new Vector3(-11.5f, 0.0f, -36.0f), 90.0f, "Under the hangar service gantry."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.medical.orderly", "medical", new Vector3(-8.6f, 0.0f, 27.6f), -90.0f, "Medical cabinet in the common area."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.prisoner.common_table_1", "prisoner", new Vector3(-7.65f, 0.0f, 29.0f), 90.0f, "Seated/standing at a recreation table."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.prisoner.common_table_2", "prisoner", new Vector3(5.5f, 0.0f, 32.2f), 180.0f, "Recreation table group."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.prisoner.mess_line", "prisoner", new Vector3(22.6f, 0.0f, 30.0f), 90.0f, "Waiting in the serving line."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.prisoner.cell_b2", "prisoner", new Vector3(4.0f, 0.0f, 8.4f), -90.0f, "Adam's neighbour across the corridor (open cell B-2)."));
        _npcMarkers.Add(new DetentionNpcMarker("npc.prisoner.cell_b4", "prisoner", new Vector3(4.0f, 0.0f, 16.4f), -90.0f, "Open cell B-4."));
    }

    private void DefineViewpoints()
    {
        // Captions correspond to the STORY1 runtime evidence list.
        _viewpoints.Add(new DetentionViewpoint("01_adam_cell_initial", "Adam's initial view from inside cell A-3", SpawnPosition, SpawnYawDegrees, SpawnPitchDegrees, false));
        _viewpoints.Add(new DetentionViewpoint("02_cell_from_corridor", "Cell A-3 seen from the corridor", new Vector3(1.6f, 0.0f, 13.6f), -90.0f, -10.0f, false));
        _viewpoints.Add(new DetentionViewpoint("03_cell_block", "Cell Block A looking south toward the security gate", new Vector3(0.0f, 0.0f, 23.0f), 180.0f, -4.0f, false));
        _viewpoints.Add(new DetentionViewpoint("04_common_recreation", "Common and recreation area", new Vector3(-1.0f, 0.0f, 25.2f), 20.0f, -8.0f, false));
        _viewpoints.Add(new DetentionViewpoint("05_mess_hall", "Mess hall and serving line", new Vector3(11.2f, 0.0f, 25.2f), 55.0f, -8.0f, false));
        _viewpoints.Add(new DetentionViewpoint("06_maintenance", "Maintenance and utilities (restricted)", new Vector3(-11.0f, 0.0f, 36.7f), -110.0f, -6.0f, true));
        _viewpoints.Add(new DetentionViewpoint("07_security_checkpoint", "Security checkpoint (restricted)", new Vector3(0.6f, 0.0f, -0.6f), 172.0f, -8.0f, true));
        _viewpoints.Add(new DetentionViewpoint("08_hangar", "Hangar 2 and the reserved escape craft pad (restricted)", new Vector3(0.0f, 0.0f, -23.0f), 180.0f, -6.0f, true));
    }

    // ---------------------------- procedural textures ----------------------------

    private static Texture2D CreateHazardTexture(GraphicsDevice device)
    {
        const int size = 64;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = ((x + y) / 16) % 2 == 0 ? new Color(230, 180, 30) : new Color(28, 28, 30);
        Texture2D texture = new(device, size, size);
        texture.SetData(pixels);
        return texture;
    }

    private static Texture2D CreateGrateTexture(GraphicsDevice device)
    {
        const int size = 64;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool bar = x % 16 < 3 || y % 16 < 3;
                pixels[y * size + x] = bar ? new Color(120, 122, 126) : new Color(38, 40, 44);
            }
        Texture2D texture = new(device, size, size);
        texture.SetData(pixels);
        return texture;
    }

    // ---------------------------- placeholder body ----------------------------

    /// <summary>
    /// Role placeholder bodies: the same box mannequin as Adam's placeholder,
    /// recoloured per role, with a few role cues (guard cap and belt, armour
    /// plates and visor, officer's white cap, technician's tool belt, medic's
    /// white coat with a red cross, prisoner jumpsuits in two shades). These
    /// are development stand-ins until genuine character models exist.
    /// </summary>
    private void BuildCharacterPlaceholders()
    {
        _characterPlaceholders.Clear();
        Color skinA = new(200, 160, 130);
        Color skinB = new(150, 108, 80);
        Color boots = new(36, 36, 40);
        foreach (string look in CharacterPlaceholderLooks)
        {
            List<VertexPositionColor> v = new();
            List<short> i = new();
            (Color suit, Color trousers, Color skin) = look switch
            {
                "guard" => (new Color(38, 62, 112), new Color(28, 40, 70), skinA),
                "armored" => (new Color(70, 78, 92), new Color(52, 58, 70), skinA),
                "officer" => (new Color(24, 34, 66), new Color(24, 34, 66), skinB),
                "maintenance" => (new Color(196, 160, 52), new Color(110, 96, 60), skinB),
                "medical" => (new Color(225, 230, 235), new Color(120, 150, 170), skinA),
                "prisoner-b" => (new Color(200, 82, 30), new Color(200, 82, 30), skinB),
                _ => (new Color(225, 110, 35), new Color(225, 110, 35), skinA),
            };
            float bulk = look == "armored" ? 1.18f : 1.0f;
            AddColorBox(v, i, new Vector3(-0.11f * bulk, 0.45f, 0), new Vector3(0.16f * bulk, 0.9f, 0.18f * bulk), trousers);
            AddColorBox(v, i, new Vector3(0.11f * bulk, 0.45f, 0), new Vector3(0.16f * bulk, 0.9f, 0.18f * bulk), trousers);
            AddColorBox(v, i, new Vector3(-0.11f * bulk, 0.05f, 0.04f), new Vector3(0.17f * bulk, 0.1f, 0.28f), boots);
            AddColorBox(v, i, new Vector3(0.11f * bulk, 0.05f, 0.04f), new Vector3(0.17f * bulk, 0.1f, 0.28f), boots);
            AddColorBox(v, i, new Vector3(0, 1.2f, 0), new Vector3(0.46f * bulk, 0.62f, 0.24f * bulk), suit);
            AddColorBox(v, i, new Vector3(-0.3f * bulk, 1.15f, 0), new Vector3(0.12f * bulk, 0.6f, 0.13f * bulk), suit);
            AddColorBox(v, i, new Vector3(0.3f * bulk, 1.15f, 0), new Vector3(0.12f * bulk, 0.6f, 0.13f * bulk), suit);
            AddColorBox(v, i, new Vector3(-0.3f * bulk, 0.8f, 0), new Vector3(0.1f, 0.1f, 0.11f), skin);
            AddColorBox(v, i, new Vector3(0.3f * bulk, 0.8f, 0), new Vector3(0.1f, 0.1f, 0.11f), skin);
            AddColorBox(v, i, new Vector3(0, 1.64f, 0.01f), new Vector3(0.22f, 0.26f, 0.24f), skin);
            AddColorBox(v, i, new Vector3(0, 1.66f, 0.13f), new Vector3(0.14f, 0.05f, 0.02f), boots); // facing cue (eyes)
            switch (look)
            {
                case "guard":
                    AddColorBox(v, i, new Vector3(0, 1.79f, 0.02f), new Vector3(0.25f, 0.07f, 0.28f), new Color(20, 30, 56));      // cap
                    AddColorBox(v, i, new Vector3(0, 1.76f, 0.17f), new Vector3(0.22f, 0.02f, 0.08f), new Color(20, 30, 56));      // peak
                    AddColorBox(v, i, new Vector3(0, 0.93f, 0), new Vector3(0.48f, 0.07f, 0.26f), new Color(20, 20, 22));          // duty belt
                    AddColorBox(v, i, new Vector3(0.2f, 1.36f, 0.125f), new Vector3(0.08f, 0.06f, 0.01f), new Color(220, 190, 80)); // badge
                    break;
                case "armored":
                    AddColorBox(v, i, new Vector3(0, 1.24f, 0.03f), new Vector3(0.58f, 0.5f, 0.32f), new Color(44, 50, 60));       // chest plate
                    AddColorBox(v, i, new Vector3(0, 1.68f, 0.0f), new Vector3(0.28f, 0.32f, 0.3f), new Color(44, 50, 60));        // helmet
                    AddColorBox(v, i, new Vector3(0, 1.66f, 0.155f), new Vector3(0.22f, 0.08f, 0.02f), new Color(90, 170, 220));   // visor
                    AddColorBox(v, i, new Vector3(-0.37f, 1.42f, 0), new Vector3(0.16f, 0.12f, 0.22f), new Color(44, 50, 60));     // pauldrons
                    AddColorBox(v, i, new Vector3(0.37f, 1.42f, 0), new Vector3(0.16f, 0.12f, 0.22f), new Color(44, 50, 60));
                    break;
                case "officer":
                    AddColorBox(v, i, new Vector3(0, 1.8f, 0.02f), new Vector3(0.27f, 0.08f, 0.29f), new Color(235, 235, 240));    // white cap
                    AddColorBox(v, i, new Vector3(0, 1.77f, 0.18f), new Vector3(0.22f, 0.02f, 0.08f), new Color(15, 15, 18));
                    AddColorBox(v, i, new Vector3(-0.3f, 1.43f, 0), new Vector3(0.13f, 0.03f, 0.14f), new Color(220, 190, 80));    // epaulettes
                    AddColorBox(v, i, new Vector3(0.3f, 1.43f, 0), new Vector3(0.13f, 0.03f, 0.14f), new Color(220, 190, 80));
                    break;
                case "maintenance":
                    AddColorBox(v, i, new Vector3(0, 0.95f, 0), new Vector3(0.5f, 0.09f, 0.27f), new Color(70, 50, 30));           // tool belt
                    AddColorBox(v, i, new Vector3(0.2f, 0.85f, 0.1f), new Vector3(0.08f, 0.14f, 0.08f), new Color(160, 40, 30));
                    AddColorBox(v, i, new Vector3(0, 1.77f, 0.01f), new Vector3(0.24f, 0.06f, 0.26f), new Color(230, 200, 40));    // hard hat
                    break;
                case "medical":
                    AddColorBox(v, i, new Vector3(0, 0.95f, 0), new Vector3(0.48f, 0.28f, 0.26f), new Color(225, 230, 235));       // coat skirt
                    AddColorBox(v, i, new Vector3(0, 1.3f, 0.125f), new Vector3(0.12f, 0.035f, 0.01f), new Color(200, 30, 30));    // red cross
                    AddColorBox(v, i, new Vector3(0, 1.3f, 0.125f), new Vector3(0.035f, 0.12f, 0.01f), new Color(200, 30, 30));
                    break;
                default: // prisoners: stencilled number patch on the chest
                    AddColorBox(v, i, new Vector3(-0.12f, 1.33f, 0.125f), new Vector3(0.14f, 0.08f, 0.01f), new Color(235, 235, 235));
                    break;
            }
            _characterPlaceholders[look] = (v.ToArray(), i.ToArray());
        }
    }

    private void BuildPlaceholderBody()
    {
        List<VertexPositionColor> vertices = new();
        List<short> indices = new();
        Color suit = new(225, 110, 35);   // prisoner jumpsuit orange
        Color skin = new(200, 160, 130);
        Color boots = new(40, 40, 44);
        AddColorBox(vertices, indices, new Vector3(-0.11f, 0.45f, 0), new Vector3(0.16f, 0.9f, 0.18f), suit);   // legs
        AddColorBox(vertices, indices, new Vector3(0.11f, 0.45f, 0), new Vector3(0.16f, 0.9f, 0.18f), suit);
        AddColorBox(vertices, indices, new Vector3(-0.11f, 0.05f, 0.04f), new Vector3(0.17f, 0.1f, 0.28f), boots);
        AddColorBox(vertices, indices, new Vector3(0.11f, 0.05f, 0.04f), new Vector3(0.17f, 0.1f, 0.28f), boots);
        AddColorBox(vertices, indices, new Vector3(0, 1.2f, 0), new Vector3(0.46f, 0.62f, 0.24f), suit);       // torso
        AddColorBox(vertices, indices, new Vector3(-0.3f, 1.15f, 0), new Vector3(0.12f, 0.6f, 0.13f), suit);   // arms
        AddColorBox(vertices, indices, new Vector3(0.3f, 1.15f, 0), new Vector3(0.12f, 0.6f, 0.13f), suit);
        AddColorBox(vertices, indices, new Vector3(0, 1.64f, 0.01f), new Vector3(0.22f, 0.26f, 0.24f), skin);  // head
        AddColorBox(vertices, indices, new Vector3(0, 1.66f, 0.13f), new Vector3(0.14f, 0.05f, 0.02f), boots); // facing cue
        _placeholderVertices = vertices.ToArray();
        _placeholderIndices = indices.ToArray();
    }

    private static void AddColorBox(List<VertexPositionColor> vertices, List<short> indices, Vector3 center, Vector3 size, Color color)
    {
        Vector3 h = size * 0.5f;
        Vector3[] corners =
        {
            center + new Vector3(-h.X, -h.Y, -h.Z), center + new Vector3(h.X, -h.Y, -h.Z),
            center + new Vector3(h.X, h.Y, -h.Z), center + new Vector3(-h.X, h.Y, -h.Z),
            center + new Vector3(-h.X, -h.Y, h.Z), center + new Vector3(h.X, -h.Y, h.Z),
            center + new Vector3(h.X, h.Y, h.Z), center + new Vector3(-h.X, h.Y, h.Z),
        };
        int[][] faces =
        {
            new[] { 0, 1, 2, 3 }, new[] { 5, 4, 7, 6 }, new[] { 4, 0, 3, 7 },
            new[] { 1, 5, 6, 2 }, new[] { 3, 2, 6, 7 }, new[] { 4, 5, 1, 0 },
        };
        float[] shade = { 0.8f, 1.0f, 0.7f, 0.9f, 1.1f, 0.5f };
        for (int f = 0; f < faces.Length; f++)
        {
            int start = vertices.Count;
            Color c = new(color.ToVector3() * shade[f]);
            foreach (int corner in faces[f]) vertices.Add(new VertexPositionColor(corners[corner], c));
            indices.Add((short)start); indices.Add((short)(start + 1)); indices.Add((short)(start + 2));
            indices.Add((short)start); indices.Add((short)(start + 2)); indices.Add((short)(start + 3));
        }
    }
}
