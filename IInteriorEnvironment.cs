#nullable enable
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>
/// The physical contract the on-foot controller (<see cref="PlayerCharacter"/>)
/// and the over-shoulder/first-person <see cref="CharacterCamera"/> need from an
/// interior. <see cref="StationTestScene"/> (docked station bay) and
/// <see cref="DetentionFacilityScene"/> (STORY1 Liberty Navy detention facility)
/// both implement it, so there is exactly one character controller and one
/// camera for every walkable interior.
/// </summary>
public interface IInteriorEnvironment
{
    /// <summary>Spawn point used by <see cref="PlayerCharacter.ResetToSpawn"/>.</summary>
    Vector3 SpawnPosition { get; }

    /// <summary>Spawn yaw; positive yaw turns from +Z toward +X.</summary>
    float SpawnYawDegrees { get; }

    /// <summary>Resolves horizontal capsule movement against solid colliders.</summary>
    Vector3 ResolveMovement(Vector3 current, Vector3 desired, float capsuleHeight, bool grounded, Vector3 groundNormal, out Vector3 wallNormal);

    /// <summary>Returns the walkable support under a position.</summary>
    StationGroundHit GetGround(Vector3 position);

    /// <summary>True when a position has left the playable volume (the controller respawns).</summary>
    bool IsOutOfBounds(Vector3 position);

    /// <summary>Sweeps the camera from its pivot toward a desired position, stopping before obstructions.</summary>
    StationCameraCollision ResolveCameraPosition(Vector3 pivot, Vector3 desired, float cameraRadius = 0.30f, float safetyOffset = 0.12f, float minimumDistance = 0.58f);
}
