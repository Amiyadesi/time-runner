using Godot;
using System;

namespace Components;

/// <summary>
/// 周期性发射飞刺的陷阱组件
/// 
/// 工作流程：
/// 1. 警告阶段：显示警告指示器（闪烁），给玩家反应时间
/// 2. 发射阶段：发射飞刺投射物
/// 3. 飞刺移动：投射物沿方向移动
/// 4. 消失/返回：到达最大距离后消失或返回
/// 
/// 支持时间缩放（通过 TimeController）
/// 
/// 用法：
///   var spike = new ProjectileSpikeComponent
///   {
///       ShootInterval = 2.0f,
///       ProjectileSpeed = 200f,
///       WarningTime = 0.8f,
///       MaxDistance = 300f,
///       Damage = 15f
///   };
/// </summary>
[GlobalClass]
public partial class ProjectileSpikeComponent : Node2D
{
    #region Export Properties

    /// <summary>发射间隔（秒）</summary>
    [Export] public float ShootInterval { get; set; } = 2.0f;

    /// <summary>投射物速度（像素/秒）</summary>
    [Export] public float ProjectileSpeed { get; set; } = 200f;

    /// <summary>警告时间（秒），给玩家反应时间</summary>
    [Export] public float WarningTime { get; set; } = 0.8f;

    /// <summary>最大飞行距离（像素）</summary>
    [Export] public float MaxDistance { get; set; } = 300f;

    /// <summary>伤害值</summary>
    [Export] public float Damage { get; set; } = 15f;

    /// <summary>发射方向（0=右，90=下，180=左，270=上）</summary>
    [Export] public float ShootDirection { get; set; } = 0f;

    /// <summary>是否受时间缩放影响</summary>
    [Export] public bool AffectedByTimeScale { get; set; } = true;

    /// <summary>投射物是否返回（false=消失）</summary>
    [Export] public bool ProjectileReturns { get; set; } = false;

    #endregion

    #region Public Properties

    /// <summary>当前是否处于警告阶段</summary>
    public bool IsWarning { get; private set; }

    /// <summary>当前活跃的投射物数量</summary>
    public int ActiveProjectileCount => _activeProjectiles.Count;

    #endregion

    #region Private Fields

    private float _timer;
    private bool _timeControllerWarningShown;
    private Node2D _warningIndicator;
    private Sprite2D _launcherSprite;
    private System.Collections.Generic.List<Projectile> _activeProjectiles = new();
    private PackedScene _projectileScene;

    #endregion

    #region Lifecycle

    public override void _Ready()
    {
        // 查找子节点
        _warningIndicator = GetNodeOrNull<Node2D>("WarningIndicator");
        _launcherSprite = GetNodeOrNull<Sprite2D>("LauncherSprite");

        // 初始化警告指示器
        if (_warningIndicator != null)
        {
            _warningIndicator.Visible = false;
        }

        // 创建投射物场景（简单的 Area2D + Sprite2D + HitBoxComponent）
        CreateProjectileScene();

        // 验证配置
        if (WarningTime < 0.3f)
        {
            GD.PushWarning($"[ProjectileSpikeComponent] {Name}: WarningTime ({WarningTime}s) is too short, recommend at least 0.5s for player reaction");
        }

        if (ShootInterval < WarningTime)
        {
            GD.PrintErr($"[ProjectileSpikeComponent] {Name}: ShootInterval ({ShootInterval}s) must be >= WarningTime ({WarningTime}s)");
            ShootInterval = WarningTime + 0.5f;
        }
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

        // 更新发射周期
        UpdateShootCycle();

        // 更新所有活跃的投射物
        UpdateProjectiles(dt);
    }

    #endregion

    #region Shoot Cycle

    private void UpdateShootCycle()
    {
        float cycleProgress = _timer % ShootInterval;

        // 警告阶段
        if (cycleProgress < WarningTime)
        {
            if (!IsWarning)
            {
                StartWarning();
            }
        }
        // 发射阶段
        else if (cycleProgress < WarningTime + 0.1f) // 0.1秒的发射窗口
        {
            if (IsWarning)
            {
                StopWarning();
                ShootProjectile();
            }
        }
        else
        {
            if (IsWarning)
            {
                StopWarning();
            }
        }
    }

    private void StartWarning()
    {
        IsWarning = true;
        if (_warningIndicator != null)
        {
            _warningIndicator.Visible = true;
            // 创建闪烁动画
            var tween = CreateTween();
            tween.SetLoops();
            tween.TweenProperty(_warningIndicator, "modulate:a", 0.3f, 0.2f);
            tween.TweenProperty(_warningIndicator, "modulate:a", 1.0f, 0.2f);
        }
    }

    private void StopWarning()
    {
        IsWarning = false;
        if (_warningIndicator != null)
        {
            _warningIndicator.Visible = false;
            // 停止所有 tween
            var tweens = GetTree().GetProcessedTweens();
            foreach (var tween in tweens)
            {
                if (tween.IsValid())
                {
                    tween.Kill();
                }
            }
        }
    }

    private void ShootProjectile()
    {
        if (_projectileScene == null)
        {
            GD.PrintErr($"[ProjectileSpikeComponent] {Name}: Projectile scene not created");
            return;
        }

        // 创建投射物实例
        var projectile = _projectileScene.Instantiate<Area2D>();
        GetParent().AddChild(projectile);

        // 设置投射物位置和方向
        projectile.GlobalPosition = GlobalPosition;
        projectile.Rotation = Mathf.DegToRad(ShootDirection);

        // 计算速度向量
        Vector2 direction = Vector2.Right.Rotated(Mathf.DegToRad(ShootDirection));
        Vector2 velocity = direction * ProjectileSpeed;

        // 配置 HitBoxComponent
        var hitBox = projectile.GetNodeOrNull<HitBoxComponent>("HitBoxComponent");
        if (hitBox != null)
        {
            hitBox.Damage = Damage;
            hitBox.Enabled = true;
        }

        // 添加到活跃列表
        _activeProjectiles.Add(new Projectile
        {
            Node = projectile,
            Velocity = velocity,
            TraveledDistance = 0f,
            IsReturning = false
        });
    }

    #endregion

    #region Projectile Management

    private void CreateProjectileScene()
    {
        // 创建简单的投射物场景
        _projectileScene = new PackedScene();
        
        // 注意：这里创建一个基础的投射物
        // 在实际使用中，应该在 Godot 编辑器中创建 Projectile.tscn 场景
        // 并通过 [Export] PackedScene ProjectileScene 来引用
        
        // 临时创建方案（用于测试）
        var area = new Area2D();
        area.Name = "Projectile";
        
        var sprite = new Sprite2D();
        sprite.Name = "Sprite";
        // sprite.Texture = ... // 需要设置纹理
        area.AddChild(sprite);
        
        var hitBox = new HitBoxComponent();
        hitBox.Name = "HitBoxComponent";
        var collision = new CollisionShape2D();
        collision.Shape = new CircleShape2D { Radius = 8f };
        hitBox.AddChild(collision);
        area.AddChild(hitBox);
        
        // 注意：PackedScene.Pack() 在运行时可能不可用
        // 建议使用 [Export] PackedScene 从编辑器引用
    }

    private void UpdateProjectiles(float dt)
    {
        for (int i = _activeProjectiles.Count - 1; i >= 0; i--)
        {
            var projectile = _activeProjectiles[i];

            if (!IsInstanceValid(projectile.Node))
            {
                _activeProjectiles.RemoveAt(i);
                continue;
            }

            // 更新位置
            Vector2 movement = projectile.Velocity * dt;
            projectile.Node.GlobalPosition += movement;
            projectile.TraveledDistance += movement.Length();

            // 检查是否到达最大距离
            if (projectile.TraveledDistance >= MaxDistance)
            {
                if (ProjectileReturns && !projectile.IsReturning)
                {
                    // 开始返回
                    projectile.IsReturning = true;
                    projectile.Velocity = -projectile.Velocity;
                    projectile.TraveledDistance = 0f;
                }
                else if (projectile.IsReturning && projectile.TraveledDistance >= MaxDistance)
                {
                    // 返回完成，销毁
                    projectile.Node.QueueFree();
                    _activeProjectiles.RemoveAt(i);
                }
                else if (!ProjectileReturns)
                {
                    // 直接销毁
                    projectile.Node.QueueFree();
                    _activeProjectiles.RemoveAt(i);
                }
            }

            _activeProjectiles[i] = projectile;
        }
    }

    #endregion

    #region Helper Methods

    /// <summary>获取受时间缩放影响的 delta</summary>
    private float GetEffectiveDelta(float delta)
    {
        var tc = TimeController.Instance;
        if (tc == null)
        {
            if (!_timeControllerWarningShown)
            {
                GD.PushWarning($"[ProjectileSpikeComponent] {Name}: TimeController not available");
                _timeControllerWarningShown = true;
            }
            return delta;
        }

        return delta * tc.EngineTimeScale;
    }

    #endregion

    #region Public API

    /// <summary>立即发射一个投射物（用于测试或特殊触发）</summary>
    public void ForceShoot()
    {
        ShootProjectile();
    }

    /// <summary>清除所有活跃的投射物</summary>
    public void ClearAllProjectiles()
    {
        foreach (var projectile in _activeProjectiles)
        {
            if (IsInstanceValid(projectile.Node))
            {
                projectile.Node.QueueFree();
            }
        }
        _activeProjectiles.Clear();
    }

    /// <summary>重置计时器</summary>
    public void ResetTimer()
    {
        _timer = 0f;
        StopWarning();
    }

    #endregion

    #region Debug

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["is_warning"] = IsWarning,
            ["timer"] = _timer,
            ["cycle_progress"] = _timer % ShootInterval,
            ["active_projectiles"] = ActiveProjectileCount,
            ["shoot_interval"] = ShootInterval,
            ["projectile_speed"] = ProjectileSpeed,
            ["warning_time"] = WarningTime,
            ["max_distance"] = MaxDistance,
            ["damage"] = Damage,
            ["shoot_direction"] = ShootDirection,
            ["affected_by_time_scale"] = AffectedByTimeScale,
            ["projectile_returns"] = ProjectileReturns,
        };
    }

    #endregion

    #region Nested Types

    private struct Projectile
    {
        public Area2D Node;
        public Vector2 Velocity;
        public float TraveledDistance;
        public bool IsReturning;
    }

    #endregion
}
