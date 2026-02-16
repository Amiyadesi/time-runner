using Godot;
using System;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 动画组件 C# 版 - 优先级系统管理角色动画播放
/// 
/// 自动发现 AnimationPlayer/AnimatedSprite2D 和能力组件
/// 监听能力组件的 C# 事件，自动播放对应动画
/// 能力组件完全不知道动画的存在—— AnimationComponent 负责信号→动画映射
/// </summary>
[GlobalClass]
public partial class AnimationComponentCS : CharacterComponentBaseCS
{
    #region 优先级枚举

    public enum Priority
    {
        None   = -1,
        Idle   = 0,
        Move   = 10,
        Fall   = 20,
        Land   = 25,
        Jump   = 30,
        Wall   = 35,
        Dash   = 40,
        Hit    = 50,
        Death  = 100,
    }

    #endregion

    #region 信号

    [Signal] public delegate void AnimationStartedEventHandler(StringName animName, int priority);
    [Signal] public delegate void AnimationFinishedEventHandler(StringName animName);

    public event Action<StringName, int> OnAnimStarted;
    public event Action<StringName> OnAnimFinished;

    #endregion

    #region 导出属性

    [Export] public AnimationConfigCS Config { get; set; }
    [Export] public AnimationPlayer AnimPlayer { get; set; }
    [Export] public AnimatedSprite2D AnimSprite { get; set; }

    [ExportGroup("行为")]
    [Export] public bool AutoConnect { get; set; } = true;
    [Export] public float TransitionTime { get; set; } = 0.05f;

    #endregion

    #region 运行状态

    public StringName CurrentAnimation { get; private set; } = "";
    public int CurrentPriority { get; private set; } = (int)Priority.None;

    private readonly List<QueuedAnim> _queue = new();
    private bool _hasPlayer;
    private bool _hasSprite;

    private struct QueuedAnim
    {
        public StringName Anim;
        public int Priority;
    }

    // 缓存能力组件引用
    private JumpComponentCS _jumpComp;
    private DashComponentCS _dashComp;
    private MoveComponentCS _moveComp;
    private GravityComponentCS _gravityComp;
    private WallClimbComponentCS _wallComp;

    #endregion

    #region 生命周期

    protected override void CharacterComponentReady()
    {
        Config ??= new AnimationConfigCS();

        DiscoverPlayer();

        if (AutoConnect)
            AutoConnectComponents();
    }

    private void DiscoverPlayer()
    {
        if (AnimPlayer != null)
        {
            _hasPlayer = true;
        }
        else if (AnimSprite != null)
        {
            _hasSprite = true;
        }
        else
        {
            // 在角色或 Body 节点下搜索
            var searchRoots = new List<Node>();
            if (Character != null)
            {
                var body = Character.GetNodeOrNull("%Body");
                if (body != null) searchRoots.Add(body);
                searchRoots.Add(Character);
            }

            foreach (var root in searchRoots)
            {
                int count = root.GetChildCount();
                for (int i = 0; i < count; i++)
                {
                    var child = root.GetChild(i);
                    if (child is AnimationPlayer ap && !_hasPlayer)
                    {
                        AnimPlayer = ap;
                        _hasPlayer = true;
                    }
                    else if (child is AnimatedSprite2D sprite && !_hasSprite)
                    {
                        AnimSprite = sprite;
                        _hasSprite = true;
                    }
                }
            }
        }

        // 连接完成信号
        if (_hasPlayer)
            AnimPlayer.AnimationFinished += OnAnimationPlayerFinished;
        else if (_hasSprite)
            AnimSprite.AnimationFinished += OnAnimationSpriteFinished;
    }

    private void AutoConnectComponents()
    {
        if (Character == null) return;

        // MoveComponent → idle / run
        _moveComp = FindComponent<MoveComponentCS>();
        if (_moveComp != null)
        {
            _moveComp.OnStartedMoving += OnStartedMoving;
            _moveComp.OnStoppedMoving += OnStoppedMoving;
        }

        // JumpComponent → jump / land
        _jumpComp = FindComponent<JumpComponentCS>();
        if (_jumpComp != null)
        {
            _jumpComp.OnJumped += OnJumped;
            _jumpComp.OnLanded += OnLandedHandler;
        }

        // GravityComponent → fall
        _gravityComp = FindComponent<GravityComponentCS>();
        if (_gravityComp != null)
            _gravityComp.OnStartedFalling += OnStartedFalling;

        // DashComponent → dash
        _dashComp = FindComponent<DashComponentCS>();
        if (_dashComp != null)
        {
            _dashComp.OnDashStarted += OnDashStartedHandler;
            _dashComp.OnDashEnded += OnDashEndedHandler;
        }

        // WallClimbComponent → wall_slide / wall_jump
        _wallComp = FindComponent<WallClimbComponentCS>();
        if (_wallComp != null)
        {
            _wallComp.OnWallSlideStarted += OnWallSlideStartedHandler;
            _wallComp.OnWallSlideEnded += OnWallSlideEndedHandler;
            _wallComp.OnWallJumped += OnWallJumpedHandler;
        }

        // 初始状态
        Play(Config.Idle, (int)Priority.Idle);
    }

    protected override void OnDisable()
    {
        CurrentPriority = (int)Priority.None;
        _queue.Clear();
    }

    protected override void OnEnable()
    {
        CurrentPriority = (int)Priority.None;
        CurrentAnimation = "";
        _queue.Clear();
        ResolveDefaultAnimation();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!SelfDriven) return;
        PhysicsTick((float)delta);
    }

    public override void PhysicsTick(float delta)
    {
        if (!Enabled) return;
        UpdateAirborneTransition();
    }

    #endregion

    #region 核心播放 API

    /// <summary>请求播放动画（仅当优先级 >= 当前优先级时才会播放）</summary>
    public bool Play(StringName animName, int priority = (int)Priority.Idle, bool force = false)
    {
        if (!Enabled) return false;
        if (animName == null || (string)animName == "" || (string)animName == "<empty>") return false;

        // 优先级不够且非强制
        if (!force && priority < CurrentPriority) return false;

        // 相同动画且正在播放
        if (animName == CurrentAnimation && IsPlaying() && !force) return false;

        // 检查动画是否存在
        if (!AnimationExists(animName)) return false;

        PlayInternal(animName, priority);
        return true;
    }

    /// <summary>播放动画链</summary>
    public bool PlayChain(StringName[] animNames, int priority)
    {
        if (animNames == null || animNames.Length == 0) return false;

        var valid = new List<StringName>();
        foreach (var anim in animNames)
        {
            if (anim != null && (string)anim != "" && AnimationExists(anim))
                valid.Add(anim);
        }

        if (valid.Count == 0) return false;

        _queue.Clear();
        if (!Play(valid[0], priority)) return false;

        for (int i = 1; i < valid.Count; i++)
            _queue.Add(new QueuedAnim { Anim = valid[i], Priority = priority });

        return true;
    }

    /// <summary>强制放弃当前优先级</summary>
    public void ReleasePriority(int releasedPriority = -1)
    {
        if (releasedPriority < 0) releasedPriority = CurrentPriority;
        if (CurrentPriority <= releasedPriority)
        {
            CurrentPriority = (int)Priority.None;
            ResolveDefaultAnimation();
        }
    }

    /// <summary>立即停止当前动画</summary>
    public void Stop()
    {
        CurrentPriority = (int)Priority.None;
        CurrentAnimation = "";
        _queue.Clear();
        if (_hasPlayer) AnimPlayer.Stop();
        else if (_hasSprite) AnimSprite.Stop();
    }

    #endregion

    #region 能力信号回调

    private void OnStartedMoving() => Play(Config.Move, (int)Priority.Move);

    private void OnStoppedMoving()
    {
        if (CurrentPriority <= (int)Priority.Move)
            Play(Config.Idle, (int)Priority.Idle, true);
    }

    private void OnJumped()
    {
        if (Config.HasAnim(Config.JumpStart))
            PlayChain(new[] { Config.JumpStart, Config.JumpRise }, (int)Priority.Jump);
        else
            Play(Config.JumpRise, (int)Priority.Jump);
    }

    private void OnLandedHandler()
    {
        if (Config.HasAnim(Config.Land))
            Play(Config.Land, (int)Priority.Land, true);
        else
            ReleasePriority((int)Priority.Jump);
    }

    private void OnStartedFalling()
    {
        if (CurrentPriority <= (int)Priority.Fall)
            Play(Config.Fall, (int)Priority.Fall);
    }

    private void OnDashStartedHandler(Vector2 direction)
    {
        var dashAnim = Config.GetDashAnim(direction);
        if (Config.HasAnim(Config.DashBegin))
            PlayChain(new[] { Config.DashBegin, dashAnim }, (int)Priority.Dash);
        else
            Play(dashAnim, (int)Priority.Dash);
    }

    private void OnDashEndedHandler()
    {
        if (Config.HasAnim(Config.DashEnd))
            Play(Config.DashEnd, (int)Priority.Dash);
        else
            ReleasePriority((int)Priority.Dash);
    }

    private void OnWallSlideStartedHandler() => Play(Config.WallSlide, (int)Priority.Wall);

    private void OnWallSlideEndedHandler() => ReleasePriority((int)Priority.Wall);

    private void OnWallJumpedHandler(Vector2 direction)
    {
        var anim = Config.HasAnim(Config.WallJump) ? Config.WallJump : Config.JumpStart;
        Play(anim, (int)Priority.Wall, true);
    }

    #endregion

    #region 空中状态自动过渡

    private void UpdateAirborneTransition()
    {
        if (Character == null) return;

        // 跳跃上升 → 最高点 → 下落
        if (CurrentPriority == (int)Priority.Jump && CurrentAnimation == Config.JumpRise)
        {
            if (Character.Velocity.Y >= 0)
            {
                if (Config.HasAnim(Config.JumpApex))
                    Play(Config.JumpApex, (int)Priority.Jump, true);
                else
                    Play(Config.Fall, (int)Priority.Fall, true);
            }
        }

        // apex → fall
        if (CurrentAnimation == Config.JumpApex && Character.Velocity.Y > 50)
            Play(Config.Fall, (int)Priority.Fall, true);
    }

    #endregion

    #region 动画完成回调

    private void OnAnimationPlayerFinished(StringName animName) => HandleAnimationFinished(animName);

    private void OnAnimationSpriteFinished() => HandleAnimationFinished(CurrentAnimation);

    private void HandleAnimationFinished(StringName animName)
    {
        EmitSignal(SignalName.AnimationFinished, animName);
        OnAnimFinished?.Invoke(animName);

        // 队列中有待播放动画
        if (_queue.Count > 0)
        {
            var next = _queue[0];
            _queue.RemoveAt(0);
            PlayInternal(next.Anim, next.Priority);
            return;
        }

        // 一次性动画完成后回退
        if (animName == Config.Land)
            ReleasePriority((int)Priority.Land);
        else if (animName == Config.DashEnd)
            ReleasePriority((int)Priority.Dash);
        else if (animName == Config.Hit)
            ReleasePriority((int)Priority.Hit);
        else if (animName == Config.WallJump)
            ReleasePriority((int)Priority.Wall);
    }

    #endregion

    #region 内部方法

    private void PlayInternal(StringName animName, int priority)
    {
        CurrentAnimation = animName;
        CurrentPriority = priority;

        if (_hasPlayer)
        {
            if (TransitionTime > 0 && AnimPlayer.IsPlaying())
                AnimPlayer.Play(animName, TransitionTime);
            else
                AnimPlayer.Play(animName);
        }
        else if (_hasSprite)
        {
            AnimSprite.Play(animName);
        }

        EmitSignal(SignalName.AnimationStarted, animName, priority);
        OnAnimStarted?.Invoke(animName, priority);
    }

    private bool AnimationExists(StringName animName)
    {
        if (_hasPlayer) return AnimPlayer.HasAnimation(animName);
        if (_hasSprite) return AnimSprite.SpriteFrames?.HasAnimation(animName) ?? false;
        return false;
    }

    private bool IsPlaying()
    {
        if (_hasPlayer) return AnimPlayer.IsPlaying();
        if (_hasSprite) return AnimSprite.IsPlaying();
        return false;
    }

    private void ResolveDefaultAnimation()
    {
        if (Character == null) return;

        if (!Character.IsOnFloor())
        {
            if (Character.Velocity.Y < 0)
                Play(Config.JumpRise, (int)Priority.Jump);
            else
                Play(Config.Fall, (int)Priority.Fall);
            return;
        }

        if (_moveComp != null && _moveComp.IsMoving)
            Play(Config.Move, (int)Priority.Move);
        else
            Play(Config.Idle, (int)Priority.Idle);
    }

    #endregion

    #region 外部控制 API

    public void PlayHit() => Play(Config.Hit, (int)Priority.Hit, true);
    public void PlayDeath() => Play(Config.Death, (int)Priority.Death, true);
    public bool PlayCustom(StringName animName, int priority = (int)Priority.Hit) => Play(animName, priority, true);

    // GDScript 别名
    public void play_hit() => PlayHit();
    public void play_death() => PlayDeath();
    public bool play_custom(StringName animName, int priority = (int)Priority.Hit) => PlayCustom(animName, priority);

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["current_animation"] = (string)CurrentAnimation,
            ["current_priority"] = CurrentPriority,
            ["is_playing"] = IsPlaying(),
            ["queue_size"] = _queue.Count,
            ["has_animation_player"] = _hasPlayer,
            ["has_animated_sprite"] = _hasSprite,
            ["auto_connect"] = AutoConnect,
            ["connected_components"] = GetConnectedNames(),
        };
    }

    private Godot.Collections.Array<string> GetConnectedNames()
    {
        var names = new Godot.Collections.Array<string>();
        if (_moveComp != null) names.Add("MoveComponentCS");
        if (_jumpComp != null) names.Add("JumpComponentCS");
        if (_gravityComp != null) names.Add("GravityComponentCS");
        if (_dashComp != null) names.Add("DashComponentCS");
        if (_wallComp != null) names.Add("WallClimbComponentCS");
        return names;
    }

    #endregion

    #region GDScript 兼容

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "current_animation": return true; // read-only
            case "current_priority": return true; // read-only
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "current_animation" => (string)CurrentAnimation,
            "current_priority" => CurrentPriority,
            _ => base._Get(property),
        };
    }

    #endregion
}
