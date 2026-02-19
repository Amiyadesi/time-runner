using Godot;

namespace Components;

[GlobalClass]
public partial class CollapsePlatformComponent : StaticBody2D
{
	[Export] public float FallDelay { get; set; } = 0.3f;
	[Export] public float RespawnTime { get; set; } = 0f;
	[Export] public bool AffectedByTimeScale { get; set; } = true;

	private bool _collapsePending;
	private bool _collapsed;
	private float _timer;
	private Area2D _detectArea;

	public override void _Ready()
	{
		_detectArea = GetNodeOrNull<Area2D>("DetectArea");
		if (_detectArea != null)
			_detectArea.BodyEntered += OnBodyEntered;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		if (!AffectedByTimeScale)
		{
			float ts = (float)Engine.TimeScale;
			dt = ts > 0f ? dt / ts : 1f / 60f;
		}

		if (_collapsePending)
		{
			_timer += dt;
			if (_timer >= FallDelay)
			{
				_collapsePending = false;
				Collapse();
			}
		}
		else if (_collapsed && RespawnTime > 0f)
		{
			_timer += dt;
			if (_timer >= RespawnTime)
			{
				Respawn();
			}
		}
	}

	private void OnBodyEntered(Node body)
	{
		if (_collapsed || _collapsePending) return;
		if (body is CharacterBody2D)
		{
			_collapsePending = true;
			_timer = 0f;
		}
	}

	private void Collapse()
	{
		_collapsed = true;
		_timer = 0f;
		SetCollisionEnabled(false);
		StartCollapseVfx();
	}

	private void Respawn()
	{
		_collapsed = false;
		_timer = 0f;
		SetCollisionEnabled(true);
		ResetVfx();
	}

	private void SetCollisionEnabled(bool enabled)
	{
		foreach (var child in GetChildren())
		{
			if (child is CollisionShape2D shape)
				shape.Disabled = !enabled;
		}
	}

	private void StartCollapseVfx()
	{
		var tween = CreateTween();
		tween.TweenProperty(this, "modulate:a", 0f, 0.2f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
	}

	private void ResetVfx()
	{
		var color = Modulate;
		color.A = 1f;
		Modulate = color;
	}
}
