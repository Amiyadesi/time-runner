using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// 关卡计时器 C# 版 —— Speedrun 计时 + 分段
/// 使用真实时间（不受 time_scale 影响）确保公平性
/// </summary>
[GlobalClass]
public partial class LevelTimerComponentCS : Node
{
    [Signal] public delegate void TimerStartedEventHandler();
    [Signal] public delegate void TimerStoppedEventHandler(float totalTime);
    [Signal] public delegate void SplitRecordedEventHandler(StringName splitName, float segmentTime, float totalTime);
    [Signal] public delegate void NewBestTimeEventHandler(float time);

    [Export] public bool UseRealTime { get; set; } = true;
    [Export] public bool AutoListenEvents { get; set; } = true;
    [Export] public bool AutoResetOnStart { get; set; } = true;

    public bool IsRunning { get; private set; }
    public bool IsPaused { get; private set; }
    public float ElapsedTime { get; private set; }
    public float BestTime { get; private set; } = -1f;

    public readonly struct SplitData
    {
        public readonly StringName Name;
        public readonly float TimeAtSplit;
        public readonly float SegmentTime;

        public SplitData(StringName name, float timeAtSplit, float segmentTime)
        {
            Name = name; TimeAtSplit = timeAtSplit; SegmentTime = segmentTime;
        }
    }

    private readonly List<SplitData> _splits = new();
    private readonly List<SplitData> _bestSplits = new();
    private float _lastSplitTime;

    public override void _Ready()
    {
        if (AutoListenEvents)
            CallDeferred(nameof(ConnectEvents));
    }

    public override void _Process(double delta)
    {
        if (!IsRunning || IsPaused) return;
        float dt = (float)delta;
        if (UseRealTime)
        {
            float ts = (float)Engine.TimeScale;
            ElapsedTime += ts > 0 ? dt / ts : 1f / 60f;
        }
        else
        {
            ElapsedTime += dt;
        }
    }

    public void Start()
    {
        if (AutoResetOnStart) Reset();
        IsRunning = true;
        IsPaused = false;
        EmitSignal(SignalName.TimerStarted);
    }

    public void Stop()
    {
        if (!IsRunning) return;
        IsRunning = false;
        EmitSignal(SignalName.TimerStopped, ElapsedTime);

        if (BestTime < 0 || ElapsedTime < BestTime)
        {
            BestTime = ElapsedTime;
            _bestSplits.Clear();
            _bestSplits.AddRange(_splits);
            EmitSignal(SignalName.NewBestTime, ElapsedTime);
        }
    }

    public void Pause() { IsPaused = true; }
    public void Resume() { IsPaused = false; }

    public void Reset()
    {
        ElapsedTime = 0;
        IsRunning = false;
        IsPaused = false;
        _splits.Clear();
        _lastSplitTime = 0;
    }

    public SplitData Split(StringName name = null)
    {
        if (!IsRunning) return default;
        name ??= new StringName($"split_{_splits.Count + 1}");

        var sd = new SplitData(name, ElapsedTime, ElapsedTime - _lastSplitTime);
        _splits.Add(sd);
        _lastSplitTime = ElapsedTime;

        EmitSignal(SignalName.SplitRecorded, name, sd.SegmentTime, ElapsedTime);
        return sd;
    }

    public float GetSplitDelta(int index)
    {
        if (index >= _splits.Count || index >= _bestSplits.Count) return 0;
        return _splits[index].TimeAtSplit - _bestSplits[index].TimeAtSplit;
    }

    public static string FormatTime(float sec)
    {
        if (sec < 0) return "--:--.---";
        int min = (int)sec / 60;
        float s = sec % 60f;
        return $"{min:D2}:{s:00.000}";
    }

    public static string FormatDelta(float delta)
    {
        string sign = delta >= 0 ? "+" : "";
        return $"{sign}{delta:F3}";
    }

    private void ConnectEvents()
    {
        var eb = GetNodeOrNull("/root/EventBus");
        if (eb == null) return;

        eb.Connect("level_started", new Callable(this, nameof(OnLevelStarted)));
        eb.Connect("level_completed", new Callable(this, nameof(OnLevelCompleted)));
        eb.Connect("player_checkpoint_reached", new Callable(this, nameof(OnCheckpoint)));
    }

    private void OnLevelStarted(string _name) => Start();
    private void OnLevelCompleted(string _name) => Stop();
    private void OnCheckpoint(Godot.Collections.Dictionary data)
    {
        var name = data.ContainsKey("checkpoint_name")
            ? new StringName(data["checkpoint_name"].AsString())
            : null;
        Split(name);
    }

    public Godot.Collections.Dictionary GetComponentData() => new()
    {
        ["is_running"] = IsRunning,
        ["elapsed_time"] = ElapsedTime,
        ["formatted_time"] = FormatTime(ElapsedTime),
        ["splits_count"] = _splits.Count,
        ["best_time"] = BestTime,
    };
}
