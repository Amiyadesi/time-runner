using Godot;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

/// <summary>
/// 时间倒流组件 C# 版 —— 高性能环形缓冲区实现
/// 
/// 为什么 C# 版更适合这个组件？
///   录制 30fps * 5秒 = 150 帧，每帧一个快照
///   GDScript: Array[RefCounted] → 150次堆分配 + GC 追踪
///   C#: struct[] → 一整块连续内存，零 GC，缓存友好
///   
///   在更长的倒流时间（如 10-15 秒）下差距更明显
/// </summary>
[GlobalClass]
public partial class TimeRewindComponentCS : Node
{
    [Signal] public delegate void RewindStartedEventHandler();
    [Signal] public delegate void RewindEndedEventHandler();
    [Signal] public delegate void RewindEnergyChangedEventHandler(float ratio);

    [Export] public float MaxRewindSeconds { get; set; } = 5f;
    [Export] public int RecordFps { get; set; } = 30;
    [Export] public float RewindSpeed { get; set; } = 1.5f;
    [Export] public StringName RewindAction { get; set; } = new("rewind");
    [Export] public bool UseEnergy { get; set; } = true;
    [Export] public float EnergyRegenRate { get; set; } = 0.2f;
    [Export] public bool DisableControlWhileRewinding { get; set; } = true;

    /// <summary>快照 - 值类型，连续内存存储</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Snapshot
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public int Heading;
        // 注意：不存动画名（避免 string 堆分配），用 hash 代替
        public int AnimationHash;
    }

    // 环形缓冲区
    private Snapshot[] _buffer;
    private int _bufferSize;
    private int _writeIndex;
    private int _count;

    // 录制
    private float _recordInterval;
    private float _recordTimer;

    // 倒流
    public bool IsRewinding { get; private set; }
    private float _rewindIndex;
    public float Energy { get; private set; } = 1f;

    private CharacterBody2D _character;

    public override void _Ready()
    {
        _character = Owner as CharacterBody2D ?? GetParent() as CharacterBody2D;
        if (_character == null)
        {
            GD.PushWarning("[TimeRewindComponentCS] CharacterBody2D not found");
            return;
        }

        _bufferSize = (int)(MaxRewindSeconds * RecordFps);
        _buffer = new Snapshot[_bufferSize];
        _recordInterval = 1f / RecordFps;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_character == null) return;
        float dt = (float)delta;

        if (IsRewinding)
            ProcessRewind(dt);
        else
        {
            ProcessRecord(dt);
            if (UseEnergy && Energy < 1f)
            {
                Energy = Mathf.Min(Energy + EnergyRegenRate * dt, 1f);
                EmitSignal(SignalName.RewindEnergyChanged, Energy);
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (RewindAction == null || RewindAction == new StringName("")) return;
        if (!InputMap.HasAction(RewindAction)) return;

        if (@event.IsActionPressed(RewindAction)) StartRewind();
        else if (@event.IsActionReleased(RewindAction)) StopRewind();
    }

    #region Recording

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ProcessRecord(float delta)
    {
        _recordTimer += delta;
        if (_recordTimer < _recordInterval) return;
        _recordTimer -= _recordInterval;

        ref var snap = ref _buffer[_writeIndex];
        snap.Position = _character.GlobalPosition;
        snap.Velocity = _character.Velocity;
        snap.Heading = _character.Get("heading").VariantType == Variant.Type.Int
            ? _character.Get("heading").AsInt32() : 1;
        snap.AnimationHash = 0;

        var animPlayer = _character.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
        if (animPlayer?.IsPlaying() == true)
            snap.AnimationHash = animPlayer.CurrentAnimation.GetHashCode();

        _writeIndex = (_writeIndex + 1) % _bufferSize;
        _count = Math.Min(_count + 1, _bufferSize);
    }

    #endregion

    #region Rewinding

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ProcessRewind(float delta)
    {
        if (_count <= 0) { StopRewind(); return; }

        if (UseEnergy)
        {
            float cost = delta * RewindSpeed / MaxRewindSeconds;
            Energy -= cost;
            EmitSignal(SignalName.RewindEnergyChanged, Energy);
            if (Energy <= 0) { Energy = 0; StopRewind(); return; }
        }

        _rewindIndex += RewindSpeed * RecordFps * delta;

        int readPos = (int)(_writeIndex - 1 - (int)_rewindIndex);
        while (readPos < 0) readPos += _bufferSize;
        readPos %= _bufferSize;

        if ((int)_rewindIndex >= _count) { StopRewind(); return; }

        ref readonly var snap = ref _buffer[readPos];
        _character.GlobalPosition = snap.Position;
        _character.Velocity = snap.Velocity;

        if (_character.Get("heading").VariantType == Variant.Type.Int)
            _character.Set("heading", snap.Heading);
    }

    #endregion

    #region API

    public void StartRewind()
    {
        if (IsRewinding || _count <= 0) return;
        if (UseEnergy && Energy <= 0) return;

        IsRewinding = true;
        _rewindIndex = 0;

        if (DisableControlWhileRewinding) SetCharacterControl(false);
        EmitSignal(SignalName.RewindStarted);

        var eb = GetNodeOrNull("/root/EventBus");
        eb?.EmitSignal("time_rewind_started");
    }

    public void StopRewind()
    {
        if (!IsRewinding) return;
        IsRewinding = false;

        int rewoundFrames = (int)_rewindIndex;
        _count = Math.Max(_count - rewoundFrames, 0);
        _writeIndex = ((_writeIndex - rewoundFrames) % _bufferSize + _bufferSize) % _bufferSize;

        if (DisableControlWhileRewinding) SetCharacterControl(true);
        EmitSignal(SignalName.RewindEnded);

        var eb = GetNodeOrNull("/root/EventBus");
        eb?.EmitSignal("time_rewind_ended");
    }

    public float GetEnergyRatio() => Energy;
    public float GetRecordedDuration() => (float)_count / RecordFps;
    public void ClearBuffer() { _count = 0; _writeIndex = 0; }

    #endregion

    private void SetCharacterControl(bool value)
    {
        foreach (var child in _character.GetChildren())
        {
            if (child == this) continue;
            if (child.Get("enabled").VariantType == Variant.Type.Bool)
                child.Set("enabled", value);
        }
    }

    public Godot.Collections.Dictionary GetComponentData() => new()
    {
        ["is_rewinding"] = IsRewinding,
        ["energy"] = Energy,
        ["recorded_frames"] = _count,
        ["recorded_seconds"] = GetRecordedDuration(),
        ["max_rewind_seconds"] = MaxRewindSeconds,
        ["buffer_size"] = _bufferSize,
    };
}
