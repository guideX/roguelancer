using System;
using System.Collections.Generic;
using System.Numerics;

namespace Roguelancer;

public enum CharacterAnimationState
{
    Idle,
    WalkForward,
    WalkBackward,
    RunForward,
    StrafeLeft,
    StrafeRight,
    Jump,
}

/// <summary>Per-character state machine; no animation state is global.</summary>
public sealed class CharacterAnimationController
{
    private readonly CharacterGltfAsset _asset;
    private readonly IReadOnlyDictionary<CharacterAnimationState, CharacterGltfAnimationClip?> _clips;
    private readonly int _rootNodeIndex;
    private readonly Matrix4x4[] _pose;
    private readonly Matrix4x4[] _sampledPose;
    private readonly Matrix4x4[] _blendFrom;
    private const float DefaultBlendSeconds = 0.10f;
    private bool _blendActive;
    private float _blendRemaining;
    private float _blendSeconds = DefaultBlendSeconds;
    private float _actionElapsed;
    private float _actionLead;
    private float _actionFollow;

    public CharacterAnimationController(CharacterGltfAsset asset, IReadOnlyDictionary<CharacterAnimationState, CharacterGltfAnimationClip?> clips)
    {
        _asset = asset;
        _clips = clips;
        _rootNodeIndex = asset.FindRootLikeNode();
        _pose = new Matrix4x4[asset.Nodes.Count];
        _sampledPose = new Matrix4x4[asset.Nodes.Count];
        _blendFrom = new Matrix4x4[asset.Nodes.Count];
        Reset();
    }

    public CharacterAnimationState State { get; private set; } = CharacterAnimationState.Idle;
    public float Time { get; private set; }
    public CharacterGltfAnimationClip? ActiveClip => GetClip(State == CharacterAnimationState.Idle
        ? (_clips.ContainsKey(CharacterAnimationState.Idle) ? CharacterAnimationState.Idle : CharacterAnimationState.WalkForward)
        : State);
    public bool IsOneShot => State == CharacterAnimationState.Jump;
    public bool IsFinished => IsOneShot && (ActiveClip is null || Time >= ActiveClip.Duration - 0.0001f);
    public bool HasClip(CharacterAnimationState state) => GetClip(state) is not null;
    public string ActiveClipName => State.ToString();

    /// <summary>
    /// STORY5: an action (a strike, a block, a fall) played over the ordinary
    /// locomotion state, or null. The state keeps running underneath, so
    /// stopping the action returns to whatever the character is doing.
    /// </summary>
    public CharacterActionClip Action { get; private set; }
    /// <summary>Position inside the action's source clip, in seconds.</summary>
    public float ActionClipTime => Action?.ClipTimeAt(_actionElapsed, _actionLead, _actionFollow) ?? 0.0f;
    public bool IsActionFinished => Action is not null && Action.Mode == CharacterActionMode.Once && _actionElapsed >= _actionLead + _actionFollow;

    /// <summary>
    /// Starts (or restarts) an action. <paramref name="leadSeconds"/> is how
    /// long it takes to reach the action's mark (the moment a strike lands) and
    /// <paramref name="followSeconds"/> how long the rest takes, so gameplay
    /// timing decides and the clip follows it. A finished action holds its last pose.
    /// </summary>
    public void PlayAction(CharacterActionClip action, float leadSeconds, float followSeconds = 0.0f, float blendSeconds = DefaultBlendSeconds)
    {
        Action = action ?? throw new ArgumentNullException(nameof(action));
        _actionElapsed = 0.0f;
        _actionLead = MathF.Max(0.0f, leadSeconds);
        _actionFollow = MathF.Max(0.0f, followSeconds);
        BeginBlend(blendSeconds);
    }

    public void StopAction(float blendSeconds = 0.15f)
    {
        if (Action is null) return;
        Action = null;
        BeginBlend(blendSeconds);
    }

    private void BeginBlend(float seconds)
    {
        Array.Copy(_pose, _blendFrom, _pose.Length);
        _blendSeconds = MathF.Max(seconds, 0.001f);
        _blendRemaining = _blendSeconds;
        _blendActive = true;
    }

    public void SetState(CharacterAnimationState next)
    {
        if (next == State) return;
        State = next;
        Time = 0.0f;
        if (Action is null) BeginBlend(DefaultBlendSeconds); // under an action the state change is not visible yet
    }

    public void Reset(float startTime = 0.0f)
    {
        State = CharacterAnimationState.Idle;
        Action = null;
        CharacterGltfAnimationClip? clip = ActiveClip;
        Time = clip is null || clip.Duration <= 0.0f ? 0.0f : MathF.Abs(startTime) % clip.Duration;
        for (int i = 0; i < _pose.Length; i++) _pose[i] = _asset.Nodes[i].LocalMatrix;
        _blendActive = false;
        _blendRemaining = 0.0f;
    }

    public void Update(float deltaSeconds)
    {
        if (Action is not null) _actionElapsed += deltaSeconds;
        CharacterGltfAnimationClip? clip = ActiveClip;
        if (clip is null)
        {
            Time = 0.0f;
            _blendRemaining = MathF.Max(_blendRemaining - deltaSeconds, 0.0f);
            return;
        }

        if (IsOneShot) Time = MathF.Min(Time + deltaSeconds, clip.Duration);
        else Time = (Time + deltaSeconds) % clip.Duration;
        _blendRemaining = MathF.Max(_blendRemaining - deltaSeconds, 0.0f);
    }

    public Matrix4x4[] EvaluateLocalPose(bool stripJumpRootVertical)
    {
        CharacterGltfAnimationClip? clip = Action?.Clip ?? ActiveClip;
        float time = Action is null ? Time : ActionClipTime;
        bool stripVertical = Action is null && stripJumpRootVertical && State == CharacterAnimationState.Jump;
        for (int i = 0; i < _sampledPose.Length; i++)
            _sampledPose[i] = clip?.SampleLocal(_asset.Nodes[i], i, time, _rootNodeIndex, stripVertical) ?? _asset.Nodes[i].LocalMatrix;

        if (_blendActive && _blendRemaining > 0.0f)
        {
            float amount = 1.0f - _blendRemaining / _blendSeconds;
            for (int i = 0; i < _pose.Length; i++) _pose[i] = Matrix4x4.Lerp(_blendFrom[i], _sampledPose[i], amount);
        }
        else
        {
            Array.Copy(_sampledPose, _pose, _sampledPose.Length);
            _blendActive = false;
        }

        return _pose;
    }

    public static bool IsStanding(CharacterAnimationState state) => state != CharacterAnimationState.Jump;

    private CharacterGltfAnimationClip? GetClip(CharacterAnimationState state)
    {
        return _clips.TryGetValue(state, out CharacterGltfAnimationClip? clip) ? clip : null;
    }
}
