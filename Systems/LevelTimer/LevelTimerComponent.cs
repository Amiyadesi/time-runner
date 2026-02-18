using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class LevelTimerComponent : Node
{
	[Signal] public delegate void TimerStartedEventHandler();
	[Signal] public delegate void TimerStoppedEventHandler(float totalTime);
	[Signal] public delegate void TimerPausedEventHandler();
	[Signal] public delegate void TimerResumedEventHandler();
	[Signal] public delegate void SplitRecordedEventHandler(StringName splitName, float splitTime, float totalTime);
	[Signal] public delegate void NewBestTimeEventHandler(float time);

	[Export] public bool UseRealTime { get; set; } = true;
	[Export] public bool AutoListenEvents { get; set; } = true;
	[Export] public bool AutoResetOnStart { get; set; } = true;

	public bool IsRunning { get; private set; }
	public bool IsPaused { get; private set; }
	public float ElapsedTime { get; private set; }
	public float BestTime { get; private set; } = -1f;

	public class SplitData
	{
		public StringName Name;
		public float TimeAtSplit;
		public float SegmentTime;
	}

	private readonly List<SplitData> _splits = new();
	private readonly List<SplitData> _bestSplits = new();
	private float _lastSplitTime;

	public override void _Ready()
	{
		if (AutoListenEvents)
			CallDeferred(MethodName.ConnectEvents);
	}

	public override void _Process(double delta)
	{
		if (!IsRunning || IsPaused) return;
		float dt = (float)delta;

		if (UseRealTime)
		{
			float ts = (float)Engine.TimeScale;
			ElapsedTime += ts > 0f ? dt / ts : 1f / 60f;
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

	public void Pause()
	{
		IsPaused = true;
		EmitSignal(SignalName.TimerPaused);
	}

	public void Resume()
	{
		IsPaused = false;
		EmitSignal(SignalName.TimerResumed);
	}

	public void Reset()
	{
		ElapsedTime = 0f;
		IsRunning = false;
		IsPaused = false;
		_splits.Clear();
		_lastSplitTime = 0f;
	}

	public SplitData Split(StringName splitName = default)
	{
		if (!IsRunning) return null;
		if (splitName == (StringName)default)
			splitName = new StringName($"split_{_splits.Count + 1}");

		var split = new SplitData
		{
			Name = splitName,
			TimeAtSplit = ElapsedTime,
			SegmentTime = ElapsedTime - _lastSplitTime,
		};

		_splits.Add(split);
		_lastSplitTime = ElapsedTime;
		EmitSignal(SignalName.SplitRecorded, splitName, split.SegmentTime, ElapsedTime);
		return split;
	}

	public Godot.Collections.Array<Godot.Collections.Dictionary> GetSplits()
	{
		var arr = new Godot.Collections.Array<Godot.Collections.Dictionary>();
		foreach (var s in _splits)
		{
			arr.Add(new Godot.Collections.Dictionary
			{
				["name"] = s.Name,
				["time_at_split"] = s.TimeAtSplit,
				["segment_time"] = s.SegmentTime,
			});
		}
		return arr;
	}

	public float GetSplitDelta(int index)
	{
		if (index < 0 || index >= _splits.Count || index >= _bestSplits.Count) return 0f;
		return _splits[index].TimeAtSplit - _bestSplits[index].TimeAtSplit;
	}

	public static string FormatTime(float timeSec)
	{
		if (timeSec < 0) return "--:--.---";
		int minutes = (int)timeSec / 60;
		float seconds = timeSec % 60f;
		return $"{minutes:00}:{seconds:00.000}";
	}

	public static string FormatDelta(float deltaSec)
	{
		string sign = deltaSec >= 0 ? "+" : "";
		return $"{sign}{deltaSec:0.000}";
	}

	private void ConnectEvents()
	{
		GameEvents.LevelStarted += _ => Start();
		GameEvents.LevelCompleted += _ => Stop();
		GameEvents.PlayerCheckpointReached += data =>
		{
			var name = data.ContainsKey("checkpoint_name") ? data["checkpoint_name"].AsStringName() : (StringName)"";
			Split(name);
		};
	}

	public Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["is_running"] = IsRunning,
			["is_paused"] = IsPaused,
			["elapsed_time"] = ElapsedTime,
			["formatted_time"] = FormatTime(ElapsedTime),
			["splits_count"] = _splits.Count,
			["best_time"] = BestTime,
			["formatted_best"] = FormatTime(BestTime),
		};
	}
}
