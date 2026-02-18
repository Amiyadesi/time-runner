using Godot;

namespace Components;

[GlobalClass]
public partial class MovingPlatformComponent : AnimatableBody2D
{
	[Signal] public delegate void ReachedWaypointEventHandler(int index);
	[Signal] public delegate void CompletedPathEventHandler();

	public enum MoveMode { PingPong, Loop, OneShot }
	public enum EaseType { Linear, EaseInOut, EaseIn, EaseOut }

	[Export] public MoveMode Mode { get; set; } = MoveMode.PingPong;
	[Export] public float Speed { get; set; } = 100f;
	[Export] public Godot.Collections.Array<Vector2> Waypoints { get; set; } = new();
	[Export] public Vector2 MoveDirection { get; set; } = Vector2.Right;
	[Export] public float MoveDistance { get; set; } = 200f;
	[Export] public float WaitTime { get; set; } = 0.5f;
	[Export] public float StartDelay { get; set; } = 0f;
	[Export] public bool AutoStart { get; set; } = true;
	[Export] public EaseType Ease { get; set; } = EaseType.EaseInOut;
	[Export] public bool AffectedByTimeScale { get; set; } = true;

	private readonly Godot.Collections.Array<Vector2> _waypointsGlobal = new();
	private int _currentIndex;
	private int _targetIndex = 1;
	private int _direction = 1;
	private bool _isMoving;
	private bool _isWaiting;
	private float _waitTimer;
	private float _startTimer;
	private Vector2 _origin;
	private float _progress;

	public override void _Ready()
	{
		_origin = GlobalPosition;
		SyncToPhysics = true;
		SetupWaypoints();

		if (AutoStart)
		{
			if (StartDelay > 0f) _startTimer = StartDelay;
			else _isMoving = true;
		}
	}

	private void SetupWaypoints()
	{
		_waypointsGlobal.Clear();
		if (Waypoints.Count == 0)
		{
			_waypointsGlobal.Add(_origin);
			_waypointsGlobal.Add(_origin + MoveDirection.Normalized() * MoveDistance);
			return;
		}

		foreach (var wp in Waypoints)
			_waypointsGlobal.Add(_origin + wp);

		if (_waypointsGlobal.Count > 0 && _waypointsGlobal[0] != _origin)
			_waypointsGlobal.Insert(0, _origin);
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		if (!AffectedByTimeScale)
		{
			float ts = (float)Engine.TimeScale;
			dt = ts > 0f ? dt / ts : 1f / 60f;
		}

		if (_startTimer > 0f)
		{
			_startTimer -= dt;
			if (_startTimer <= 0f) _isMoving = true;
			return;
		}

		if (!_isMoving) return;

		if (_isWaiting)
		{
			_waitTimer -= dt;
			if (_waitTimer <= 0f)
			{
				_isWaiting = false;
				AdvanceTarget();
			}
			return;
		}

		if (_waypointsGlobal.Count < 2) return;

		Vector2 from = _waypointsGlobal[_currentIndex];
		Vector2 to = _waypointsGlobal[_targetIndex];
		float totalDistance = from.DistanceTo(to);

		if (totalDistance < 0.01f)
		{
			ArriveAtWaypoint();
			return;
		}

		_progress += (Speed * dt) / totalDistance;
		_progress = Mathf.Clamp(_progress, 0f, 1f);
		float eased = ApplyEase(_progress);
		GlobalPosition = from.Lerp(to, eased);

		if (_progress >= 1f)
			ArriveAtWaypoint();
	}

	private void ArriveAtWaypoint()
	{
		_progress = 0f;
		_currentIndex = _targetIndex;
		EmitSignal(SignalName.ReachedWaypoint, _currentIndex);

		if (WaitTime > 0f)
		{
			_isWaiting = true;
			_waitTimer = WaitTime;
		}
		else
		{
			AdvanceTarget();
		}
	}

	private void AdvanceTarget()
	{
		int count = _waypointsGlobal.Count;
		switch (Mode)
		{
			case MoveMode.PingPong:
				_targetIndex += _direction;
				if (_targetIndex >= count)
				{
					_direction = -1;
					_targetIndex = count - 2;
				}
				else if (_targetIndex < 0)
				{
					_direction = 1;
					_targetIndex = 1;
				}
				break;
			case MoveMode.Loop:
				_targetIndex = (_currentIndex + 1) % count;
				break;
			case MoveMode.OneShot:
				if (_currentIndex >= count - 1)
				{
					_isMoving = false;
					EmitSignal(SignalName.CompletedPath);
					return;
				}
				_targetIndex = _currentIndex + 1;
				break;
		}
	}

	private float ApplyEase(float t)
	{
		switch (Ease)
		{
			case EaseType.Linear: return t;
			case EaseType.EaseInOut: return t * t * (3f - 2f * t);
			case EaseType.EaseIn: return t * t;
			case EaseType.EaseOut: return 1f - (1f - t) * (1f - t);
			default: return t;
		}
	}

	public void StartMoving() => _isMoving = true;
	public void StopMoving() { _isMoving = false; _isWaiting = false; }
	public void Pause() => _isMoving = false;
	public void Resume() => _isMoving = true;

	public void ResetPlatform()
	{
		_isMoving = false;
		_isWaiting = false;
		_progress = 0f;
		_currentIndex = 0;
		_targetIndex = 1;
		_direction = 1;
		GlobalPosition = _waypointsGlobal.Count > 0 ? _waypointsGlobal[0] : _origin;
	}

	public void GoToWaypoint(int index)
	{
		if (index < 0 || index >= _waypointsGlobal.Count) return;
		_currentIndex = index;
		_targetIndex = Mathf.Min(index + 1, _waypointsGlobal.Count - 1);
		_progress = 0f;
		GlobalPosition = _waypointsGlobal[index];
	}

	public Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["is_moving"] = _isMoving,
			["is_waiting"] = _isWaiting,
			["current_index"] = _currentIndex,
			["target_index"] = _targetIndex,
			["progress"] = _progress,
			["speed"] = Speed,
			["move_mode"] = Mode.ToString(),
			["waypoints_count"] = _waypointsGlobal.Count,
		};
	}
}
