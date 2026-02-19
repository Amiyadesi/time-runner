using Godot;
using System;

namespace Components;

/// <summary>
/// 缩放移动刺陷阱组件
/// 
/// 工作流程：
/// 1. 警告阶段：闪烁或颜色变化，给玩家反应时间（0.5-1秒）
/// 2. 缩放阶段：平滑地从最小缩放到最大缩放
/// 3. 保持阶段：在最大缩放保持一段时间
/// 4. 恢复阶段：缩回到最小缩放
/// 5. 可选：沿路径移动
/// 
/// 碰撞形状随缩放同步调整
/// 支持时间缩放（通过 TimeController）
/// 
/// 用法：
///   var scalingSpike = new ScalingSpikeComponent
///   {
///       ScaleMin = 0.5f,
///       ScaleMax = 2.0f,
///       ScaleDuration = 1.0f,
///       WarningTime = 0.8f,
///       Damage = 15f
///   };
/// </summary>
[GlobalClass]
public partial class ScalingSpikeComponent : Node2D
{
    #region Export Properties

    /// <summary>最小缩放值</summary>
    [Export] public float ScaleMin { get; set; } = 0.5f;

    /// <summary>最大缩放值</summary>
    [Export] public float ScaleMax { get; set; } = 2.0f;

    /// <summary>缩放持续时间（秒）</summary>
    [Export] public float ScaleDuration { get; set; } = 1.0f;

    /// <summary>在最大缩放保持的时间（秒）</summary>
    [Export] public float HoldDuration { get; set; } = 0.5f;

    /// <summary>完整周期时间（秒），如果为0则自动计算</summary>
    [Export] public float CycleTime { get; set; } = 0f;

    /// <summary>警告时间（秒），给玩家反应时间</summary>
    [Export] public float WarningTime { get; set; } = 0.8f;

    /// <summary>伤害值</summary>
    [Export] public float Damage { get; set; } = 15f;

    /// <summary>是否受时间缩放影响</summary>
    [Export] public bool AffectedByTimeScale { get; set; } = true;

    /// <summary>是否沿路径移动</summary>
    [Export] public bool EnablePathMovement { get; set; } = false;

    /// <summary>移动路径（Path2D 节点路径）</summary>
    [Export] public NodePath MovePath { get; set; }

    /// <summary>沿路径移动的速度（像素/秒）</summary>
    [Export] public float MoveSpeed { get; set; } = 50f;

    /// <summary>警告颜色</summary>
    [Export] public Color WarningColor { get; set; } = new Color(1f, 0.5f, 0f); // 橙色

    /// <summary>正常颜色</summary>
    [Export] public Color NormalColor { get; set; } = Colors.White;

    #endregion

    #region Public Properties

    /// <summary>当前是否处于警告阶段</summary>
    public bool IsWarning { get; private set; }

    /// <summary>当前是否处于缩放阶段</summary>
    public bool IsScaling { get; private set; }

    /// <summary>当前缩放值</summary>
    public float CurrentScale { get; private set; }

    #endregion

    #region Private Fields

    private float _timer;
    private bool _timeControllerWarningShown;
    private HitBoxComponent _hitBox;
    private Sprite2D _sprite;
    private Path2D _pathNode;
    private PathFollow2D _pathFollow;
    private float _pathProgress;
    private float _calculatedCycleTime;

    private enum ScalingState
    {
        Warning,
        ScalingUp,
        Holding,
        ScalingDown,
        Waiting
    }

    private ScalingState _currentState = ScalingState.Waiting;

    #endregion

    #region Lifecycle

    public override void _Ready()
    {
        // 计算周期时间（如果未设置）
        if (CycleTime <= 0f)
        {
            _calculatedCycleTime = WarningTime + ScaleDuration + HoldDuration + ScaleDuration + 0.5f;
        }
        else
        {
            _calculatedCycleTime = CycleTime;
        }

        // 查找子节点
        _hitBox = GetNodeOrNull<HitBoxComponent>("HitBoxComponent");
        _sprite = GetNodeOrNull<Sprite2D>("Sprite");

        // 配置 HitBox
        if (_hitBox == null)
        {
            GD.PrintErr($"[ScalingSpikeComponent] {Name}: No HitBoxComponent found, damage disabled");
        }
        else
        {
            _hitBox.Damage = Damage;
            _hitBox.Enabled = false; // 初始禁用
        }

        // 配置路径移动
        if (EnablePathMovement && !MovePath.IsEmpty)
        {
            _pathNode = GetNodeOrNull<Path2D>(MovePath);
            if (_pathNode != null)
            {
                // 创建 PathFollow2D 节点
                _pathFollow = new PathFollow2D();
                _pathNode.AddChild(_pathFollow);
                
                // 将自己重新父级到 PathFollow2D
                var parent = GetParent();
                parent.RemoveChild(this);
                _pathFollow.AddChild(this);
                Position = Vector2.Zero;
            }
            else
            {
                GD.PushWarning($"[ScalingSpikeComponent] {Name}: MovePath not found, path movement disabled");
                EnablePathMovement = false;
            }
        }

        // 验证配置
        if (WarningTime < 0.3f)
        {
            GD.PushWarning($"[ScalingSpikeComponent] {Name}: WarningTime ({WarningTime}s) is too short, recommend at least 0.5s");
        }

        if (ScaleMin >= ScaleMax)
        {
            GD.PrintErr($"[ScalingSpikeComponent] {Name}: ScaleMin ({ScaleMin}) must be < ScaleMax ({ScaleMax})");
            ScaleMin = 0.5f;
            ScaleMax = 2.0f;
        }

        // 初始化缩放
        CurrentScale = ScaleMin;
        UpdateScale(CurrentScale);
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

        // 更新缩放周期
        UpdateScalingCycle();

        // 更新路径移动
        if (EnablePathMovement && _pathFollow != null)
        {
            UpdatePathMovement(dt);
        }
    }

    #endregion

    #region Scaling Cycle

    private void UpdateScalingCycle()
    {
        float cycleProgress = _timer % _calculatedCycleTime;
        float currentTime = 0f;

        // State 1: Warning
        if (cycleProgress < WarningTime)
        {
            if (_currentState != ScalingState.Warning)
            {
                EnterWarningState();
            }
            UpdateWarningVisual(cycleProgress / WarningTime);
            return;
        }
        currentTime += WarningTime;

        // State 2: Scaling Up
        if (cycleProgress < currentTime + ScaleDuration)
        {
            if (_currentState != ScalingState.ScalingUp)
            {
                EnterScalingUpState();
            }
            float progress = (cycleProgress - currentTime) / ScaleDuration;
            UpdateScalingUp(progress);
            return;
        }
        currentTime += ScaleDuration;

        // State 3: Holding
        if (cycleProgress < currentTime + HoldDuration)
        {
            if (_currentState != ScalingState.Holding)
            {
                EnterHoldingState();
            }
            return;
        }
        currentTime += HoldDuration;

        // State 4: Scaling Down
        if (cycleProgress < currentTime + ScaleDuration)
        {
            if (_currentState != ScalingState.ScalingDown)
            {
                EnterScalingDownState();
            }
            float progress = (cycleProgress - currentTime) / ScaleDuration;
            UpdateScalingDown(progress);
            return;
        }

        // State 5: Waiting
        if (_currentState != ScalingState.Waiting)
        {
            EnterWaitingState();
        }
    }

    #endregion

    #region State Transitions

    private void EnterWarningState()
    {
        _currentState = ScalingState.Warning;
        IsWarning = true;
        IsScaling = false;
        
        // 禁用伤害
        if (_hitBox != null)
        {
            _hitBox.Enabled = false;
        }
    }

    private void EnterScalingUpState()
    {
        _currentState = ScalingState.ScalingUp;
        IsWarning = false;
        IsScaling = true;
        
        // 恢复正常颜色
        if (_sprite != null)
        {
            _sprite.Modulate = NormalColor;
        }
        
        // 启用伤害
        if (_hitBox != null)
        {
            _hitBox.Enabled = true;
        }
    }

    private void EnterHoldingState()
    {
        _currentState = ScalingState.Holding;
        IsScaling = false;
        
        // 保持最大缩放
        CurrentScale = ScaleMax;
        UpdateScale(CurrentScale);
        
        // 保持伤害启用
        if (_hitBox != null)
        {
            _hitBox.Enabled = true;
        }
    }

    private void EnterScalingDownState()
    {
        _currentState = ScalingState.ScalingDown;
        IsScaling = true;
        
        // 保持伤害启用
        if (_hitBox != null)
        {
            _hitBox.Enabled = true;
        }
    }

    private void EnterWaitingState()
    {
        _currentState = ScalingState.Waiting;
        IsWarning = false;
        IsScaling = false;
        
        // 恢复最小缩放
        CurrentScale = ScaleMin;
        UpdateScale(CurrentScale);
        
        // 禁用伤害
        if (_hitBox != null)
        {
            _hitBox.Enabled = false;
        }
        
        // 恢复正常颜色
        if (_sprite != null)
        {
            _sprite.Modulate = NormalColor;
        }
    }

    #endregion

    #region Update Methods

    private void UpdateWarningVisual(float progress)
    {
        if (_sprite == null) return;

        // 闪烁效果：使用正弦波
        float flashFrequency = 5f; // 每秒闪烁5次
        float alpha = 0.5f + 0.5f * Mathf.Sin(progress * flashFrequency * Mathf.Tau);
        
        // 颜色插值
        Color warningMod = WarningColor;
        warningMod.A = alpha;
        _sprite.Modulate = warningMod;
    }

    private void UpdateScalingUp(float progress)
    {
        // 应用缓动曲线
        float eased = ApplyEaseCurve(progress);
        CurrentScale = Mathf.Lerp(ScaleMin, ScaleMax, eased);
        UpdateScale(CurrentScale);
    }

    private void UpdateScalingDown(float progress)
    {
        // 应用缓动曲线
        float eased = ApplyEaseCurve(progress);
        CurrentScale = Mathf.Lerp(ScaleMax, ScaleMin, eased);
        UpdateScale(CurrentScale);
    }

    private void UpdateScale(float scale)
    {
        // 更新视觉缩放
        if (_sprite != null)
        {
            _sprite.Scale = new Vector2(scale, scale);
        }

        // 更新碰撞形状缩放
        if (_hitBox != null)
        {
            _hitBox.Scale = new Vector2(scale, scale);
        }
    }

    private void UpdatePathMovement(float dt)
    {
        if (_pathFollow == null || _pathNode == null) return;

        // 更新路径进度
        _pathProgress += MoveSpeed * dt;
        
        // 获取路径长度
        float pathLength = _pathNode.Curve?.GetBakedLength() ?? 0f;
        if (pathLength > 0f)
        {
            // 循环路径
            _pathProgress = _pathProgress % pathLength;
            _pathFollow.Progress = _pathProgress;
        }
    }

    #endregion

    #region Helper Methods

    /// <summary>应用缓动曲线（ease in-out）</summary>
    private float ApplyEaseCurve(float t)
    {
        // Clamp to [0, 1]
        t = Mathf.Clamp(t, 0f, 1f);

        // Ease in-out cubic for smoother scaling
        return t < 0.5f 
            ? 4f * t * t * t 
            : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }

    /// <summary>获取受时间缩放影响的 delta</summary>
    private float GetEffectiveDelta(float delta)
    {
        var tc = TimeController.Instance;
        if (tc == null)
        {
            if (!_timeControllerWarningShown)
            {
                GD.PushWarning($"[ScalingSpikeComponent] {Name}: TimeController not available");
                _timeControllerWarningShown = true;
            }
            return delta;
        }

        return delta * tc.EngineTimeScale;
    }

    #endregion

    #region Public API

    /// <summary>重置到初始状态</summary>
    public void Reset()
    {
        _timer = 0f;
        _pathProgress = 0f;
        EnterWaitingState();
    }

    /// <summary>立即触发缩放（跳过警告）</summary>
    public void ForceScale()
    {
        _timer = WarningTime;
        EnterScalingUpState();
    }

    #endregion

    #region Debug

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["is_warning"] = IsWarning,
            ["is_scaling"] = IsScaling,
            ["current_scale"] = CurrentScale,
            ["current_state"] = _currentState.ToString(),
            ["timer"] = _timer,
            ["cycle_progress"] = _timer % _calculatedCycleTime,
            ["cycle_time"] = _calculatedCycleTime,
            ["scale_min"] = ScaleMin,
            ["scale_max"] = ScaleMax,
            ["scale_duration"] = ScaleDuration,
            ["hold_duration"] = HoldDuration,
            ["warning_time"] = WarningTime,
            ["damage"] = Damage,
            ["affected_by_time_scale"] = AffectedByTimeScale,
            ["enable_path_movement"] = EnablePathMovement,
            ["move_speed"] = MoveSpeed,
            ["path_progress"] = _pathProgress,
        };
    }

    #endregion
}
