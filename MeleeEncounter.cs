#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Roguelancer;

/// <summary>The player's combat buttons this frame. Punch and kick are presses, guard is held.</summary>
public readonly record struct MeleeInput(bool Punch, bool Kick, bool Guard);

/// <summary>How a player's movement keys and view direction apply during a fight.</summary>
public static class MeleePlayerControl
{
    /// <summary>Footwork is slower than walking across a room.</summary>
    public const float PaceScale = 0.85f;
    public const float TurnDegreesPerSecond = 900.0f;
    /// <summary>Inside this distance and angle of the view, the player squares up to the opponent on his own.</summary>
    public const float FocusMetres = 3.2f;
    public const float FocusHalfAngleDegrees = 65.0f;

    /// <summary>Punch and kick count once per press, however long the button is held; the guard lasts as long as it is held.</summary>
    public static MeleeInput ReadInput(KeyboardState keyboard, KeyboardState previousKeyboard, MouseState mouse, MouseState previousMouse)
    {
        bool Pressed(Keys key) => keyboard.IsKeyDown(key) && previousKeyboard.IsKeyUp(key);
        return new MeleeInput(
            Punch: Pressed(Keys.J) || (mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released),
            Kick: Pressed(Keys.F) || Pressed(Keys.K),
            Guard: keyboard.IsKeyDown(Keys.L) || mouse.RightButton == ButtonState.Pressed);
    }

    private static readonly Keys[] StepKeys = { Keys.W, Keys.A, Keys.S, Keys.D, Keys.Up, Keys.Down };

    /// <summary>Only steps: no running or jumping, and nothing while the fighter cannot move.</summary>
    public static KeyboardState FilterMovement(KeyboardState keyboard, MeleeFighter fighter) =>
        fighter.MovementScale <= 0.0f ? new KeyboardState() : new KeyboardState(StepKeys.Where(keyboard.IsKeyDown).ToArray());

    /// <summary>The opponent's direction when he is near and roughly in view, otherwise where the camera looks: turning away really turns away.</summary>
    public static float FacingYaw(Vector3 position, float cameraYawDegrees, MeleeFighter opponent)
    {
        float yaw = MeleeFighter.YawTo(position, opponent.Position, cameraYawDegrees);
        float angle = MathF.Abs(MathHelper.ToDegrees(MathHelper.WrapAngle(MathHelper.ToRadians(yaw - cameraYawDegrees))));
        float distance = Vector2.Distance(new Vector2(position.X, position.Z), new Vector2(opponent.Position.X, opponent.Position.Z));
        return distance <= FocusMetres && angle <= FocusHalfAngleDegrees ? yaw : cameraYawDegrees;
    }
}

public enum MeleeEncounterPhase
{
    Idle,
    /// <summary>Both sides raise their hands; nobody can strike yet.</summary>
    SquaringUp,
    Fighting,
    Won,
    Lost,
}

/// <param name="LeashMetres">How far from the opponent's home the player can go before the fight is called off.</param>
public sealed record MeleeEncounterSettings(
    Vector3 Home,
    float HomeYawDegrees,
    float LeashMetres = 9.0f,
    float SquareUpSeconds = 1.3f,
    float OpponentDownSeconds = 2.6f,
    float ReturnSpeed = 1.6f);

/// <summary>
/// One fight between the player and one on-foot character, in any interior.
/// The player's body stays with <see cref="PlayerCharacter"/>; this class owns
/// the opponent's body and the rules. It has no story, save or prison code:
/// callers watch <see cref="Phase"/> and decide what winning or losing means.
/// </summary>
public sealed class MeleeEncounter
{
    /// <summary>Two standing bodies never get closer than this.</summary>
    public const float BodySeparation = CapsuleControllerMath.Radius + OnFootCharacter.CollisionRadius + 0.02f;
    private const float ComboSeconds = 0.45f;

    private readonly OnFootCharacter _body;
    private readonly IInteriorEnvironment _environment;
    private readonly Action<string, Vector3>? _moved;
    private readonly MeleeEngagement _engagement;
    private readonly MeleeBrain _brain;
    private readonly MeleeAnimator? _opponentAnimator;
    private const float AttentionMetres = 3.5f;
    private bool _returning;
    private bool _attending;
    private float _returnTime;
    private float _sinceJab = float.MaxValue;

    /// <param name="isClear">Line of sight, so blows do not pass through walls or bars.</param>
    /// <param name="moved">Told when the opponent moves, to keep the scene's collision footprint with him.</param>
    public MeleeEncounter(
        string playerId,
        OnFootCharacter opponent,
        IInteriorEnvironment environment,
        MeleeEncounterSettings settings,
        MeleeBrain brain,
        Func<Vector3, Vector3, bool>? isClear = null,
        Action<string, Vector3>? moved = null,
        IReadOnlyDictionary<MeleeAnimation, CharacterActionClip>? opponentClips = null,
        MeleeProfile? playerProfile = null,
        MeleeProfile? opponentProfile = null)
    {
        _body = opponent ?? throw new ArgumentNullException(nameof(opponent));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _brain = brain ?? throw new ArgumentNullException(nameof(brain));
        _moved = moved;
        Player = new MeleeFighter(playerId, playerProfile);
        Opponent = new MeleeFighter(opponent.Id, opponentProfile) { Position = opponent.Position, YawDegrees = opponent.YawDegrees };
        _engagement = new MeleeEngagement(new[] { Player, Opponent }, isClear);
        if (opponentClips != null) _opponentAnimator = new MeleeAnimator(opponent.Animation, opponentClips);
    }

    public MeleeEncounterSettings Settings { get; }
    public MeleeFighter Player { get; }
    public MeleeFighter Opponent { get; }
    public MeleeEncounterPhase Phase { get; private set; } = MeleeEncounterPhase.Idle;
    public float PhaseTime { get; private set; }
    /// <summary>Set when the player walked away from a fight that had started.</summary>
    public bool WasCalledOff { get; private set; }
    public bool IsFighting => Phase is MeleeEncounterPhase.SquaringUp or MeleeEncounterPhase.Fighting;
    /// <summary>The opponent is on his feet, at home and free for another conversation or fight.</summary>
    public bool OpponentIsAvailable => Phase == MeleeEncounterPhase.Idle && !_returning && Opponent.State == MeleeState.Ready;
    public MeleeAnimation? OpponentAnimation => _opponentAnimator?.Playing;

    /// <summary>Starts a fight with both sides at full health. Can be repeated any number of times.</summary>
    public bool Begin()
    {
        if (!OpponentIsAvailable) return false;
        Player.Restore();
        Opponent.Restore();
        WasCalledOff = false;
        _sinceJab = float.MaxValue;
        _attending = false;
        Enter(MeleeEncounterPhase.SquaringUp);
        return true;
    }

    /// <summary>The opponent turns to someone who talks to him, until that person walks off.</summary>
    public void TurnToPlayer() => _attending |= OpponentIsAvailable;

    /// <summary>Ends a running fight without a winner; the opponent walks back.</summary>
    public void CallOff()
    {
        if (!IsFighting) return;
        WasCalledOff = true;
        Player.Restore();
        Opponent.Restore();
        Enter(MeleeEncounterPhase.Idle);
        BeginReturn();
    }

    /// <summary>Puts everything back as if no fight had happened (after the player was carried away, or on a new visit).</summary>
    public void Reset()
    {
        Player.Restore();
        Opponent.Restore();
        _returning = false;
        _attending = false;
        _opponentAnimator?.Stop();
        _body.SetWalking(false);
        Place(Settings.Home, Settings.HomeYawDegrees);
        Enter(MeleeEncounterPhase.Idle);
    }

    /// <summary>
    /// One frame. The caller moves the player first and passes the result in;
    /// afterwards it applies <see cref="MeleeFighter.TakePush"/> to the player's body.
    /// </summary>
    public IReadOnlyList<MeleeEvent> Update(float deltaSeconds, Vector3 playerPosition, float playerYawDegrees, MeleeInput input)
    {
        float dt = Math.Clamp(deltaSeconds, 0.0f, 0.1f);
        PhaseTime += dt;
        Player.Position = playerPosition;
        Player.YawDegrees = playerYawDegrees;
        _sinceJab = Player.Attack == MeleeMoves.Jab ? 0.0f : Player.Attack == null ? _sinceJab + dt : float.MaxValue;

        MeleeIntent intent = new(Vector3.Zero, Opponent.YawDegrees, null, false);
        switch (Phase)
        {
            case MeleeEncounterPhase.Idle:
                if (_returning) intent = WalkHome(dt);
                else if (_attending && Flat(Player.Position, Opponent.Position) > AttentionMetres)
                {
                    _attending = false;
                    BeginReturn();
                }
                else if (_attending) intent = intent with { FaceYawDegrees = MeleeFighter.YawTo(Opponent.Position, Player.Position, Opponent.YawDegrees) };
                break;
            case MeleeEncounterPhase.SquaringUp:
                Player.SetGuard(input.Guard);
                intent = intent with { FaceYawDegrees = MeleeFighter.YawTo(Opponent.Position, Player.Position, Opponent.YawDegrees) };
                if (PhaseTime >= Settings.SquareUpSeconds) Enter(MeleeEncounterPhase.Fighting);
                break;
            case MeleeEncounterPhase.Fighting:
                Player.SetGuard(input.Guard);
                if (input.Kick) Player.RequestAttack(MeleeMoves.Kick);
                else if (input.Punch) Punch();
                intent = _brain.Update(dt, Opponent, Player);
                if (intent.Attack is { } attack) Opponent.RequestAttack(attack);
                Opponent.SetGuard(intent.Guard);
                break;
        }

        bool moving = MoveOpponent(intent, dt);
        IReadOnlyList<MeleeEvent> events = _engagement.Update(dt);

        if (Phase == MeleeEncounterPhase.Fighting)
        {
            // Both can fall to strikes that land together; the player losing decides it.
            if (Player.State == MeleeState.Incapacitated)
            {
                LowerGuards();
                Enter(MeleeEncounterPhase.Lost);
            }
            else if (Opponent.State == MeleeState.Incapacitated)
            {
                LowerGuards();
                Enter(MeleeEncounterPhase.Won);
            }
            else if (Flat(Player.Position, Settings.Home) > Settings.LeashMetres) CallOff();
        }
        else if (Phase == MeleeEncounterPhase.SquaringUp && Flat(Player.Position, Settings.Home) > Settings.LeashMetres) CallOff();
        else if (Phase == MeleeEncounterPhase.Won)
        {
            if (Opponent.State == MeleeState.Incapacitated && PhaseTime >= Settings.OpponentDownSeconds) Opponent.Revive(Opponent.Profile.MaxHealth * 0.3f);
            else if (Opponent.State == MeleeState.Ready)
            {
                Enter(MeleeEncounterPhase.Idle);
                BeginReturn();
            }
        }

        bool engaged = Phase != MeleeEncounterPhase.Idle;
        if (engaged) _opponentAnimator?.Update(Opponent, moving);
        else _opponentAnimator?.Stop();
        return events;
    }

    /// <summary>A guard still held by a fallen fighter would come back up with him, long after the fight.</summary>
    private void LowerGuards()
    {
        Player.SetGuard(false);
        Opponent.SetGuard(false);
    }

    private void Punch()
    {
        // Jab, then cross while the combination lasts. Decided by the punch actually thrown, not by how often the button was pressed.
        Player.RequestAttack(_sinceJab < ComboSeconds ? MeleeMoves.Cross : MeleeMoves.Jab);
    }

    private bool MoveOpponent(MeleeIntent intent, float dt)
    {
        bool isDriven = Phase != MeleeEncounterPhase.Idle || _returning || _attending;
        if (!isDriven) return false;
        float yaw = _body.YawDegrees;
        if (Opponent.CanTurn)
        {
            float rate = Opponent.State == MeleeState.Windup ? 110.0f : 320.0f; // a strike can be sidestepped
            float difference = MathHelper.ToDegrees(MathHelper.WrapAngle(MathHelper.ToRadians(intent.FaceYawDegrees - yaw)));
            yaw += Math.Clamp(difference, -rate * dt, rate * dt);
        }
        Vector3 start = _body.Position;
        Vector3 wish = intent.Velocity * Opponent.MovementScale * dt;
        Vector3 position = Step(start, wish);
        _moved?.Invoke(_body.Id, position); // his own footprint must not hold him back in the second step
        position = Step(position, Opponent.TakePush(dt));
        Place(position, yaw);

        bool moving = wish.LengthSquared() > 0.0000001f && Flat(start, position) > 0.0005f;
        if (moving)
        {
            Vector3 direction = Vector3.Normalize(wish), forward = MeleeFighter.ForwardOf(yaw);
            float ahead = Vector3.Dot(direction, forward), left = Vector3.Dot(direction, new Vector3(forward.Z, 0.0f, -forward.X));
            CharacterAnimationState state = ahead > 0.6f ? CharacterAnimationState.WalkForward
                : ahead < -0.6f ? CharacterAnimationState.WalkBackward
                : left > 0.0f ? CharacterAnimationState.StrafeLeft : CharacterAnimationState.StrafeRight;
            _body.SetLocomotion(state, MathHelper.Clamp(Flat(start, position) / dt / 1.6f, 0.4f, 1.4f));
        }
        else _body.SetWalking(false);
        return moving;
    }

    /// <summary>Same collision as the player's capsule, plus the player's own body, which the scene does not list as an obstacle.</summary>
    private Vector3 Step(Vector3 from, Vector3 displacement)
    {
        displacement.Y = 0.0f;
        if (displacement.LengthSquared() < 0.0000001f) return from;
        Vector3 to = _environment.ResolveMovement(from, from + displacement, OnFootCharacter.Height, true, Vector3.Up, out _);
        float before = Flat(from, Player.Position), after = Flat(to, Player.Position);
        return after < BodySeparation && after < before ? from : to;
    }

    private void Place(Vector3 position, float yaw)
    {
        _body.MoveTo(position, yaw);
        _moved?.Invoke(_body.Id, position);
        Opponent.Position = position;
        Opponent.YawDegrees = _body.YawDegrees;
    }

    private void BeginReturn()
    {
        _returning = true;
        _returnTime = 0.0f;
    }

    private MeleeIntent WalkHome(float dt)
    {
        _returnTime += dt;
        float distance = Flat(Opponent.Position, Settings.Home);
        if (distance > 0.08f && _returnTime < 12.0f)
        {
            Vector3 to = Settings.Home - Opponent.Position;
            to.Y = 0.0f;
            return new MeleeIntent(to / distance * MathF.Min(Settings.ReturnSpeed, distance / MathF.Max(dt, 0.001f)), MeleeFighter.YawTo(Opponent.Position, Settings.Home, Opponent.YawDegrees), null, false);
        }
        // Home, or something is in the way: he stays where he got to and can still be talked to.
        float difference = MathHelper.ToDegrees(MathHelper.WrapAngle(MathHelper.ToRadians(Settings.HomeYawDegrees - Opponent.YawDegrees)));
        if (MathF.Abs(difference) < 2.0f) _returning = false;
        return new MeleeIntent(Vector3.Zero, Settings.HomeYawDegrees, null, false);
    }

    private void Enter(MeleeEncounterPhase phase)
    {
        Phase = phase;
        PhaseTime = 0.0f;
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}

public enum DefeatRecoveryPhase { Inactive, Down, FadingOut, Dark, FadingIn }

/// <summary>
/// What happens after a non-lethal defeat: the player lies where he fell, the
/// view goes dark, he is moved somewhere safe, and the view returns. It does
/// not know why he lost or where he goes, so a failed escape can use it too.
/// </summary>
public sealed class DefeatRecovery
{
    public const float DownSeconds = 2.4f;
    public const float FadeOutSeconds = 0.9f;
    public const float DarkSeconds = 2.2f;
    public const float FadeInSeconds = 1.1f;

    private Action? _relocate;

    public DefeatRecoveryPhase Phase { get; private set; }
    public float PhaseTime { get; private set; }
    public bool IsActive => Phase != DefeatRecoveryPhase.Inactive;
    /// <summary>Shown while the view is dark.</summary>
    public string DarkText { get; private set; } = string.Empty;

    /// <summary>0 is a clear view, 1 is black.</summary>
    public float Darkness => Phase switch
    {
        DefeatRecoveryPhase.FadingOut => PhaseTime / FadeOutSeconds,
        DefeatRecoveryPhase.Dark => 1.0f,
        DefeatRecoveryPhase.FadingIn => 1.0f - PhaseTime / FadeInSeconds,
        _ => 0.0f,
    };

    /// <param name="relocate">Moves and restores the player. Called exactly once, while the view is black.</param>
    public bool Begin(Action relocate, string darkText = "")
    {
        if (IsActive) return false;
        _relocate = relocate ?? throw new ArgumentNullException(nameof(relocate));
        DarkText = darkText;
        Enter(DefeatRecoveryPhase.Down);
        return true;
    }

    /// <summary>True on the frame the player is back in control.</summary>
    public bool Update(float deltaSeconds)
    {
        if (!IsActive) return false;
        PhaseTime += Math.Clamp(deltaSeconds, 0.0f, 0.1f);
        switch (Phase)
        {
            case DefeatRecoveryPhase.Down when PhaseTime >= DownSeconds: Enter(DefeatRecoveryPhase.FadingOut); break;
            case DefeatRecoveryPhase.FadingOut when PhaseTime >= FadeOutSeconds:
                Enter(DefeatRecoveryPhase.Dark);
                Action relocate = _relocate!;
                _relocate = null;
                relocate();
                break;
            case DefeatRecoveryPhase.Dark when PhaseTime >= DarkSeconds: Enter(DefeatRecoveryPhase.FadingIn); break;
            case DefeatRecoveryPhase.FadingIn when PhaseTime >= FadeInSeconds:
                Enter(DefeatRecoveryPhase.Inactive);
                return true;
        }
        return false;
    }

    /// <summary>Drops a running recovery (the player left the place entirely; entering again starts him somewhere safe anyway).</summary>
    public void Cancel()
    {
        _relocate = null;
        Enter(DefeatRecoveryPhase.Inactive);
    }

    private void Enter(DefeatRecoveryPhase phase)
    {
        Phase = phase;
        PhaseTime = 0.0f;
    }
}
