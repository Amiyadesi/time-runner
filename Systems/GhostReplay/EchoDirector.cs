using Godot;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 轻量级录制 + 回声生成器，专门驱动 EchoBody 场景。
///
/// 职责（单一原则）：
///   1. 跟踪目标角色，按固定间隔采样运动帧。
///   2. 回溯结束时，把录制帧 + 视觉缓存传给新实例化的 EchoBody。
///   3. 持有所有活跃 EchoBody 的弱引用，供关卡重置时批量清理。
///
/// EchoBody 自己在 _Process 里检测 TimeRewindComponent.GlobalIsRewinding，
/// 无需本组件逐帧驱动。
///
/// 典型用法（Player.gd / PlayerController.cs）：
///   var dir = GetComponent&lt;EchoDirector&gt;();
///   dir.StartRecording(this);
///   // 玩家回溯结束后 →
///   dir.SpawnEcho();          // 等价于 PlayGhost()
/// </summary>
[GlobalClass]
public partial class EchoDirector : ComponentBase
{
    // ── 信号 ────────────────────────────────────────────────────────────────
    [Signal] public delegate void RecordingStartedEventHandler();
    [Signal] public delegate void RecordingStoppedEventHandler(int frameCount);
    [Signal] public delegate void EchoSpawnedEventHandler();

    // ── 导出属性 ─────────────────────────────────────────────────────────────

    /// <summary>每秒录制帧数。</summary>
    [Export] public int RecordFps { get; set; } = 20;

    /// <summary>回声透明度 (0-1)。</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float EchoAlpha { get; set; } = 0.35f;

    /// <summary>回声颜色（Alpha 分量由 EchoAlpha 覆盖）。</summary>
    [Export] public Color EchoColor { get; set; } = new Color(0.5f, 0.8f, 1f, 0.35f);

    /// <summary>EchoBody 预制场景。留空时自动加载 res://Systems/GhostReplay/EchoBody.tscn。</summary>
    [Export] public PackedScene EchoBodyScene { get; set; }

    

    /// <summary>
    /// 生成的 EchoBody 挂到哪个节点下。
    /// null = 挂到当前场景根节点（GetTree().CurrentScene）。
    /// </summary>
    [Export] public NodePath EchoContainerPath { get; set; }

    // ── 录制帧（内嵌数据结构，与 GhostReplayComponent.GhostFrame 等价）────
    public class RecordFrame
    {
        public float    Time;
        public Vector2  Position;
        public int      Heading    = 1;
        public StringName Animation = "";
        public int      FrameIndex;
    }

    // ── 私有字段 ─────────────────────────────────────────────────────────────
    private readonly List<RecordFrame>  _recorded   = new();
    private bool                        _isRecording;
    private float                       _recordTimer;
    private float                       _recordInterval;
    private float                       _recordElapsed;
    private CharacterBody2D             _target;

    // 视觉缓存（录制开始时从目标提取一次）
    private SpriteFrames _cachedSpriteFrames;
    private Texture2D    _cachedStaticTexture;
    private int          _cachedHframes = 1;
    private int          _cachedVframes = 1;
    private uint         _cachedCollisionLayer;
    private uint         _cachedCollisionMask;
    private Shape2D      _cachedCollisionShape;

    // 活跃回声弱引用（用于批量 Kill）
    private readonly List<EchoBody> _activeEchoes = new();

    // ── 公开只读属性 ─────────────────────────────────────────────────────────
    public bool IsRecording     => _isRecording;
    public int  FrameCount      => _recorded.Count;
    /// <summary>当前是否存在至少一个活跃的 EchoBody（HUD 用）。</summary>
    public bool HasActiveEchoes => _activeEchoes.Count > 0;

    /// <summary>
    /// 仅缓存目标角色的视觉与碰撞数据，不开始录制。
    /// 用于 UseRewindConsumedFramesForEcho 路径：倒带开始时提前缓存，
    /// 倒带结束后 SpawnEchoFromFrames 才能正确还原外观。
    /// </summary>
    public void CacheVisuals(CharacterBody2D target) => CacheTargetVisuals(target);

    // ────────────────────────────────────────────────────────────────────────
    // Godot 生命周期
    // ────────────────────────────────────────────────────────────────────────

    public override void _Ready()
    {
        _recordInterval = 1f / Mathf.Max(1, RecordFps);

        // 预加载 EchoBody 场景
        if (EchoBodyScene == null)
            EchoBodyScene = GD.Load<PackedScene>("res://Systems/GhostReplay/EchoBody.tscn");
    }

    public override void _Process(double delta)
    {
        if (_isRecording)
            TickRecording((float)delta);

        // 清理已消亡的弱引用
        _activeEchoes.RemoveAll(e => !IsInstanceValid(e) || !e.IsAlive);
    }

    // ────────────────────────────────────────────────────────────────────────
    // 录制 API
    // ────────────────────────────────────────────────────────────────────────

    /// <summary>开始录制目标角色的运动帧，并缓存其视觉信息。</summary>
    public void StartRecording(CharacterBody2D target)
    {
        _target         = target;
        _recorded.Clear();
        _recordTimer    = 0f;
        _recordElapsed  = 0f;
        _isRecording    = true;

        CacheTargetVisuals(target);
        EmitSignal(SignalName.RecordingStarted);
    }

    /// <summary>停止录制。</summary>
    public void StopRecording()
    {
        if (!_isRecording) return;
        _isRecording = false;
        _target      = null;
        EmitSignal(SignalName.RecordingStopped, _recorded.Count);
    }

    // ────────────────────────────────────────────────────────────────────────
    // 生成回声 API
    // ────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// 用当前录制帧生成一个 EchoBody 并加入场景。
    /// 等价别名：PlayGhost()。
    /// </summary>
    public void SpawnEcho() => SpawnEchoFromFrames(_recorded);

    /// <summary>PlayGhost 别名（无参数），保持兼容。</summary>
    public void PlayGhost() => SpawnEcho();
    /// <summary>PlayGhost 重载：传入外部帧列表（供 TimeAbilityComponent 调用）。</summary>
    public void PlayGhost(IReadOnlyList<RecordFrame> frames) => SpawnEchoFromFrames(frames);

    /// <summary>传入外部帧列表生成回声（供跨组件复用）。</summary>
    public void SpawnEchoFromFrames(IReadOnlyList<RecordFrame> frames)
    {
        if (EchoBodyScene == null)
        {
            GD.PushError("[EchoDirector] EchoBodyScene 未加载，无法生成回声。");
            return;
        }
        if (frames == null || frames.Count == 0)
        {
            GD.PushWarning("[EchoDirector] 录制帧为空，跳过生成。");
            return;
        }

        // 实例化
        var echo = EchoBodyScene.Instantiate<EchoBody>();

        

        // 挂载到世界节点
        var container = ResolveContainer();
        container.AddChild(echo);

        echo.Initialize(
            frames,
            _cachedSpriteFrames,
            _cachedStaticTexture,
            _cachedHframes,
            _cachedVframes,
            0,
            0,
            _cachedCollisionShape);

        _activeEchoes.Add(echo);
        EmitSignal(SignalName.EchoSpawned);
    }

    // ────────────────────────────────────────────────────────────────────────
    // 批量清理
    // ────────────────────────────────────────────────────────────────────────

    /// <summary>立即销毁所有活跃回声（关卡重置时调用）。</summary>
    public void KillAllEchoes()
    {
        foreach (var e in _activeEchoes)
            if (IsInstanceValid(e)) e.Kill();
        _activeEchoes.Clear();
    }

    /// <summary>当前活跃回声数量。</summary>
    public int ActiveEchoCount => _activeEchoes.Count;

    // ────────────────────────────────────────────────────────────────────────
    // 内部：录制 Tick
    // ────────────────────────────────────────────────────────────────────────

    private void TickRecording(float dt)
    {
        if (!IsInstanceValid(_target))
        {
            StopRecording();
            return;
        }

        _recordElapsed += dt;
        _recordTimer   += dt;
        if (_recordTimer < _recordInterval) return;
        _recordTimer -= _recordInterval;

        var frame = new RecordFrame
        {
            Time     = _recordElapsed,
            Position = _target.GlobalPosition,
            Heading  = GetHeading(_target),
        };

        var anim = _target.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D");
        if (anim != null)
        {
            frame.Animation  = anim.Animation;
            frame.FrameIndex = anim.Frame;
        }
        else
        {
            var spr = _target.GetNodeOrNull<Sprite2D>("Body/Sprite2D");
            if (spr != null) frame.FrameIndex = spr.Frame;
        }

        _recorded.Add(frame);
    }

    // ────────────────────────────────────────────────────────────────────────
    // 内部：视觉缓存
    // ────────────────────────────────────────────────────────────────────────

    private void CacheTargetVisuals(CharacterBody2D target)
    {
        if (target == null) return;

        _cachedCollisionLayer = target.CollisionLayer;
        _cachedCollisionMask  = target.CollisionMask;

        var shape = target.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
        _cachedCollisionShape = shape?.Shape;

        _cachedSpriteFrames  = null;
        _cachedStaticTexture = null;
        _cachedHframes       = 1;
        _cachedVframes       = 1;

        var anim = target.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D");
        if (anim != null)
        {
            _cachedSpriteFrames = anim.SpriteFrames;
            return;
        }

        var spr = target.GetNodeOrNull<Sprite2D>("Body/Sprite2D");
        if (spr != null)
        {
            _cachedStaticTexture = spr.Texture;
            _cachedHframes       = spr.Hframes;
            _cachedVframes       = spr.Vframes;
        }
    }

    // ────────────────────────────────────────────────────────────────────────
    // 内部：工具方法
    // ────────────────────────────────────────────────────────────────────────

    private Node ResolveContainer()
    {
        if (EchoContainerPath != null && !EchoContainerPath.IsEmpty)
        {
            var n = GetNodeOrNull(EchoContainerPath);
            if (n != null) return n;
        }
        return GetTree().CurrentScene;
    }

    private static int GetHeading(CharacterBody2D target)
    {
        var v = target.Get("heading");
        if (v.VariantType != Variant.Type.Nil)
            return v.AsInt32() < 0 ? -1 : 1;
        return 1;
    }

}
