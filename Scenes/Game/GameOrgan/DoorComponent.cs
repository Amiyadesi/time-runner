using System.Text.RegularExpressions;
using Godot;


[GlobalClass]
public partial class DoorComponent : StaticBody2D
{
	public enum DoorState { Closed, Open }

	[Export] public DoorState InitialState { get; set; } = DoorState.Closed;

	[ExportGroup("Color Mode")]
	[Export] private Color _closedColor = Colors.Black;
	[Export] private Color _autoClossColor = Colors.White;
	[Export] private Color _oneShotColor = Colors.Black;
	[Export] private Color _openColor = new Color(0.3f, 0.3f, 0.3f, 0.3f);

	[ExportGroup("Auto Close")]
	[Export] public bool AutoClose { get; set; }
	[Export] public float AutoCloseTime { get; set; } = 2f;
	[Export] public float BlinkPeriod { get; set; } = 0.5f; // seconds per blink cycle

	[ExportGroup("One Shot")]
	[Export] public bool OneShot { get; set; } = false;

	[ExportGroup("Counter Mode")]
	[Export] public int RequiredCount { get; set; } = 1;

	private int _activeCount;
	private float _autoCloseTimer;
	private bool _hasEverOpened;
	private PointLight2D _light2D;
	private Color currentColor;
	private DoorState State { get; set; } = DoorState.Closed;
	

	public override void _Ready()
	{
		_light2D = GetNodeOrNull<PointLight2D>("PointLight2D");
		SetState(InitialState);
		UpdateVisual();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (State != DoorState.Open || !AutoClose) return;
		if (OneShot) return; // OneShot 门不自动关闭
		if (AutoCloseTime <= 0f) return;

		_autoCloseTimer += (float)delta;

		// visual blink while counting down
		if (_autoCloseTimer > 0f && BlinkPeriod > 0f)
		{
			float frac = Mathf.PingPong(_autoCloseTimer, BlinkPeriod) / BlinkPeriod;
			Modulate = currentColor.Lerp(_openColor, frac);
			if (_light2D != null)
				_light2D.Energy = Mathf.Lerp(_light2D.Energy, 0f, frac);
		}

		if (_autoCloseTimer >= AutoCloseTime)
			SetState(DoorState.Closed);
	}

	/// <summary>连接到触发区域的 body_entered 信号</summary>
	public void OnTriggerEntered()
	{
		_activeCount++;
		if (RequiredCount > 0 && _activeCount >= RequiredCount)
			SetState(DoorState.Open);
	}

	/// <summary>连接到触发区域的 body_exited 信号</summary>
	public void OnTriggerExited()
	{
		_activeCount = Mathf.Max(0, _activeCount - 1);
		if (RequiredCount > 0 && !AutoClose && _activeCount < RequiredCount)
		{
			if (OneShot && _hasEverOpened) return; // OneShot 已开过，不再关闭
			SetState(DoorState.Closed);
		}
	}

	// ── 状态机接口 ─────────────────────────────────────────────────────────────

	public void Trigger()
	{
		// 只允许切换一次的门（OneShot）开过后不能再关
		if (OneShot && _hasEverOpened && State == DoorState.Open)
			return;
		SetState(State == DoorState.Open ? DoorState.Closed : DoorState.Open);
	}
	
	public void Open() => SetState(DoorState.Open);
	public void Close() => SetState(DoorState.Closed);

	public void SetState(DoorState newState)
	{
		if (State == newState) return;
		State = newState;
		_autoCloseTimer = 0f;
		if (State == DoorState.Open)
		{
			_hasEverOpened = true;
			MusicPlayer.Instance.PlaySfx("OpenDoor");
			if (_light2D != null) _light2D.Visible = true;
			UpdateCollision(true);
		}
		else
		{
			if (_light2D != null) _light2D.Visible = false;
			UpdateCollision(false);
		}
		UpdateVisual();
	}

	public void Reset()
	{
		_activeCount    = 0;
		_autoCloseTimer = 0f;
		_hasEverOpened  = false;
		SetState(InitialState);
	}

	private void UpdateCollision(bool open)
	{
		foreach (var child in GetChildren())
		{
			if (child is CollisionShape2D shape)
				shape.SetDeferred("disabled", open);
		}
	}

	private void UpdateVisual()
	{
		if (State == DoorState.Open)
		{
			Modulate = _openColor;
			return;
		}
		if (OneShot)
			currentColor = _oneShotColor;
		else
			currentColor = AutoClose ? _autoClossColor : _closedColor;
		Modulate = currentColor;
		// reset blink timer so effect restarts when opened again
		_autoCloseTimer = 0f;
	}
}



