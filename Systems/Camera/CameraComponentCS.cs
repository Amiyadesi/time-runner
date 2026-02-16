using Godot;
using System;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 摄像机组件 C# 版 - 跟随、震动、前瞻、区域锁定
/// 高性能实现，适用于对帧率敏感的场景
/// </summary>
public partial class CameraComponentCS : Camera2D
{
    [Signal] public delegate void ShakeStartedEventHandler();
    [Signal] public delegate void ShakeFinishedEventHandler();

    #region Exports

    [ExportGroup("跟随")]
    [Export] public Node2D Target { get; set; }
    [Export] public float FollowSpeed { get; set; } = 8f;
    [Export] public Vector2 FollowOffset { get; set; }
    [Export] public Vector2 DeadZone { get; set; } = new(16f, 8f);

    [ExportGroup("前瞻")]
    [Export] public bool LookaheadEnabled { get; set; } = true;
    [Export] public float LookaheadDistance { get; set; } = 64f;
    [Export] public float LookaheadSpeed { get; set; } = 4f;

    [ExportGroup("震动")]
    [Export] public float DefaultShakeDuration { get; set; } = 0.2f;
    [Export] public float DefaultShakeStrength { get; set; } = 8f;
    [Export] public bool ShakeImmuneToTimescale { get; set; } = true;

    [ExportGroup("区域限制")]
    [Export] public bool UseLimits { get; set; }
    [Export] public Rect2 LimitRect { get; set; } = new(-10000, -10000, 20000, 20000);

    #endregion

    #region State

    private float _shakeTimer;
    private float _shakeStrength;
    private float _shakeDecay;
    private Vector2 _currentLookahead;
    private Vector2 _targetLookahead;
    private bool _isFollowing = true;
    private bool _isFrozen;

    #endregion

    public override void _Ready()
    {
        if (UseLimits) ApplyLimits();
        MakeCurrent();
    }

    public override void _Process(double delta)
    {
        if (_isFrozen) return;
        if (Target == null || !IsInstanceValid(Target)) return;

        float dt = GetRealDelta((float)delta);
        UpdateFollow(dt);
        UpdateLookahead(dt);
        UpdateShake(dt);
    }

    #region Follow

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void UpdateFollow(float delta)
    {
        if (!_isFollowing) return;

        Vector2 targetPos = Target.GlobalPosition + FollowOffset;
        Vector2 diff = targetPos - GlobalPosition;

        if (MathF.Abs(diff.X) < DeadZone.X) targetPos.X = GlobalPosition.X;
        if (MathF.Abs(diff.Y) < DeadZone.Y) targetPos.Y = GlobalPosition.Y;

        Vector2 finalPos = targetPos + _currentLookahead;
        float t = 1f - MathF.Exp(-FollowSpeed * delta);
        GlobalPosition = GlobalPosition.Lerp(finalPos, t);
    }

    public void SetTarget(Node2D newTarget) => Target = newTarget;
    public void PauseFollowing() => _isFollowing = false;
    public void ResumeFollowing() => _isFollowing = true;

    public void SnapToTarget()
    {
        if (Target != null && IsInstanceValid(Target))
            GlobalPosition = Target.GlobalPosition + FollowOffset;
    }

    #endregion

    #region Lookahead

    private void UpdateLookahead(float delta)
    {
        if (!LookaheadEnabled) return;

        if (Target is CharacterBody2D cb)
        {
            _targetLookahead.X = MathF.Abs(cb.Velocity.X) > 10f
                ? MathF.Sign(cb.Velocity.X) * LookaheadDistance
                : 0f;
        }

        float t = 1f - MathF.Exp(-LookaheadSpeed * delta);
        _currentLookahead = _currentLookahead.Lerp(_targetLookahead, t);
    }

    #endregion

    #region Shake

    public void Shake(float strength = -1f, float duration = -1f)
    {
        _shakeStrength = strength > 0 ? strength : DefaultShakeStrength;
        _shakeTimer = duration > 0 ? duration : DefaultShakeDuration;
        _shakeDecay = _shakeStrength / _shakeTimer;
        EmitSignal(SignalName.ShakeStarted);
    }

    public void StopShake()
    {
        _shakeTimer = 0f;
        _shakeStrength = 0f;
        Offset = Vector2.Zero;
    }

    private void UpdateShake(float delta)
    {
        if (_shakeTimer <= 0f) return;

        _shakeTimer -= delta;
        _shakeStrength -= _shakeDecay * delta;

        if (_shakeTimer <= 0f || _shakeStrength <= 0f)
        {
            _shakeTimer = 0f;
            _shakeStrength = 0f;
            Offset = Vector2.Zero;
            EmitSignal(SignalName.ShakeFinished);
            return;
        }

        Offset = new Vector2(
            (float)GD.RandRange(-_shakeStrength, _shakeStrength),
            (float)GD.RandRange(-_shakeStrength, _shakeStrength)
        );
    }

    #endregion

    #region Limits

    private void ApplyLimits()
    {
        LimitLeft = (int)LimitRect.Position.X;
        LimitTop = (int)LimitRect.Position.Y;
        LimitRight = (int)(LimitRect.Position.X + LimitRect.Size.X);
        LimitBottom = (int)(LimitRect.Position.Y + LimitRect.Size.Y);
    }

    public void SetCameraLimits(Rect2 rect)
    {
        LimitRect = rect;
        UseLimits = true;
        ApplyLimits();
    }

    #endregion

    #region Freeze

    public void FreezeCamera() => _isFrozen = true;
    public void UnfreezeCamera() => _isFrozen = false;

    #endregion

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float GetRealDelta(float delta)
    {
        if (!ShakeImmuneToTimescale) return delta;
        float ts = (float)Engine.TimeScale;
        return ts > 0f ? delta / ts : delta;
    }
}
