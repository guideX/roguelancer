#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Roguelancer;

/// <summary>
/// One strike. Times are in seconds, <paramref name="Reach"/> is measured
/// between the two bodies' centres, and <paramref name="HalfAngleDegrees"/> is
/// how far to either side of the attacker's facing it still connects. A
/// <paramref name="Steady"/> strike is not interrupted by a light hit: it has to
/// be blocked, avoided or met with enough force to stagger.
/// </summary>
public sealed record MeleeAttack(
    string Id,
    string Name,
    MeleeAnimation Animation,
    float Windup,
    float Active,
    float Recovery,
    float Reach,
    float HalfAngleDegrees,
    float Damage,
    float Poise,
    float Push,
    bool BreaksGuard = false,
    bool Steady = false)
{
    public float Total => Windup + Active + Recovery;
}

/// <summary>The unarmed moves every on-foot character can use.</summary>
public static class MeleeMoves
{
    // Quick versions answer a key press; heavy versions are slow enough to read and answer.
    public static readonly MeleeAttack Jab = new("melee.jab", "Jab", MeleeAnimation.Jab, 0.20f, 0.10f, 0.24f, 1.25f, 40.0f, 7.0f, 18.0f, 0.12f);
    public static readonly MeleeAttack Cross = new("melee.cross", "Cross", MeleeAnimation.Cross, 0.26f, 0.10f, 0.34f, 1.25f, 40.0f, 10.0f, 26.0f, 0.20f);
    public static readonly MeleeAttack Kick = new("melee.kick", "Kick", MeleeAnimation.Kick, 0.46f, 0.12f, 0.50f, 1.55f, 32.0f, 13.0f, 34.0f, 0.55f, BreaksGuard: true);
    public static readonly MeleeAttack SlowJab = Jab with { Id = "melee.jab.slow", Windup = 0.42f, Recovery = 0.45f, Damage = 8.0f };
    public static readonly MeleeAttack Hook = new("melee.hook", "Hook", MeleeAnimation.Hook, 0.80f, 0.12f, 0.70f, 1.30f, 45.0f, 17.0f, 46.0f, 0.45f, Steady: true);
    public static readonly MeleeAttack SlowKick = Kick with { Id = "melee.kick.slow", Windup = 0.70f, Recovery = 0.75f, Steady = true };
}

public sealed record MeleeProfile(
    float MaxHealth = 100.0f,
    float MaxPoise = 60.0f,
    float PoisePerSecond = 9.0f,
    float BlockedDamageScale = 0.15f,
    float BlockHalfAngleDegrees = 75.0f,
    float HitSeconds = 0.34f,
    float StaggerSeconds = 1.10f,
    float FallSeconds = 0.95f,
    float DownSeconds = 0.80f,
    float GetUpSeconds = 1.30f,
    float GraceSeconds = 0.50f);

public enum MeleeState
{
    Ready,
    Blocking,
    Windup,
    Active,
    Recovery,
    /// <summary>A short flinch that interrupts whatever the fighter was doing.</summary>
    Hit,
    /// <summary>Off balance: a kick now puts the fighter on the floor.</summary>
    Staggered,
    /// <summary>On the floor, but will get up.</summary>
    KnockedDown,
    GettingUp,
    /// <summary>Beaten. Stays down until <see cref="MeleeFighter.Revive"/>; never dead.</summary>
    Incapacitated,
}

public enum MeleeEventKind { AttackStarted, Hit, Blocked, GuardBroken, Staggered, KnockedDown, Incapacitated, Recovered }

public readonly record struct MeleeEvent(MeleeEventKind Kind, string FighterId, string? ByFighterId = null, string? AttackId = null, float Damage = 0.0f);

/// <summary>
/// The combat state of one on-foot character. It knows nothing about input,
/// models, places or story: the owner sets position and facing, asks for
/// attacks and reads the state back.
/// </summary>
public sealed class MeleeFighter
{
    /// <summary>A press slightly too early is kept this long and used as soon as it can be.</summary>
    public const float BufferSeconds = 0.30f;

    private readonly HashSet<string> _struck = new(StringComparer.Ordinal);
    private bool _guardHeld;
    private MeleeAttack? _buffered;
    private float _bufferRemaining;
    private float _grace;
    private Vector3 _push;

    public MeleeFighter(string id, MeleeProfile? profile = null)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Profile = profile ?? new MeleeProfile();
        Health = Profile.MaxHealth;
    }

    public string Id { get; }
    public MeleeProfile Profile { get; }
    public Vector3 Position { get; set; }
    public float YawDegrees { get; set; }
    public float Health { get; private set; }
    /// <summary>Balance lost to recent hits; reaching the maximum staggers.</summary>
    public float PoiseLost { get; private set; }
    public MeleeState State { get; private set; } = MeleeState.Ready;
    public float StateTime { get; private set; }
    /// <summary>Changes on every state entry, so presentation can tell two flinches apart.</summary>
    public int StateSerial { get; private set; }
    public MeleeAttack? Attack { get; private set; }

    public bool IsAttacking => State is MeleeState.Windup or MeleeState.Active or MeleeState.Recovery;
    public bool CanAct => State is MeleeState.Ready or MeleeState.Blocking;
    public bool IsDown => State is MeleeState.KnockedDown or MeleeState.GettingUp or MeleeState.Incapacitated;
    /// <summary>Nobody is hit on the floor, while getting up, or in the moment after.</summary>
    public bool CanBeHit => !IsDown && _grace <= 0.0f;
    /// <summary>Share of normal speed the fighter may move at.</summary>
    public float MovementScale => State switch { MeleeState.Ready => 1.0f, MeleeState.Blocking => 0.45f, _ => 0.0f };
    /// <summary>A strike can be aimed while it is wound up, not once it is under way.</summary>
    public bool CanTurn => State is MeleeState.Ready or MeleeState.Blocking or MeleeState.Windup;

    /// <summary>Starts a strike, or remembers it briefly when the fighter is busy. False when it was only remembered or refused.</summary>
    public bool RequestAttack(MeleeAttack attack)
    {
        if (CanAct)
        {
            Begin(attack);
            return true;
        }
        if (IsDown) return false;
        _buffered = attack;
        _bufferRemaining = BufferSeconds;
        return false;
    }

    public void SetGuard(bool held)
    {
        _guardHeld = held;
        if (held && State == MeleeState.Ready) Enter(MeleeState.Blocking);
        else if (!held && State == MeleeState.Blocking) Enter(MeleeState.Ready);
    }

    /// <summary>Full health and on the feet, for a new fight or a scripted recovery.</summary>
    public void Restore()
    {
        Health = Profile.MaxHealth;
        PoiseLost = 0.0f;
        _grace = 0.0f;
        _push = Vector3.Zero;
        _guardHeld = false;
        _buffered = null;
        Attack = null;
        Enter(MeleeState.Ready);
    }

    /// <summary>Lets a beaten fighter get up again with some health.</summary>
    public void Revive(float health)
    {
        if (State != MeleeState.Incapacitated) return;
        Health = MathHelper.Clamp(health, 1.0f, Profile.MaxHealth);
        PoiseLost = 0.0f;
        Enter(MeleeState.GettingUp);
    }

    /// <summary>The part of a blow's push that applies this step. The owner moves the body through its own collision.</summary>
    public Vector3 TakePush(float dt)
    {
        Vector3 step = _push * MathF.Min(1.0f, dt * 12.0f);
        _push -= step;
        return step;
    }

    public static Vector3 ForwardOf(float yawDegrees)
    {
        float r = MathHelper.ToRadians(yawDegrees);
        return new Vector3(MathF.Sin(r), 0.0f, MathF.Cos(r));
    }

    public static float YawTo(Vector3 from, Vector3 to, float fallback)
    {
        float x = to.X - from.X, z = to.Z - from.Z;
        return x * x + z * z < 0.0001f ? fallback : MathHelper.ToDegrees(MathF.Atan2(x, z));
    }

    /// <summary>Degrees between this fighter's facing and a point.</summary>
    public float AngleTo(Vector3 point) =>
        MathF.Abs(MathHelper.ToDegrees(MathHelper.WrapAngle(MathHelper.ToRadians(YawTo(Position, point, YawDegrees) - YawDegrees))));

    public float DistanceTo(MeleeFighter other) =>
        Vector2.Distance(new Vector2(Position.X, Position.Z), new Vector2(other.Position.X, other.Position.Z));

    // ------------------------------------------------------------ driven by MeleeEngagement

    internal void Advance(float dt, List<MeleeEvent> events)
    {
        StateTime += dt;
        _grace = MathF.Max(0.0f, _grace - dt);
        if (State is MeleeState.Ready or MeleeState.Blocking) PoiseLost = MathF.Max(0.0f, PoiseLost - Profile.PoisePerSecond * dt);
        if (_bufferRemaining > 0.0f && (_bufferRemaining -= dt) <= 0.0f) _buffered = null;

        switch (State)
        {
            case MeleeState.Windup when StateTime >= Attack!.Windup: Enter(MeleeState.Active, StateTime - Attack.Windup); break;
            case MeleeState.Active when StateTime >= Attack!.Active: Enter(MeleeState.Recovery, StateTime - Attack.Active); break;
            case MeleeState.Recovery when StateTime >= Attack!.Recovery: BackToReady(); break;
            case MeleeState.Hit when StateTime >= Profile.HitSeconds: BackToReady(); break;
            case MeleeState.Staggered when StateTime >= Profile.StaggerSeconds: BackToReady(); break;
            case MeleeState.KnockedDown when StateTime >= Profile.FallSeconds + Profile.DownSeconds: Enter(MeleeState.GettingUp); break;
            case MeleeState.GettingUp when StateTime >= Profile.GetUpSeconds:
                _grace = Profile.GraceSeconds;
                BackToReady();
                events.Add(new MeleeEvent(MeleeEventKind.Recovered, Id));
                break;
        }
        if (_attackAnnounced || State != MeleeState.Windup) return;
        _attackAnnounced = true;
        events.Add(new MeleeEvent(MeleeEventKind.AttackStarted, Id, AttackId: Attack!.Id));
    }

    private bool _attackAnnounced;

    private void BackToReady()
    {
        Attack = null;
        if (_buffered is { } next)
        {
            _buffered = null;
            Begin(next);
        }
        else Enter(_guardHeld ? MeleeState.Blocking : MeleeState.Ready);
    }

    private void Begin(MeleeAttack attack)
    {
        Attack = attack;
        _struck.Clear();
        _buffered = null;
        _attackAnnounced = false;
        Enter(MeleeState.Windup);
    }

    private void Enter(MeleeState state, float carried = 0.0f)
    {
        State = state;
        StateTime = carried;
        StateSerial++;
        if (!IsAttacking) Attack = null;
    }

    /// <summary>True once per strike and target: the reason one swing can never damage twice.</summary>
    internal bool TryClaimHit(string targetId) => State == MeleeState.Active && _struck.Add(targetId);

    internal void Receive(MeleeFighter attacker, MeleeAttack attack, List<MeleeEvent> events)
    {
        Vector3 away = Position - attacker.Position;
        away.Y = 0.0f;
        away = away.LengthSquared() > 0.0001f ? Vector3.Normalize(away) : ForwardOf(attacker.YawDegrees);
        bool guarded = State == MeleeState.Blocking && AngleTo(attacker.Position) <= Profile.BlockHalfAngleDegrees;

        if (guarded && !attack.BreaksGuard)
        {
            float chip = MathF.Min(attack.Damage * Profile.BlockedDamageScale, MathF.Max(0.0f, Health - 1.0f)); // a held guard never loses the fight by itself
            Health -= chip;
            _push += away * attack.Push * 0.5f;
            events.Add(new MeleeEvent(MeleeEventKind.Blocked, Id, attacker.Id, attack.Id, chip));
            return;
        }

        bool wasStaggered = State == MeleeState.Staggered;
        float damage = MathF.Min(Health, guarded ? attack.Damage * 0.5f : attack.Damage);
        Health -= damage;
        _push += away * attack.Push;
        _buffered = null;
        events.Add(new MeleeEvent(MeleeEventKind.Hit, Id, attacker.Id, attack.Id, damage));
        if (Health <= 0.0f)
        {
            Health = 0.0f;
            Enter(MeleeState.Incapacitated);
            events.Add(new MeleeEvent(MeleeEventKind.Incapacitated, Id, attacker.Id, attack.Id));
            return;
        }
        PoiseLost += attack.Poise;
        if (wasStaggered && attack.BreaksGuard)
        {
            PoiseLost = 0.0f;
            Enter(MeleeState.KnockedDown);
            events.Add(new MeleeEvent(MeleeEventKind.KnockedDown, Id, attacker.Id, attack.Id));
        }
        else if (guarded || PoiseLost >= Profile.MaxPoise)
        {
            PoiseLost = 0.0f;
            Enter(MeleeState.Staggered);
            events.Add(new MeleeEvent(guarded ? MeleeEventKind.GuardBroken : MeleeEventKind.Staggered, Id, attacker.Id, attack.Id));
        }
        else if (!wasStaggered && !(Attack is { Steady: true } && State is MeleeState.Windup or MeleeState.Active)) Enter(MeleeState.Hit); // a punch does not end a stagger early
    }
}

/// <summary>
/// Resolves strikes between a small set of fighters. Only fighters added here
/// can be hit, so bystanders are never part of a fight by accident.
/// </summary>
public sealed class MeleeEngagement
{
    private const float MaxStep = 1.0f / 60.0f;
    private readonly List<MeleeFighter> _fighters = new();
    private readonly List<MeleeEvent> _events = new();
    private readonly Func<Vector3, Vector3, bool>? _isClear;

    /// <param name="isClear">Line of sight between two chest-high points; stops blows through walls and bars.</param>
    public MeleeEngagement(IEnumerable<MeleeFighter> fighters, Func<Vector3, Vector3, bool>? isClear = null)
    {
        _fighters.AddRange(fighters);
        if (_fighters.Select(f => f.Id).Distinct(StringComparer.Ordinal).Count() != _fighters.Count) throw new ArgumentException("Fighter ids must be unique.", nameof(fighters));
        _isClear = isClear;
    }

    public IReadOnlyList<MeleeFighter> Fighters => _fighters;

    /// <summary>Advances every fighter and returns what happened. Long frames are split so an active window is never skipped.</summary>
    public IReadOnlyList<MeleeEvent> Update(float deltaSeconds)
    {
        _events.Clear();
        float remaining = Math.Clamp(deltaSeconds, 0.0f, 0.25f);
        while (remaining > 0.00001f)
        {
            float step = MathF.Min(remaining, MaxStep);
            remaining -= step;
            foreach (MeleeFighter fighter in _fighters) fighter.Advance(step, _events);
            // Collect first, apply after: two strikes landing together both count, whoever is listed first.
            List<(MeleeFighter Attacker, MeleeAttack Attack, MeleeFighter Target)>? landed = null;
            foreach (MeleeFighter attacker in _fighters)
            {
                if (attacker.State != MeleeState.Active) continue;
                foreach (MeleeFighter target in _fighters)
                    if (!ReferenceEquals(attacker, target) && Connects(attacker, target) && attacker.TryClaimHit(target.Id))
                        (landed ??= new()).Add((attacker, attacker.Attack!, target));
            }
            if (landed == null) continue;
            foreach (var hit in landed)
                if (hit.Target.CanBeHit) hit.Target.Receive(hit.Attacker, hit.Attack, _events);
        }
        return _events;
    }

    private bool Connects(MeleeFighter attacker, MeleeFighter target)
    {
        if (!target.CanBeHit || attacker.DistanceTo(target) > attacker.Attack!.Reach || MathF.Abs(attacker.Position.Y - target.Position.Y) > 1.0f) return false;
        if (attacker.AngleTo(target.Position) > attacker.Attack.HalfAngleDegrees) return false;
        Vector3 chest = new(0.0f, 1.2f, 0.0f);
        return _isClear?.Invoke(attacker.Position + chest, target.Position + chest) ?? true;
    }
}

/// <summary>What a computer-controlled fighter wants to do this step.</summary>
public readonly record struct MeleeIntent(Vector3 Velocity, float FaceYawDegrees, MeleeAttack? Attack, bool Guard);

public sealed record MeleeBrainProfile(
    float WalkSpeed = 2.1f,
    float PreferredDistance = 1.05f,
    float MinPause = 0.55f,
    float MaxPause = 1.25f,
    float GuardChance = 0.35f,
    float GuardReactionSeconds = 0.14f,
    float GuardHoldSeconds = 0.55f,
    float HookChance = 0.45f,
    float KickChance = 0.15f);

/// <summary>
/// A simple opponent: closes in, pauses, telegraphs a strike, sometimes guards
/// when it sees one coming, and kicks at a player who only blocks. Give it a
/// seeded random source for a repeatable fight.
/// </summary>
public sealed class MeleeBrain
{
    private readonly Random _random;
    private float _pause;
    private float _guardDelay;
    private float _guardRemaining;
    private int _seenAttackSerial = -1;
    private int _side = 1;

    public MeleeBrain(Random random, MeleeBrainProfile? profile = null)
    {
        _random = random ?? throw new ArgumentNullException(nameof(random));
        Profile = profile ?? new MeleeBrainProfile();
        _pause = NextPause();
    }

    public MeleeBrainProfile Profile { get; }

    public MeleeIntent Update(float dt, MeleeFighter self, MeleeFighter target)
    {
        float yaw = MeleeFighter.YawTo(self.Position, target.Position, self.YawDegrees);
        _guardDelay -= dt;
        _guardRemaining -= dt;
        if (target.State == MeleeState.Windup && target.StateSerial != _seenAttackSerial)
        {
            _seenAttackSerial = target.StateSerial;
            if (self.CanAct && Chance(Profile.GuardChance))
            {
                _guardDelay = Profile.GuardReactionSeconds;
                _guardRemaining = Profile.GuardReactionSeconds + Profile.GuardHoldSeconds;
            }
        }
        bool guard = _guardRemaining > 0.0f && _guardDelay <= 0.0f;
        if (!self.CanAct || target.IsDown)
        {
            // Being hit does not buy the player time: the next strike comes as soon as he has his feet again.
            if (self.State is MeleeState.Hit or MeleeState.Staggered && !target.IsDown) _pause = MathF.Max(0.0f, _pause - dt);
            else _pause = MathF.Max(_pause, 0.25f);
            return new MeleeIntent(Vector3.Zero, yaw, null, guard && !target.IsDown);
        }

        float distance = self.DistanceTo(target);
        Vector3 forward = MeleeFighter.ForwardOf(yaw);
        _pause -= dt;
        if (distance > Profile.PreferredDistance + 0.10f) return new MeleeIntent(forward * Profile.WalkSpeed, yaw, null, guard);
        if (guard) return new MeleeIntent(Vector3.Zero, yaw, null, true);
        if (_pause <= 0.0f && target.CanBeHit && self.AngleTo(target.Position) < 20.0f)
        {
            _pause = NextPause();
            _side = -_side;
            double roll = _random.NextDouble();
            float kick = target.State is MeleeState.Blocking or MeleeState.Staggered ? 0.70f : Profile.KickChance;
            return new MeleeIntent(Vector3.Zero, yaw, roll < kick ? MeleeMoves.SlowKick : roll < kick + (1.0f - kick) * Profile.HookChance ? MeleeMoves.Hook : MeleeMoves.SlowJab, false);
        }
        // Waiting: drift to one side instead of standing like a post.
        Vector3 side = new Vector3(forward.Z, 0.0f, -forward.X) * _side * 0.45f;
        return new MeleeIntent(distance < 0.80f ? -forward * 0.8f : side, yaw, null, false);
    }

    private bool Chance(float probability) => _random.NextDouble() < probability;
    private float NextPause() => MathHelper.Lerp(Profile.MinPause, Profile.MaxPause, (float)_random.NextDouble());
}

/// <summary>
/// Shows a fighter's state through a character's animation controller. The
/// clips follow the rule timings, never the other way round. Without combat
/// clips the character keeps its ordinary animation.
/// </summary>
public sealed class MeleeAnimator
{
    private readonly CharacterAnimationController? _controller;
    private readonly IReadOnlyDictionary<MeleeAnimation, CharacterActionClip> _clips;
    private int _serial = -1;
    private MeleeAnimation? _playing;

    public MeleeAnimator(CharacterAnimationController? controller, IReadOnlyDictionary<MeleeAnimation, CharacterActionClip> clips)
    {
        _controller = controller;
        _clips = clips;
    }

    public MeleeAnimation? Playing => _playing;

    public void Update(MeleeFighter fighter, bool moving)
    {
        MeleeProfile p = fighter.Profile;
        bool entered = fighter.StateSerial != _serial;
        _serial = fighter.StateSerial;
        switch (fighter.State)
        {
            case MeleeState.Ready when moving: Stop(); break;
            case MeleeState.Ready: Hold(MeleeAnimation.Stance, 1.0f, 0.20f); break;
            case MeleeState.Blocking: Hold(MeleeAnimation.Block, 0.18f, 0.10f); break;
            case MeleeState.Windup when entered: Start(fighter.Attack!.Animation, fighter.Attack.Windup, fighter.Attack.Active + fighter.Attack.Recovery); break;
            case MeleeState.Hit when entered: Start(MeleeAnimation.Hit, 0.08f, p.HitSeconds, 0.05f); break;
            case MeleeState.Staggered when entered: Start(MeleeAnimation.Stagger, 0.25f, p.StaggerSeconds - 0.25f, 0.06f); break;
            case MeleeState.KnockedDown or MeleeState.Incapacitated when entered: Start(MeleeAnimation.Fall, p.FallSeconds, 0.45f, 0.12f); break;
            case MeleeState.GettingUp when entered: Start(MeleeAnimation.GetUp, p.GetUpSeconds * 0.55f, p.GetUpSeconds * 0.45f, 0.20f); break;
        }
    }

    public void Stop()
    {
        if (_playing == null) return;
        _playing = null;
        _controller?.StopAction();
    }

    private void Hold(MeleeAnimation animation, float lead, float blend)
    {
        if (_playing != animation) Start(animation, lead, 0.0f, blend);
    }

    private void Start(MeleeAnimation animation, float lead, float follow, float blend = 0.08f)
    {
        if (!_clips.TryGetValue(animation, out CharacterActionClip? clip) || _controller == null)
        {
            Stop();
            return;
        }
        _playing = animation;
        _controller.PlayAction(clip, lead, follow, blend);
    }
}
