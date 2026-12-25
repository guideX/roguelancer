#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Roguelancer;

/// <summary>
/// One on-foot NPC: stable identity, role, faction, transform and its own
/// presentation state. It contains no input, camera or controller code.
///
/// Genuine presentation reuses the station character stack unchanged: a
/// shared immutable <see cref="CharacterAsset"/> plus a per-instance
/// <see cref="CharacterAnimationController"/> and <see cref="CharacterRenderer"/>
/// (the same pairing <see cref="StationNpc"/> and <see cref="PlayerCharacter"/>
/// use). Placeholder presentation is a labelled development stand-in with a
/// small procedural idle (breathing and a slow look-around) so instances are
/// visibly independent; it is not a skeleton or animation system.
/// </summary>
public sealed class OnFootCharacter : IDisposable
{
    public const float CollisionRadius = 0.32f;
    public const float Height = 1.8f;

    private readonly CharacterAnimationController? _animation;
    private readonly CharacterRenderer? _renderer;
    private readonly float _idlePhase;
    private float _placeholderTime;
    private float _animationRate = 1.0f;

    /// <param name="standInAsset">
    /// Optional owner-approved temporary stand-in (the shared Prototype Adam
    /// asset) used only when this NPC's own look is not genuine. The NPC keeps
    /// its own id, role, faction and definition; diagnostics report it as a
    /// stand-in, never as its genuine role model. A genuine look always wins.
    /// </param>
    public OnFootCharacter(StoryNpcPlacement placement, StoryCharacterResolution resolution, CharacterAsset? asset, Effect? skinningEffect = null, CharacterAsset? standInAsset = null)
    {
        Placement = placement ?? throw new ArgumentNullException(nameof(placement));
        Resolution = resolution ?? throw new ArgumentNullException(nameof(resolution));
        if (resolution.IsGenuine && asset == null) throw new ArgumentException("A genuine resolution requires its shared asset.", nameof(asset));
        Asset = resolution.IsGenuine ? asset : standInAsset;
        IsStandIn = !resolution.IsGenuine && standInAsset != null;
        _idlePhase = placement.IdleOffsetSeconds;
        Position = placement.Position;
        YawDegrees = placement.YawDegrees;
        if (Asset != null)
        {
            _animation = new CharacterAnimationController(Asset.Model, Asset.Animations);
            _renderer = new CharacterRenderer(Asset);
            _renderer.SetGpuSkinningEffect(skinningEffect);
        }
        Reset();
    }

    public StoryNpcPlacement Placement { get; }
    public StoryCharacterResolution Resolution { get; }
    public CharacterAsset? Asset { get; }
    public string Id => Placement.NpcId;
    public StoryNpcRole Role => Placement.Role;
    public string FactionId => Placement.FactionId;
    public string DefinitionId => Placement.DefinitionId;
    /// <summary>Current position: the placement, unless a patrol (<see cref="StoryGuardPatrol"/>) has moved this character.</summary>
    public Vector3 Position { get; private set; }
    public float YawDegrees { get; private set; }
    /// <summary>No skinned model at all: drawn as the labelled role mannequin.</summary>
    public bool IsPlaceholder => Asset == null;
    /// <summary>Drawn with the temporary stand-in model because the role's own model is missing.</summary>
    public bool IsStandIn { get; }
    /// <summary>Drawn with this role's own genuine model.</summary>
    public bool HasGenuineModel => Asset != null && !IsStandIn;

    /// <summary>Presentation status for diagnostics.</summary>
    public string PresentationLabel => HasGenuineModel
        ? "GENUINE MODEL"
        : IsStandIn
            ? $"STAND-IN: {(Asset!.AssetId == "prototype-adam" ? "Adam" : Asset.AssetId)} model ({Resolution.Definition.DisplayName} missing)"
            : "PLACEHOLDER (genuine model missing)";
    public bool IsGraphicsLoaded { get; private set; }
    /// <summary>Colour multiplied over the model, so two characters wearing the same stand-in can be told apart.</summary>
    public Color Tint { get; set; } = Color.White;
    public CharacterAnimationController? Animation => _animation;
    public CharacterRenderer? Renderer => _renderer;
    public string PlaceholderLook => Resolution.Definition.PlaceholderLook;

    /// <summary>Current animation label for diagnostics.</summary>
    public string AnimationLabel => _animation != null
        ? $"{_animation.State} {_animation.Time:0.00}s"
        : $"placeholder-idle {_placeholderTime:0.00}s";

    /// <summary>Per-instance animation clock (skeletal clip time, or the placeholder idle clock).</summary>
    public float AnimationTime => _animation?.Time ?? _placeholderTime;

    public void Reset()
    {
        _animation?.Reset(_idlePhase);
        _placeholderTime = _idlePhase;
    }

    public void Update(float deltaSeconds)
    {
        if (_animation != null) _animation.Update(deltaSeconds * _animationRate);
        else _placeholderTime += deltaSeconds;
    }

    /// <summary>Sets the transform. The caller owns collision and the scene's character obstacle.</summary>
    internal void MoveTo(Vector3 position, float yawDegrees)
    {
        Position = position;
        YawDegrees = MathHelper.ToDegrees(MathHelper.WrapAngle(MathHelper.ToRadians(yawDegrees)));
    }

    /// <summary>
    /// Selects the walk or idle clip. A look without a walk clip keeps its
    /// idle, and the clip's root travel is already stripped, so the patrol
    /// alone moves the character. <paramref name="playbackRate"/> matches the
    /// authored stride to the patrol speed.
    /// </summary>
    internal void SetWalking(bool walking, float playbackRate = 1.0f)
    {
        bool useWalk = walking && _animation?.HasClip(CharacterAnimationState.WalkForward) == true;
        _animation?.SetState(useWalk ? CharacterAnimationState.WalkForward : CharacterAnimationState.Idle);
        _animationRate = useWalk ? playbackRate : 1.0f;
    }

    /// <summary>
    /// Selects any locomotion clip (STORY5: a fighter also backs away and
    /// sidesteps). A missing clip falls back to walking forward, then to idle.
    /// </summary>
    internal void SetLocomotion(CharacterAnimationState state, float playbackRate = 1.0f)
    {
        if (state == CharacterAnimationState.Idle || _animation?.HasClip(state) != true)
        {
            SetWalking(state != CharacterAnimationState.Idle, playbackRate);
            return;
        }
        _animation.SetState(state);
        _animationRate = playbackRate;
    }

    public void LoadGraphics(GraphicsDevice graphicsDevice)
    {
        if (IsGraphicsLoaded) return;
        _renderer?.LoadGraphics(graphicsDevice);
        if (_renderer != null && _animation != null) _renderer.UpdatePose(_animation.EvaluateLocalPose(stripJumpRootVertical: false));
        IsGraphicsLoaded = true;
    }

    public void UpdatePose()
    {
        if (_renderer != null && _animation != null) _renderer.UpdatePose(_animation.EvaluateLocalPose(stripJumpRootVertical: false));
    }

    /// <summary>World transform. Genuine models apply their asset's render yaw correction.</summary>
    public Matrix WorldMatrix
    {
        get
        {
            float correction = Asset?.ModelConfiguration.RenderYawCorrectionDegrees ?? 0.0f;
            return Matrix.CreateRotationY(MathHelper.ToRadians(YawDegrees + correction)) * Matrix.CreateTranslation(Position);
        }
    }

    /// <summary>
    /// Placeholder world transform with the procedural idle applied: a 1 %
    /// breathing scale and, for watchful roles, a slow head-and-shoulders
    /// look-around of a few degrees. Feet stay on the floor (scale is about
    /// the origin at floor level).
    /// </summary>
    public Matrix PlaceholderWorldMatrix
    {
        get
        {
            float t = _placeholderTime;
            float breathe = 1.0f + 0.012f * MathF.Sin(t * 2.1f);
            float lookAmplitude = Role is StoryNpcRole.SecurityGuard or StoryNpcRole.ArmoredResponse ? 14.0f : 5.0f;
            float look = lookAmplitude * MathF.Sin(t * 0.37f) * MathF.Max(0.0f, MathF.Sin(t * 0.11f + 0.6f));
            return Matrix.CreateScale(1.0f, breathe, 1.0f)
                * Matrix.CreateRotationY(MathHelper.ToRadians(YawDegrees + look))
                * Matrix.CreateTranslation(Position);
        }
    }

    public void Dispose()
    {
        _renderer?.Dispose();
        IsGraphicsLoaded = false;
    }
}
