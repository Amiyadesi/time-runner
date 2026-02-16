using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 录制组件 C# 版 - 录制目标节点的帧数据
/// 
/// 使用 C# ReplayFrame struct + ReplayBuffer 环形缓冲区
/// 相比 GDScript 版：零 GC、缓存友好、struct 值类型
/// </summary>
[GlobalClass]
public partial class RecordComponentCS : ComponentBaseCS
{
    #region 信号

    [Signal] public delegate void RecordingStartedEventHandler();
    [Signal] public delegate void RecordingStoppedEventHandler();

    public event Action OnRecordingStarted;
    public event Action OnRecordingStopped;

    #endregion

    #region 枚举

    public enum RecordMode { Input, Path, Both }

    #endregion

    #region 导出属性

    [Export] public CharacterBody2D Target { get; set; }
    [Export] public RecordMode Mode { get; set; } = RecordMode.Both;
    [Export] public bool AutoStart { get; set; }
    [Export] public float MaxBufferSeconds { get; set; } = 30f;

    #endregion

    #region 状态

    public bool IsRecording { get; private set; }
    private readonly Queue<ReplayFrame> _buffer = new();
    private int _maxFrames;
    private float _localTime;

    // 输入边沿检测
    private bool _prevJumpHeld;
    private bool _prevDashHeld;

    // 缓存查找结果
    private Node _cachedInputComp;
    private Node _cachedJumpComp;
    private Node _cachedDashComp;
    private AnimationPlayer _cachedAnimPlayer;
    private bool _cacheInitialized;

    #endregion

    #region 生命周期

    protected override void ComponentReady()
    {
        _maxFrames = (int)(MaxBufferSeconds * Engine.PhysicsTicksPerSecond);
        if (_maxFrames < 600) _maxFrames = 600;

        if (AutoStart && Target != null)
            StartRecording();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Enabled || !IsRecording || !IsInstanceValid(Target)) return;

        float dt = (float)delta;
        _localTime += dt;

        var frame = CaptureFrame();
        _buffer.Enqueue(frame);

        // 限制缓冲区大小
        while (_buffer.Count > _maxFrames)
            _buffer.Dequeue();
    }

    protected override void OnDisable()
    {
        if (IsRecording)
            StopRecording();
    }

    #endregion

    #region 公开 API

    public void StartRecording()
    {
        if (IsRecording) return;
        IsRecording = true;
        _localTime = 0f;
        _cacheInitialized = false; // 强制重新查找
        EmitSignal(SignalName.RecordingStarted);
        OnRecordingStarted?.Invoke();
    }

    public void StopRecording()
    {
        if (!IsRecording) return;
        IsRecording = false;
        EmitSignal(SignalName.RecordingStopped);
        OnRecordingStopped?.Invoke();
    }

    public void ClearBuffer()
    {
        _buffer.Clear();
        _localTime = 0f;
    }

    /// <summary>获取并移除最早的帧（FIFO 消费）</summary>
    public ReplayFrame? ConsumeFrame()
    {
        if (_buffer.Count == 0) return null;
        return _buffer.Dequeue();
    }

    /// <summary>查看最早的帧但不移除</summary>
    public ReplayFrame? PeekFrame()
    {
        if (_buffer.Count == 0) return null;
        return _buffer.Peek();
    }

    public float GetBufferDuration()
    {
        if (_buffer.Count < 2) return 0f;
        // Queue 不支持随机访问，但我们可以 peek first（已知）
        // 近似：用 localTime 和第一帧时间差
        return _localTime - _buffer.Peek().Time;
    }

    public int GetBufferSize() => _buffer.Count;

    #endregion

    #region 帧捕获

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ReplayFrame CaptureFrame()
    {
        EnsureCache();

        var actions = ReplayFrame.FrameActions.None;
        var inputDir = Vector2.Zero;
        int heading = 1;

        // 朝向
        var headingVar = Target.Get("heading");
        if (headingVar.VariantType == Variant.Type.Vector2)
        {
            var h = headingVar.AsVector2();
            heading = h.X >= 0 ? 1 : -1;
        }

        // 输入数据
        if (Mode != RecordMode.Path && _cachedInputComp != null)
        {
            var dirVar = _cachedInputComp.Get("direction");
            if (dirVar.VariantType == Variant.Type.Vector2)
                inputDir = dirVar.AsVector2();

            bool curJump = _cachedInputComp.Get("is_jump_held").AsBool();
            bool curDash = _cachedInputComp.Get("is_dash_held").AsBool();

            // 边沿事件
            if (curJump && !_prevJumpHeld) actions |= ReplayFrame.FrameActions.Jump;
            if (curDash && !_prevDashHeld) actions |= ReplayFrame.FrameActions.Dash;

            _prevJumpHeld = curJump;
            _prevDashHeld = curDash;
        }

        // 动画
        string animName = "";
        if (_cachedAnimPlayer != null)
            animName = _cachedAnimPlayer.CurrentAnimation;

        return ReplayFrame.Sample(
            Target,
            _localTime,
            inputDir,
            actions,
            animName,
            heading
        );
    }

    private void EnsureCache()
    {
        if (_cacheInitialized) return;
        _cacheInitialized = true;

        _cachedInputComp = FindChildOfType(Target, "InputComponent")
                        ?? FindChildOfType(Target, "InputComponentCS");
        _cachedJumpComp = FindChildOfType(Target, "JumpComponent")
                       ?? FindChildOfType(Target, "JumpComponentCS");
        _cachedDashComp = FindChildOfType(Target, "DashComponent")
                       ?? FindChildOfType(Target, "DashComponentCS");
        _cachedAnimPlayer = FindAnimationPlayer(Target);
    }

    #endregion

    #region 节点查找工具

    private static Node FindChildOfType(Node node, string typeName)
    {
        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            var child = node.GetChild(i);
            // C# 类型匹配
            if (child.GetType().Name == typeName)
                return child;
            // GDScript class_name 匹配
            var script = child.GetScript();
            if (script.VariantType != Variant.Type.Nil)
            {
                var s = script.As<Script>();
                if (s != null && s.GetGlobalName() == typeName)
                    return child;
            }
            // 递归搜索
            var found = FindChildOfType(child, typeName);
            if (found != null) return found;
        }
        return null;
    }

    private static AnimationPlayer FindAnimationPlayer(Node node)
    {
        // 常见路径搜索
        var ap = node.GetNodeOrNull<AnimationPlayer>("AnimationPlayer")
              ?? node.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
        if (ap != null) return ap;

        // 递归搜索第一层+第二层
        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            var child = node.GetChild(i);
            if (child is AnimationPlayer found) return found;
            int gc = child.GetChildCount();
            for (int j = 0; j < gc; j++)
            {
                if (child.GetChild(j) is AnimationPlayer gf) return gf;
            }
        }
        return null;
    }

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["is_recording"] = IsRecording,
            ["record_mode"] = Mode.ToString(),
            ["buffer_size"] = GetBufferSize(),
            ["buffer_duration"] = GetBufferDuration(),
            ["local_time"] = _localTime,
            ["has_target"] = Target != null,
        };
    }

    #endregion

    #region GDScript 兼容

    public void start_recording() => StartRecording();
    public void stop_recording() => StopRecording();
    public void clear_buffer() => ClearBuffer();
    public int get_buffer_size() => GetBufferSize();
    public float get_buffer_duration() => GetBufferDuration();

    // GDS: record_component.peek_frame() → ReplayFrame? 
    // GDS 代码期望返回 null 或对象，C# struct 需要包装
    public Variant peek_frame()
    {
        var f = PeekFrame();
        return f.HasValue ? Variant.From(f.Value.ToDict()) : default;
    }

    public Variant consume_frame()
    {
        var f = ConsumeFrame();
        return f.HasValue ? Variant.From(f.Value.ToDict()) : default;
    }

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "target":
                Target = value.As<CharacterBody2D>();
                return true;
            case "is_recording": return true; // read-only
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "is_recording" => IsRecording,
            "target" => Target != null ? Variant.From(Target) : default,
            _ => base._Get(property),
        };
    }

    #endregion
}
