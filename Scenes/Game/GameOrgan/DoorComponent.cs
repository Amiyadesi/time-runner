using Godot;

namespace Components;

[GlobalClass]
public partial class DoorComponent : StaticBody2D
{
	[Export] public bool IsOpen { get; private set; }

	[ExportGroup("Auto Close")]
	[Export] public bool AutoClose { get; set; }
	[Export] public float AutoCloseTime { get; set; } = 2f;

	/// <summary>
	/// 计数器模式：需要同时有多少个触发物在区域内，门才保持开启。
	/// 设为 0 表示关闭计数器模式，改用外部直接调用 Open()/Close()。
	/// 外部 Area2D 把 body_entered → OnTriggerEntered，body_exited → OnTriggerExited 即可。
	/// </summary>
	[ExportGroup("One Shot")]
	/// <summary>
	/// 一次性模式：开门后永久保持开启，不再因触发物离开而关闭，AutoClose 也无效。
	/// </summary>
	[Export] public bool OneShot { get; set; } = false;

	[ExportGroup("Counter Mode")]
	[Export] public int RequiredCount { get; set; } = 1;

	private int _activeCount;
	private float _autoCloseTimer;
	private bool _hasEverOpened;
	private readonly Color _closedColor = Colors.White;
	private readonly Color _openColor = new Color(1f, 1f, 1f, 0.2f);

	public override void _Ready()
	{
		UpdateVisual();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!IsOpen || !AutoClose || RequiredCount > 0) return;
		if (OneShot) return; // OneShot 门不自动关闭
		if (AutoCloseTime <= 0f) return;

		_autoCloseTimer += (float)delta;
		if (_autoCloseTimer >= AutoCloseTime)
			Close();
	}

	// ── 计数器入口（连接外部 Area2D 的 body_entered / body_exited）──────────

	/// <summary>连接到触发区域的 body_entered 信号</summary>
	public void OnTriggerEntered(Node2D _body)
	{
		_activeCount++;
		if (RequiredCount > 0 && _activeCount >= RequiredCount)
			Open();
	}

	/// <summary>连接到触发区域的 body_exited 信号</summary>
	public void OnTriggerExited(Node2D _body)
	{
		_activeCount = Mathf.Max(0, _activeCount - 1);
		if (RequiredCount > 0 && !AutoClose && _activeCount < RequiredCount)
		{
			if (OneShot && _hasEverOpened) return; // OneShot 已开过，不再关闭
			Close();
		}
	}

	// ── 直接调用 ─────────────────────────────────────────────────────────────

	public void Open()
	{
		if (IsOpen) return;
		IsOpen = true;
		_hasEverOpened  = true;
		_autoCloseTimer = 0f;
		UpdateCollision(true);
		UpdateVisual();
	}

	public void Close()
	{
		if (!IsOpen) return;
		IsOpen = false;
		_autoCloseTimer = 0f;
		UpdateCollision(false);
		UpdateVisual();
	}

	public void Reset()
	{
		_activeCount    = 0;
		_autoCloseTimer = 0f;
		_hasEverOpened  = false;
		Close();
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
		Modulate = IsOpen ? _openColor : _closedColor;
	}
}


