using Godot;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

/// <summary>
/// 移动平台组件 C# 版 —— 按路径点移动的平台
/// AnimatableBody2D 自动携带站在上面的角色
/// </summary>
[GlobalClass]
public partial class MovingPlatformComponentCS : AnimatableBody2D
{
    [Signal] public delegate void ReachedWaypointEventHandler(int index);
    [Signal] public delegate void CompletedPathEventHandler();

    public enum MoveMode { PingPong, Loop, OneShot }
    public enum EaseMode { Linear, EaseInOut, EaseIn, EaseOut }

    [Export] public MoveMode Mode { get; set; } = MoveMode.PingPong;
    [Export] public float Speed { get; set; } = 100f;
    [Export] public Vector2[] Waypoints { get; set; } = System.Array.Empty<Vector2>();
    [Export] public Vector2 MoveDirection { get; set; } = Vector2.Right;
    [Export] public float MoveDistance { get; set; } = 200f;
    [Export] public float WaitTime { get; set; } = 0.5f;
    [Export] public float StartDelay { get; set; } = 0f;
    [Export] public bool AutoStart { get; set; } = true;
    [Export] public EaseMode Ease { get; set; } = EaseMode.EaseInOut;
    [Export] public bool AffectedByTimeScale { get; set; } = true;

    private readonly List<Vector2> _waypointsGlobal = new();
    private int _currentIdx;
    private int _targetIdx = 1;
    private int _dir = 1;
    private bool _moving;
    private bool _waiting;
    private float _waitTimer;
    private float _startTimer;
    private float _progress;
    private Vector2 _origin;

    public override void _Ready()
    {
        _origin = GlobalPosition;
        SyncToPhysics = true;
        SetupWaypoints();

        if (AutoStart)
        {
            if (StartDelay > 0) _startTimer = StartDelay;
            else _moving = true;
        }
    }

    private void SetupWaypoints()
    {
        _waypointsGlobal.Clear();
        if (Waypoints == null || Waypoints.Length == 0)
        {
            _waypointsGlobal.Add(_origin);
            _waypointsGlobal.Add(_origin + MoveDirection.Normalized() * MoveDistance);
        }
        else
        {
            _waypointsGlobal.Add(_origin);
            foreach (var wp in Waypoints)
            {
                var g = _origin + wp;
                if (_waypointsGlobal.Count == 1 && g == _origin) continue;
                _waypointsGlobal.Add(g);
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!AffectedByTimeScale)
        {
            float ts = (float)Engine.TimeScale;
            dt = ts > 0 ? dt / ts : 1f / 60f;
        }

        if (_startTimer > 0)
        {
            _startTimer -= dt;
            if (_startTimer <= 0) _moving = true;
            return;
        }

        if (!_moving) return;

        if (_waiting)
        {
            _waitTimer -= dt;
            if (_waitTimer <= 0) { _waiting = false; AdvanceTarget(); }
            return;
        }

        if (_waypointsGlobal.Count < 2) return;

        var from = _waypointsGlobal[_currentIdx];
        var to = _waypointsGlobal[_targetIdx];
        float dist = from.DistanceTo(to);

        if (dist < 0.01f) { ArriveAtWaypoint(); return; }

        _progress = Mathf.Clamp(_progress + Speed * dt / dist, 0f, 1f);
        GlobalPosition = from.Lerp(to, ApplyEase(_progress));

        if (_progress >= 1f) ArriveAtWaypoint();
    }

    private void ArriveAtWaypoint()
    {
        _progress = 0;
        _currentIdx = _targetIdx;
        EmitSignal(SignalName.ReachedWaypoint, _currentIdx);

        if (WaitTime > 0) { _waiting = true; _waitTimer = WaitTime; }
        else AdvanceTarget();
    }

    private void AdvanceTarget()
    {
        int count = _waypointsGlobal.Count;
        switch (Mode)
        {
            case MoveMode.PingPong:
                _targetIdx += _dir;
                if (_targetIdx >= count) { _dir = -1; _targetIdx = count - 2; }
                else if (_targetIdx < 0) { _dir = 1; _targetIdx = 1; }
                break;
            case MoveMode.Loop:
                _targetIdx = (_currentIdx + 1) % count;
                break;
            case MoveMode.OneShot:
                if (_currentIdx >= count - 1) { _moving = false; EmitSignal(SignalName.CompletedPath); return; }
                _targetIdx = _currentIdx + 1;
                break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float ApplyEase(float t) => Ease switch
    {
        EaseMode.EaseInOut => t * t * (3f - 2f * t),
        EaseMode.EaseIn => t * t,
        EaseMode.EaseOut => 1f - (1f - t) * (1f - t),
        _ => t,
    };

    public void StartMoving() => _moving = true;
    public void StopMoving() { _moving = false; _waiting = false; }
    public void Pause() => _moving = false;
    public void Resume() => _moving = true;

    public void Reset()
    {
        _moving = false; _waiting = false; _progress = 0;
        _currentIdx = 0; _targetIdx = 1; _dir = 1;
        if (_waypointsGlobal.Count > 0) GlobalPosition = _waypointsGlobal[0];
    }

    public Godot.Collections.Dictionary GetComponentData() => new()
    {
        ["is_moving"] = _moving,
        ["current_index"] = _currentIdx,
        ["target_index"] = _targetIdx,
        ["progress"] = _progress,
        ["speed"] = Speed,
    };
}
