using Godot;

namespace Components;

[GlobalClass]
public partial class DoorComponent : StaticBody2D
{
	[Export] public bool IsOpen { get; private set; }
	[Export] public bool AutoClose { get; set; }
	[Export] public float AutoCloseTime { get; set; } = 2f;

	private float _autoCloseTimer;
	private Color _closedColor = Colors.White;
	private Color _openColor = new Color(1f, 1f, 1f, 0.2f);

	public override void _Ready()
	{
		UpdateVisual();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!IsOpen || !AutoClose) return;
		if (AutoCloseTime <= 0f) return;

		_autoCloseTimer += (float)delta;
		if (_autoCloseTimer >= AutoCloseTime)
		{
			Close();
		}
	}

	public void Open()
	{
		GD.Print("Open");
		IsOpen = true;
		_autoCloseTimer = 0f;
		UpdateCollision(true);
		UpdateVisual();
	}

	public void Close()
	{
		IsOpen = false;
		_autoCloseTimer = 0f;
		UpdateCollision(false);
		UpdateVisual();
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
		Color target = IsOpen ? _openColor : _closedColor;
		Modulate = target;
	}
}

