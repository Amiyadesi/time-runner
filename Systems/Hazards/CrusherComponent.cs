using Godot;
using System;

namespace Components;

/// <summary>
/// 周期性上下移动的压缩板组件
/// 
/// 状态机：Wait -> Crush Down -> Wait -> Rise Up -> Wait
/// 在压缩阶段启用 HitBoxComponent 造成伤害
/// 支持时间缩放（通过 TimeController）
/// 
/// 用法：
///   var crusher = new CrusherComponent
///   {
///       CycleTime = 4.0f,
///       CrushDuration = 1.0f,
///       MoveDistance = 100f,
///       Damage = 20f,
///       StartUp = true
///   };
/// </summary>
[GlobalClass]
public partial class CrusherComponent : AnimatableBody2D
{
    #region Export Properties

    /// <summary>完整周期时间（秒）</summary>
    [Export] public float CycleTime { get; set; } = 4.0f;

    /// <summary>压下持续时间（秒）</summary>
    [Export] public float CrushDuration { get; set; } = 1.0f;

    /// <summary>移动距离（像素）</summary>
    [Export] public float MoveDistance { get; set; } = 100f;

    /// <summary>伤害值</summary>
    [Export] public float Damage { get; set; } = 20f;

    /// <summary>是否从上方开始（true=上方，false=下方）</summary>
    [Export] public bool StartUp { get; set; } = true;

    /// <summary>是否受时间缩放影响</summary>
    [Export] public bool AffectedByTimeScale { get; set; } = true;

    #endregion

    #region Public Properties

    /// <summary>当前是否处于压缩阶段</summary>
    public bool IsCrushing { get; private set; }

    #endregion

    #region Private Fields

    private float _timer;
    private Vector2 _startPosition;
    private Vector2 _targetPosition;
    private HitBoxComponent _hitBox;
    private bool _timeControllerWarningShown;
    private float _waitDuration;

    #endregion

    #region Lifecycle

    public override void _Ready()
    {
        // 计算等待时间（周期时间减去两次移动时间）
        _waitDuration = Mathf.Max(0f, (CycleTime - CrushDuration * 2f) / 2f);

        // 设置起始和目标位置
        _startPosition = Position;
        _targetPosition = StartUp 
            ? _startPosition + new Vector2(0, MoveDistance)
            : _startPosition - new Vector2(0, MoveDistance);

        // 查找 HitBoxComponent
        _hitBox = GetNodeOrNull<HitBoxComponent>("HitBoxComponent");
        if (_hitBox == null)
        {
            GD.PrintErr($"[CrusherComponent] {Name} has no HitBoxComponent child, damage disabled");
        }
        else
        {
            _hitBox.Damage = Damage;
            _hitBox.Enabled = false; // 初始禁用
        }

        // 初始化位置
        Position = _startPosition;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        // 应用时间缩放
        if (AffectedByTimeScale)
        {
            dt = GetEffectiveDelta(dt);
        }

        _timer += dt;
        float cycleProgress = _timer % CycleTime;

        // 状态机：Wait -> Crush Down -> Wait -> Rise Up
        UpdateCrusherState(cycleProgress);
    }

    #endregion

    #region State Machine

    private void UpdateCrusherState(float cycleProgress)
    {
        // Phase 1: Wait at top/start
        if (cycleProgress < _waitDuration)
        {
            IsCrushing = false;
            Position = _startPosition;
            DisableHitBox();
        }
        // Phase 2: Crush down
        else if (cycleProgress < _waitDuration + CrushDuration)
        {
            IsCrushing = true;
            float crushProgress = (cycleProgress - _waitDuration) / CrushDuration;
            float eased = ApplyEaseCurve(crushProgress);
            Position = _startPosition.Lerp(_targetPosition, eased);
            EnableHitBox();
        }
        // Phase 3: Wait at bottom/target
        else if (cycleProgress < _waitDuration * 2f + CrushDuration)
        {
            IsCrushing = false;
            Position = _targetPosition;
            DisableHitBox();
        }
        // Phase 4: Rise up
        else
        {
            IsCrushing = false;
            float riseProgress = (cycleProgress - _waitDuration * 2f - CrushDuration) / CrushDuration;
            float eased = ApplyEaseCurve(riseProgress);
            Position = _targetPosition.Lerp(_startPosition, eased);
            DisableHitBox();
        }
    }

    #endregion

    #region Helper Methods

    /// <summary>应用缓动曲线（ease in-out）</summary>
    private float ApplyEaseCurve(float t)
    {
        // Clamp to [0, 1]
        t = Mathf.Clamp(t, 0f, 1f);

        // Ease in-out quadratic
        return t < 0.5f 
            ? 2f * t * t 
            : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
    }

    /// <summary>获取受时间缩放影响的 delta</summary>
    private float GetEffectiveDelta(float delta)
    {
        var tc = TimeController.Instance;
        if (tc == null)
        {
            if (!_timeControllerWarningShown)
            {
                GD.PushWarning($"[CrusherComponent] {Name}: TimeController not available");
                _timeControllerWarningShown = true;
            }
            return delta;
        }

        return delta * tc.EngineTimeScale;
    }

    private void EnableHitBox()
    {
        if (_hitBox != null && !_hitBox.Enabled)
        {
            _hitBox.Enabled = true;
        }
    }

    private void DisableHitBox()
    {
        if (_hitBox != null && _hitBox.Enabled)
        {
            _hitBox.Enabled = false;
        }
    }

    #endregion

    #region Public API

    /// <summary>开始压缩</summary>
    public void StartCrushing()
    {
        IsCrushing = true;
        EnableHitBox();
    }

    /// <summary>停止压缩</summary>
    public void StopCrushing()
    {
        IsCrushing = false;
        DisableHitBox();
    }

    /// <summary>重置到起始位置</summary>
    public void ResetPosition()
    {
        _timer = 0f;
        Position = _startPosition;
        IsCrushing = false;
        DisableHitBox();
    }

    #endregion

    #region Debug

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["is_crushing"] = IsCrushing,
            ["timer"] = _timer,
            ["cycle_progress"] = _timer % CycleTime,
            ["position"] = Position,
            ["start_position"] = _startPosition,
            ["target_position"] = _targetPosition,
            ["cycle_time"] = CycleTime,
            ["crush_duration"] = CrushDuration,
            ["move_distance"] = MoveDistance,
            ["damage"] = Damage,
            ["affected_by_time_scale"] = AffectedByTimeScale,
        };
    }

    #endregion
}
