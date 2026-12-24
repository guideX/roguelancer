#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>One end of a patrol: where the guard stops, which way he looks, and for how long.</summary>
public sealed record StoryPatrolPost(string Id, Vector3 Position, float FacingYawDegrees, float PauseSeconds);

/// <summary>A fixed back-and-forth patrol between two posts on one straight, clear line.</summary>
public sealed record StoryPatrolRoute(string NpcId, float MetresPerSecond, StoryPatrolPost First, StoryPatrolPost Second);

/// <summary>
/// STORY3 patrol routes for LNDF-04. Deliberately two hand-placed lines, not a
/// scheduler: Sergeant Reyes walks Cell Block A and one background guard walks
/// the mess hall's west aisle. Neither line crosses a door.
/// </summary>
public static class StoryGuardPatrolPlan
{
    public const string ArchPostId = "post.cellblock.north_arch";
    public const string GatePostId = "post.cellblock.gate_end";
    public const string MessGuardNpcId = "npc.guard.mess";

    /// <summary>
    /// How long Reyes looks into the common area with his back to the block.
    /// This is the detail Adam learns, so the dialogue says the same number.
    /// </summary>
    public const float ArchPauseSeconds = 8.0f;

    public static IReadOnlyList<StoryPatrolRoute> Routes { get; } = new[]
    {
        new StoryPatrolRoute(StoryOpeningIds.BlockGuardNpcId, 1.5f,
            new StoryPatrolPost(ArchPostId, new Vector3(1.1f, 0.0f, 22.4f), 0.0f, ArchPauseSeconds),
            new StoryPatrolPost(GatePostId, new Vector3(1.1f, 0.0f, 3.6f), 180.0f, 3.0f)),
        new StoryPatrolRoute(MessGuardNpcId, 1.3f,
            new StoryPatrolPost("post.mess.north", new Vector3(12.0f, 0.0f, 38.0f), 150.0f, 7.0f),
            new StoryPatrolPost("post.mess.south", new Vector3(11.2f, 0.0f, 27.0f), 60.0f, 5.0f)),
    };
}

public enum StoryPatrolState
{
    Walking,
    AtPost,
    /// <summary>Something (usually Adam) is in the way: stand still, then turn back.</summary>
    GivingWay,
    Talking,
}

/// <summary>
/// Moves one existing <see cref="OnFootCharacter"/> along its route. The guard
/// never moves into Adam, another character or solid geometry: he stops short,
/// and if the way stays blocked he turns back toward his other post, so he can
/// neither pin the player nor get stuck pushing against him.
/// </summary>
public sealed class StoryGuardPatrol
{
    /// <summary>Extra gap kept to Adam beyond the two collision radii.</summary>
    public const float PlayerMargin = 0.10f;
    public const float GiveWaySeconds = 1.5f;
    public const float TurnDegreesPerSecond = 240.0f;
    /// <summary>Foot speed authored into the SWAT walk clip; playback is scaled to the patrol speed so the feet do not slide.</summary>
    public const float WalkClipMetresPerSecond = 1.8f;

    private readonly OnFootCharacter _guard;
    private readonly DetentionFacilityScene _scene;
    private StoryPatrolPost _target;
    private float _timer;
    private float _talkRemaining;
    private Vector3 _talkPoint;
    private StoryPatrolState _state = StoryPatrolState.Walking;

    public StoryGuardPatrol(StoryPatrolRoute route, OnFootCharacter guard, DetentionFacilityScene scene)
    {
        Route = route ?? throw new ArgumentNullException(nameof(route));
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        _scene = scene ?? throw new ArgumentNullException(nameof(scene));
        _target = route.First;
    }

    public StoryPatrolRoute Route { get; }
    public string NpcId => Route.NpcId;
    public StoryPatrolState State => _talkRemaining > 0.0f ? StoryPatrolState.Talking : _state;
    /// <summary>The post the guard is standing at, or null while he is between posts.</summary>
    public string? CurrentPostId { get; private set; }
    public string TargetPostId => _target.Id;

    /// <summary>Stops the guard for a short conversation, facing the speaker. The rest of his round is only delayed.</summary>
    public void HoldForTalk(Vector3 speaker, float seconds)
    {
        _talkPoint = speaker;
        _talkRemaining = MathF.Max(_talkRemaining, seconds);
    }

    public void Update(float deltaSeconds, Vector3? playerPosition)
    {
        float dt = Math.Clamp(deltaSeconds, 0.0f, 0.1f);
        if (dt <= 0.0f) return;

        if (_talkRemaining > 0.0f)
        {
            _talkRemaining = MathF.Max(0.0f, _talkRemaining - dt);
            TurnToward(YawTo(_talkPoint), dt);
            _guard.SetWalking(false);
            return;
        }

        switch (_state)
        {
            case StoryPatrolState.AtPost:
                _guard.SetWalking(false);
                TurnToward(_target.FacingYawDegrees, dt);
                _timer -= dt;
                if (_timer <= 0.0f)
                {
                    CurrentPostId = null;
                    TurnBack();
                }
                break;

            case StoryPatrolState.GivingWay:
                _guard.SetWalking(false);
                _timer += dt;
                if (!IsBlocked(NextStep(dt), playerPosition)) _state = StoryPatrolState.Walking;
                else if (_timer >= GiveWaySeconds) TurnBack();
                break;

            default:
                Walk(dt, playerPosition);
                break;
        }
    }

    private void Walk(float dt, Vector3? playerPosition)
    {
        Vector3 next = NextStep(dt);
        if (IsBlocked(next, playerPosition))
        {
            _state = StoryPatrolState.GivingWay;
            _timer = 0.0f;
            _guard.SetWalking(false);
            return;
        }
        if (!TurnToward(YawTo(_target.Position), dt))
        {
            _guard.SetWalking(false); // turn on the spot first
            return;
        }
        _guard.SetWalking(true, Route.MetresPerSecond / WalkClipMetresPerSecond);
        _guard.MoveTo(next, _guard.YawDegrees);
        _scene.MoveCharacterObstacle(NpcId, next);
        if (Vector3.DistanceSquared(next, _target.Position) > 0.000001f) return;
        CurrentPostId = _target.Id;
        _state = StoryPatrolState.AtPost;
        _timer = _target.PauseSeconds;
        _guard.SetWalking(false);
    }

    private void TurnBack()
    {
        _target = ReferenceEquals(_target, Route.First) ? Route.Second : Route.First;
        _state = StoryPatrolState.Walking;
        _timer = 0.0f;
    }

    private Vector3 NextStep(float dt)
    {
        Vector3 offset = _target.Position - _guard.Position;
        float distance = offset.Length();
        float step = Route.MetresPerSecond * dt;
        return distance <= step ? _target.Position : _guard.Position + offset / distance * step;
    }

    private bool IsBlocked(Vector3 next, Vector3? playerPosition)
    {
        if (_scene.Geometry.OverlapsSolid(next, OnFootCharacter.CollisionRadius, OnFootCharacter.Height, out _)) return true;
        if (playerPosition is Vector3 player && ClosesInside(player, OnFootCharacter.CollisionRadius + CapsuleControllerMath.Radius + PlayerMargin, next)) return true;
        foreach (CharacterObstacle other in _scene.CharacterObstacles)
            if (other.Id != NpcId && ClosesInside(other.Position, OnFootCharacter.CollisionRadius + other.Radius, next)) return true;
        return false;
    }

    /// <summary>True when the step ends inside <paramref name="reach"/> and gets closer; stepping away is always allowed.</summary>
    private bool ClosesInside(Vector3 other, float reach, Vector3 next)
    {
        Vector2 o = new(other.X, other.Z);
        float after = Vector2.Distance(new Vector2(next.X, next.Z), o);
        return after < reach && after < Vector2.Distance(new Vector2(_guard.Position.X, _guard.Position.Z), o);
    }

    private float YawTo(Vector3 point)
    {
        Vector3 o = point - _guard.Position;
        return o.X * o.X + o.Z * o.Z < 0.0001f ? _guard.YawDegrees : MathHelper.ToDegrees(MathF.Atan2(o.X, o.Z));
    }

    /// <summary>Turns at a bounded rate; true once the guard faces (nearly) the requested way.</summary>
    private bool TurnToward(float yawDegrees, float dt)
    {
        float difference = MathHelper.ToDegrees(MathHelper.WrapAngle(MathHelper.ToRadians(yawDegrees - _guard.YawDegrees)));
        float turn = Math.Clamp(difference, -TurnDegreesPerSecond * dt, TurnDegreesPerSecond * dt);
        if (turn != 0.0f) _guard.MoveTo(_guard.Position, _guard.YawDegrees + turn);
        return MathF.Abs(difference - turn) < 1.0f;
    }
}
