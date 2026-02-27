using Godot;
using System;

namespace Components;

/// <summary>
/// 周期性开关的激光障碍物组件
/// 激光在开启状态时造成伤害，关闭状态时无伤害
/// 支持时间缩放（通过 TimeController）
/// </summary>
[GlobalClass]
public partial class LaserComponent : Node2D
{
    #region Export Properties

    /// <summary>完整周期时间（秒）</summary>
    [Export] public float CycleTime { get; set; } = 3.0f;

    /// <summary>激光开启持续时间（秒）</summary>
    [Export] public float OnDuration { get; set; } = 1.5f;

    /// <summary>激光造成的伤害值</summary>
    [Export] public float Damage { get; set; } = 10f;

    /// <summary>是否从激活状态开始</summary>
    [Export] public bool StartActive { get; set; } = true;

    /// <summary>激光颜色</summary>
    [Export] public Color LaserColor { get; set; } = Colors.Red;

    /// <summary>是否受时间缩放影响</summary>
    [Export] public bool AffectedByTimeScale { get; set; } = true;

    #endregion

    #region Public Properties

    /// <summary>当前激光是否处于激活状态</summary>
    public bool IsActive { get; private set; }

    #endregion

    #region Private Fields

    private float _timer = 0f;
    private HitBoxComponent _hitBox;
    private Node2D _visual;
    private bool _timeControllerWarningShown = false;

    #endregion

    #region Lifecycle Methods

    public override void _Ready()
    {
        // Validate and clamp configuration
        if (OnDuration > CycleTime)
        {
            GD.PushWarning($"[LaserComponent] {Name}: OnDuration ({OnDuration}) > CycleTime ({CycleTime}), clamping to CycleTime");
            OnDuration = CycleTime;
        }

        if (CycleTime <= 0f)
        {
            GD.PrintErr($"[LaserComponent] {Name}: CycleTime must be > 0, defaulting to 3.0");
            CycleTime = 3.0f;
        }

        if (OnDuration < 0f)
        {
            GD.PushWarning($"[LaserComponent] {Name}: OnDuration must be >= 0, defaulting to 0");
            OnDuration = 0f;
        }

        // Find child components
        _hitBox = GetNodeOrNull<HitBoxComponent>("HitBoxComponent");
        if (_hitBox == null)
        {
            GD.PrintErr($"[LaserComponent] {Name}: No HitBoxComponent found, damage functionality disabled");
        }
        else
        {
            _hitBox.Damage = Damage;
        }

        _visual = GetNodeOrNull<Node2D>("Visual");
        if (_visual == null)
        {
            GD.PushWarning($"[LaserComponent] {Name}: No Visual node found, visual feedback disabled");
        }

        // Initialize state based on StartActive
        if (StartActive)
        {
            _timer = 0f;
            IsActive = true;
        }
        else
        {
            _timer = OnDuration; // Start in the "off" part of the cycle
            IsActive = false;
        }

        UpdateLaserState();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        // Apply time scale if affected by time manipulation
        if (AffectedByTimeScale)
        {
            dt = GetEffectiveDelta(dt);
        }

        _timer += dt;

        // Calculate cycle progress
        float cycleProgress = _timer % CycleTime;

        // Determine if laser should be active
        bool shouldBeActive = cycleProgress < OnDuration;

        // Update state if changed
        if (shouldBeActive != IsActive)
        {
            IsActive = shouldBeActive;
            UpdateLaserState();
        }
    }

    #endregion

    #region Public Methods

    /// <summary>手动激活激光</summary>
    public void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        UpdateLaserState();
    }

    /// <summary>手动关闭激光</summary>
    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        UpdateLaserState();
    }

    /// <summary>设置周期参数</summary>
    public void SetCycle(float cycleTime, float onDuration)
    {
        if (cycleTime <= 0f)
        {
            GD.PrintErr($"[LaserComponent] {Name}: SetCycle called with invalid cycleTime ({cycleTime})");
            return;
        }

        CycleTime = cycleTime;
        OnDuration = Mathf.Clamp(onDuration, 0f, cycleTime);

        if (onDuration > cycleTime)
        {
            GD.PushWarning($"[LaserComponent] {Name}: SetCycle onDuration ({onDuration}) > cycleTime ({cycleTime}), clamped");
        }
    }

    #endregion

    #region Private Methods

    /// <summary>更新激光状态（HitBox 和视觉效果）</summary>
    private void UpdateLaserState()
    {
        // Enable/disable hitbox
        if (_hitBox != null)
        {
            _hitBox.Enabled = IsActive;
        }

        // Update visual
        if (_visual != null)
        {
            _visual.Visible = IsActive;
            _visual.Modulate = IsActive ? LaserColor : new Color(LaserColor, 0f);
        }
    }

    /// <summary>获取受时间缩放影响的有效 delta</summary>
    private float GetEffectiveDelta(float delta)
    {
        var tc = TimeController.Instance;
        if (tc == null)
        {
            if (!_timeControllerWarningShown)
            {
                GD.PushWarning($"[LaserComponent] {Name}: TimeController not available, using default time scale");
                _timeControllerWarningShown = true;
            }
            return delta;
        }

        return delta * tc.EngineTimeScale;
    }

    #endregion

    #region Debug

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["is_active"] = IsActive,
            ["cycle_time"] = CycleTime,
            ["on_duration"] = OnDuration,
            ["damage"] = Damage,
            ["timer"] = _timer,
            ["cycle_progress"] = _timer % CycleTime,
            ["affected_by_time_scale"] = AffectedByTimeScale,
            ["laser_color"] = LaserColor.ToHtml()
        };
    }

    #endregion
}
