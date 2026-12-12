#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>
/// STORY1 headless coverage for the Liberty Navy detention facility. It uses
/// only production authorities — <see cref="DetentionFacilityScene"/>,
/// <see cref="InteriorGeometry"/> collision, <see cref="StationDoorController"/>,
/// <see cref="StationInteraction"/> and <see cref="StoryLaunchOptions"/> — with
/// no graphics device. Reachability is proven with a flood fill that moves a
/// standing capsule through the same ResolveMovement path the on-foot
/// controller uses, so it checks containment (nothing leaks outside the
/// facility), prisoner confinement (locked doors hold) and full traversability
/// (every room is reachable when the development inspection override opens
/// the restricted doors).
/// </summary>
internal sealed class Story1DetentionSmokeTest
{
    private const string Tag = "[STORY1 DETENTION SMOKE]";
    private const float Step = 0.3f;
    private int _passed;
    private int _failed;

    public (int Passed, int Failed) Run()
    {
        Console.WriteLine($"{Tag} Starting");
        LaunchOptions();
        DetentionFacilityScene scene = new();
        scene.ResetSession();
        scene.Update(10.0f);
        StableIdentifiers(scene);
        Spawn(scene);
        AreaClassification(scene);
        AccessPolicy(scene);
        Confinement(scene);
        GeneralPopulation(scene);
        FullInspection(scene);
        Reset(scene);
        Determinism();
        Console.WriteLine($"{Tag} RESULT: {_passed} passed, {_failed} failed");
        return (_passed, _failed);
    }

    private void Check(string label, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine($"{Tag} {(ok ? "PASS" : "FAIL")} {label}{(string.IsNullOrEmpty(detail) ? string.Empty : $" [{detail}]")}");
    }

    private void LaunchOptions()
    {
        StoryLaunchOptions none = StoryLaunchOptions.Parse(Array.Empty<string>());
        Check("Default startup does not enter Story Mode", !none.EnterDetentionAtStartup && !none.RunTour && !none.DevEntryEnabled && !none.RunStory1Smoke);
        StoryLaunchOptions unrelated = StoryLaunchOptions.Parse(new[] { "--all-smoke", "--perf-station" });
        Check("Unrelated arguments do not enter Story Mode", !unrelated.EnterDetentionAtStartup && !unrelated.DevEntryEnabled);
        StoryLaunchOptions entry = StoryLaunchOptions.Parse(new[] { "--story-detention" });
        Check("--story-detention enters the facility and enables F9 re-entry", entry.EnterDetentionAtStartup && entry.DevEntryEnabled && !entry.RunTour);
        StoryLaunchOptions tour = StoryLaunchOptions.Parse(new[] { "--STORY-DETENTION-TOUR", "--story-screenshot-dir=C:\\shots" });
        Check("--story-detention-tour implies entry and parses the screenshot directory", tour.EnterDetentionAtStartup && tour.RunTour && tour.ScreenshotDirectory == "C:\\shots");
    }

    private void StableIdentifiers(DetentionFacilityScene scene)
    {
        Check("Facility identifier is stable", DetentionFacilityScene.FacilityId == "story1.detention.lndf04");
        Check("Adam's dwelling identifier is stable", DetentionFacilityScene.AdamDwellingId == "story.dwelling.adam.cell_a3");
        Check("Adam's spawn identifier is stable", DetentionFacilityScene.AdamSpawnId == "spawn.adam.cell_a3");
        Check("Area identifiers are unique", scene.Areas.Select(a => a.Id).Distinct().Count() == scene.Areas.Count, $"{scene.Areas.Count} areas");
        Check("NPC marker identifiers are unique", scene.NpcMarkers.Select(m => m.Id).Distinct().Count() == scene.NpcMarkers.Count, $"{scene.NpcMarkers.Count} markers");
        Check("Every declared door exists in collision geometry", scene.Doors.Keys.All(scene.Geometry.HasDoor), string.Join(",", scene.Doors.Keys.Where(k => !scene.Geometry.HasDoor(k))));
        string[] requiredAreas =
        {
            DetentionFacilityScene.AdamCellAreaId, "lndf04.cellblock_a", "lndf04.common", "lndf04.mess_hall",
            "lndf04.maintenance", "lndf04.security_checkpoint", "lndf04.administration", "lndf04.hangar_connector", "lndf04.hangar",
        };
        Check("All required STORY1 areas are defined", requiredAreas.All(id => scene.Areas.Any(a => a.Id == id)));
        string[] roles = { "security-guard", "armored-response", "navy-officer", "maintenance", "prisoner", "medical" };
        Check("Future NPC markers cover every requested personnel role", roles.All(r => scene.NpcMarkers.Any(m => m.Role == r)));
        Check("Eight runtime evidence viewpoints are defined", scene.Viewpoints.Count == 8);
    }

    private void Spawn(DetentionFacilityScene scene)
    {
        Vector3 spawn = scene.SpawnPosition;
        Check("Adam spawns inside cell A-3", scene.AreaAt(spawn)?.Id == DetentionFacilityScene.AdamCellAreaId, scene.AreaAt(spawn)?.Id ?? "none");
        Check("Spawn capsule does not intersect geometry", !scene.Geometry.OverlapsSolid(spawn, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out string hit), hit);
        StationGroundHit ground = scene.GetGround(spawn);
        Check("Spawn has floor support at y=0", ground.Found && MathF.Abs(ground.Point.Y) < 0.001f && ground.Normal == Vector3.Up);
        Check("Spawn faces the cell door (east)", MathF.Abs(scene.SpawnYawDegrees - 90.0f) < 0.01f);
        StationCameraCollision camera = scene.ResolveCameraPosition(spawn + new Vector3(0, 1.62f, 0), spawn + new Vector3(-6.0f, 1.62f, 0));
        Check("Camera sweep through the cell's back wall is clipped", camera.Hit && camera.Position.X > -6.5f, $"{camera.Position.X:0.00} {camera.ObstacleLabel}");
        foreach (DetentionNpcMarker marker in scene.NpcMarkers)
        {
            bool inside = scene.AreaAt(marker.Position) != null;
            bool clear = !scene.Geometry.OverlapsSolid(marker.Position, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out string markerHit);
            Check($"NPC marker {marker.Id} is placed in a walkable spot", inside && clear, inside ? markerHit : "outside every area");
        }
        foreach (DetentionViewpoint viewpoint in scene.Viewpoints)
        {
            bool clear = !scene.Geometry.OverlapsSolid(viewpoint.Position, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out string vpHit);
            Check($"Viewpoint {viewpoint.Id} is inside the facility and clear", scene.AreaAt(viewpoint.Position) != null && clear, vpHit);
        }
    }

    private void AreaClassification(DetentionFacilityScene scene)
    {
        foreach (DetentionArea area in scene.Areas)
        {
            if (area.Id == "lndf04.cellblock_a") continue; // its centre is the corridor, checked below
            Check($"Area centre classifies as {area.Id}", scene.AreaAt(area.Center)?.Id == area.Id, scene.AreaAt(area.Center)?.Id ?? "none");
        }
        Check("Corridor point classifies as Cell Block A", scene.AreaAt(new Vector3(0, 0, 12.0f))?.Id == "lndf04.cellblock_a");
        Check("Outside the hull is out of bounds", scene.IsOutOfBounds(new Vector3(40, 0, 0)) && !scene.GetGround(new Vector3(40, 0, 0)).Found);
    }

    private void AccessPolicy(DetentionFacilityScene scene)
    {
        scene.ResetSession();
        scene.Update(10.0f);
        Check("Adam's cell door starts closed", scene.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Closed);
        string[] restricted =
        {
            DetentionFacilityScene.CellBlockGateId, DetentionFacilityScene.AdminDoorId, DetentionFacilityScene.HangarAccessGateId,
            DetentionFacilityScene.HangarBlastDoorId, DetentionFacilityScene.MaintenanceDoorId, "door.cell_a1", "door.cell_b3",
        };
        foreach (string doorId in restricted)
        {
            bool refused = !scene.TryOperateDoor(doorId, out string message);
            scene.Update(10.0f);
            Check($"{doorId} refuses the prisoner", refused && scene.GetDoorController(doorId).State == StationDoorState.Closed, message);
        }
        Check("Restricted doors are flagged restricted", restricted.All(id => scene.Doors[id].Restricted));
        Check("Adam's cell door is not restricted (general population hours)", !scene.Doors[DetentionFacilityScene.AdamCellDoorId].Restricted);

        List<string> said = new();
        List<StationInteraction> interactions = scene.BuildInteractions(said.Add);
        Check("Every door has an on-foot interaction", scene.Doors.Keys.All(id => interactions.Any(i => i.Id == id)));
        Check("Adam's bunk and locker are interactable", interactions.Any(i => i.Id == "adam.bunk") && interactions.Any(i => i.Id == "adam.locker"));
        StationInteraction? nearest = StationInteractionResolver.FindNearest(interactions, new Vector3(-3.0f, 0, 13.1f), Vector3.UnitX);
        Check("Nearest interaction at the cell bars is Adam's cell door", nearest?.Id == DetentionFacilityScene.AdamCellDoorId, nearest?.Id ?? "none");
        nearest?.Action?.Invoke();
        scene.Update(10.0f);
        Check("Using Adam's cell door opens it", scene.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Open && said.Count == 1, said.FirstOrDefault() ?? string.Empty);
        nearest?.Action?.Invoke();
        scene.Update(10.0f);
        Check("Using it again closes it", scene.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Closed);

        scene.InspectionOverride = true;
        bool opened = scene.TryOperateDoor(DetentionFacilityScene.CellBlockGateId, out string overrideMessage);
        scene.Update(10.0f);
        Check("Dev inspection override opens a restricted door and says so", opened && scene.GetDoorController(DetentionFacilityScene.CellBlockGateId).IsOpen && overrideMessage.Contains("OVERRIDE", StringComparison.Ordinal), overrideMessage);
        scene.ResetSession();
        scene.Update(10.0f);
    }

    private void Confinement(DetentionFacilityScene scene)
    {
        scene.ResetSession();
        scene.Update(10.0f);
        HashSet<string> areas = ReachableAreas(scene, out int cells, out int leaks);
        Check("With his cell door closed Adam is confined to cell A-3", areas.SetEquals(new[] { DetentionFacilityScene.AdamCellAreaId }), $"{string.Join(",", areas)}; {cells} cells");
        Check("No reachable position leaks outside the facility (closed cell)", leaks == 0, $"{leaks} leaks");
    }

    private void GeneralPopulation(DetentionFacilityScene scene)
    {
        scene.ResetSession();
        scene.TryOperateDoor(DetentionFacilityScene.AdamCellDoorId, out _);
        scene.Update(10.0f);
        HashSet<string> areas = ReachableAreas(scene, out int cells, out int leaks);
        string[] expected =
        {
            DetentionFacilityScene.AdamCellAreaId, "lndf04.cellblock_a", "lndf04.common", "lndf04.mess_hall",
            "lndf04.cellblock_a.cell_b2", "lndf04.cellblock_a.cell_b4",
        };
        Check("General population reaches cell, block, common area, mess hall and the two open cells", expected.All(areas.Contains), string.Join(",", areas));
        string[] forbidden =
        {
            "lndf04.maintenance", "lndf04.security_checkpoint", "lndf04.administration", "lndf04.hangar_connector", "lndf04.hangar",
            "lndf04.cellblock_a.cell_a1", "lndf04.cellblock_a.cell_a2", "lndf04.cellblock_a.cell_a4", "lndf04.cellblock_a.cell_a5",
            "lndf04.cellblock_a.cell_b1", "lndf04.cellblock_a.cell_b3", "lndf04.cellblock_a.cell_b5",
        };
        Check("Locked doors keep the prisoner out of restricted areas and locked cells", !forbidden.Any(areas.Contains), string.Join(",", forbidden.Where(areas.Contains)));
        Check("No reachable position leaks outside the facility (general population)", leaks == 0, $"{leaks} leaks; {cells} cells");
    }

    private void FullInspection(DetentionFacilityScene scene)
    {
        scene.ResetSession();
        scene.InspectionOverride = true;
        scene.OpenAllDoorsImmediately();
        HashSet<string> areas = ReachableAreas(scene, out int cells, out int leaks, out HashSet<(int, int)> reachable);
        string[] missing = scene.Areas.Select(a => a.Id).Where(id => !areas.Contains(id)).ToArray();
        Check("With the dev inspection override every area is reachable", missing.Length == 0, missing.Length == 0 ? $"{areas.Count} areas, {cells} cells" : string.Join(",", missing));
        Check("No reachable position leaks outside the facility (all doors open)", leaks == 0, $"{leaks} leaks");
        foreach (DetentionNpcMarker marker in scene.NpcMarkers)
            Check($"NPC marker {marker.Id} is reachable", IsNearReachable(reachable, scene.SpawnPosition, marker.Position, 0.45f));
        List<StationInteraction> interactions = scene.BuildInteractions(_ => { });
        foreach (StationInteraction interaction in interactions)
            Check($"Interaction {interaction.Id} can be reached", IsNearReachable(reachable, scene.SpawnPosition, interaction.Position, interaction.Radius));
        scene.ResetSession();
        scene.Update(10.0f);
    }

    private void Reset(DetentionFacilityScene scene)
    {
        scene.InspectionOverride = true;
        scene.OpenAllDoorsImmediately();
        scene.ResetSession();
        scene.Update(10.0f);
        Check("Reset closes Adam's cell door", scene.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Closed);
        Check("Reset clears the dev inspection override", !scene.InspectionOverride);
        Check("Reset closes restricted doors", scene.Doors.Values.Where(d => d.Restricted).All(d => scene.GetDoorController(d.Id).State == StationDoorState.Closed));
        Check("Reset leaves cells B-2 and B-4 open (inhabited block)", scene.GetDoorController("door.cell_b2").IsOpen && scene.GetDoorController("door.cell_b4").IsOpen);
    }

    private void Determinism()
    {
        DetentionFacilityScene a = new();
        DetentionFacilityScene b = new();
        Check("Repeated construction is deterministic", a.Geometry.SurfaceCount == b.Geometry.SurfaceCount && a.Geometry.ColliderCount == b.Geometry.ColliderCount,
            $"surfaces={a.Geometry.SurfaceCount}, colliders={a.Geometry.ColliderCount}");
        a.Dispose();
        b.Dispose();
    }

    // ---------------------------- flood fill ----------------------------

    private HashSet<string> ReachableAreas(DetentionFacilityScene scene, out int cells, out int leaks)
        => ReachableAreas(scene, out cells, out leaks, out _);

    private HashSet<string> ReachableAreas(DetentionFacilityScene scene, out int cells, out int leaks, out HashSet<(int, int)> visited)
    {
        visited = new HashSet<(int, int)>();
        HashSet<string> areas = new(StringComparer.Ordinal);
        leaks = 0;
        Vector3 origin = scene.SpawnPosition;
        Queue<(int, int)> queue = new();
        queue.Enqueue((0, 0));
        visited.Add((0, 0));
        (int dx, int dz)[] neighbours = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        float height = CapsuleControllerMath.StandingHeight;
        while (queue.Count > 0)
        {
            (int ix, int iz) = queue.Dequeue();
            Vector3 position = origin + new Vector3(ix * Step, 0, iz * Step);
            DetentionArea? area = scene.AreaAt(position);
            if (area == null || scene.IsOutOfBounds(position) || !scene.GetGround(position).Found) leaks++;
            else areas.Add(area.Id);
            if (visited.Count > 200_000) break;
            foreach ((int dx, int dz) in neighbours)
            {
                (int, int) key = (ix + dx, iz + dz);
                if (visited.Contains(key)) continue;
                Vector3 desired = origin + new Vector3(key.Item1 * Step, 0, key.Item2 * Step);
                // Sub-step so the capsule cannot tunnel through thin bars or doors.
                Vector3 current = position;
                bool blocked = false;
                for (int s = 1; s <= 3 && !blocked; s++)
                {
                    Vector3 next = Vector3.Lerp(position, desired, s / 3.0f);
                    Vector3 resolved = scene.ResolveMovement(current, next, height, true, Vector3.Up, out _);
                    if (Vector3.DistanceSquared(resolved, next) > 0.0001f) blocked = true;
                    current = resolved;
                }
                if (blocked) continue;
                visited.Add(key);
                queue.Enqueue(key);
            }
        }
        cells = visited.Count;
        return areas;
    }

    private static bool IsNearReachable(HashSet<(int, int)> reachable, Vector3 origin, Vector3 position, float radius)
    {
        // Grid indices are relative to the spawn origin used by the flood fill.
        int cx = (int)MathF.Round((position.X - origin.X) / Step);
        int cz = (int)MathF.Round((position.Z - origin.Z) / Step);
        int range = (int)MathF.Ceiling(radius / Step) + 1;
        for (int x = cx - range; x <= cx + range; x++)
            for (int z = cz - range; z <= cz + range; z++)
            {
                if (!reachable.Contains((x, z))) continue;
                Vector3 p = origin + new Vector3(x * Step, 0, z * Step);
                if (Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(position.X, position.Z)) <= radius) return true;
            }
        return false;
    }
}
