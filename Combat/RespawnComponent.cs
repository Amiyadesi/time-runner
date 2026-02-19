using Godot;

namespace Components;

[GlobalClass]
public partial class RespawnComponent : ComponentBase
{
	[Signal] public delegate void RespawnStartedEventHandler();
	[Signal] public delegate void RespawnCompletedEventHandler();
	[Signal] public delegate void DeathCountChangedEventHandler(int count);

	[Export] public float RespawnDelay { get; set; } = 0.8f;
	[Export] public bool AutoConnect { get; set; } = true;
	[Export] public Vector2 DefaultRespawnPosition { get; set; } = Vector2.Zero;

	public int DeathCount { get; private set; }
	public bool IsRespawning { get; private set; }

	private CharacterBody2D _character;
	private Node _healthComp;

	public override void _Ready()
	{
		if (Owner is CharacterBody2D ownerCharacter) _character = ownerCharacter;
		else if (GetParent() is CharacterBody2D parentCharacter) _character = parentCharacter;

		if (_character == null)
		{
			GD.PushWarning("[RespawnComponent] 未找到 CharacterBody2D");
			return;
		}

		if (DefaultRespawnPosition == Vector2.Zero)
			DefaultRespawnPosition = _character.GlobalPosition;

		if (AutoConnect)
			CallDeferred(MethodName.ConnectDeferred);
	}

	private void ConnectDeferred()
	{
		foreach (Node child in _character.GetChildren())
		{
			if (child is Components.HealthComponent hc)
			{
				_healthComp = hc;
				hc.Died += OnDied;
				break;
			}
			if (child.HasSignal("died"))
			{
				_healthComp = child;
				break;
			}
		}

		if (_healthComp != null && !(_healthComp is Components.HealthComponent))
			_healthComp.Connect("died", new Callable(this, MethodName.OnDied));
		else
			GD.PushWarning("[RespawnComponent] 未找到 HealthComponent，需手动调用 TriggerDeath()");

	}

	public void TriggerDeath() => OnDied();

	private async void OnDied()
	{
		if (IsRespawning) return;
		IsRespawning = true;
		DeathCount += 1;
		EmitSignal(SignalName.DeathCountChanged, DeathCount);
		EmitSignal(SignalName.RespawnStarted);

		ResetTimeAndBuffs();

		GameEvents.EmitPlayerDied(new Godot.Collections.Dictionary
		{
			["position"] = _character.GlobalPosition,
			["death_count"] = DeathCount,
		});

		SetCharacterEnabled(false);
		await DeathSequence();
		TeleportToRespawn();
		RestoreCharacter();
		await RespawnSequence();

		IsRespawning = false;
		EmitSignal(SignalName.RespawnCompleted);

		GameEvents.EmitPlayerRespawned(new Godot.Collections.Dictionary
		{
			["position"] = _character.GlobalPosition,
		});
	}

	private async System.Threading.Tasks.Task DeathSequence()
	{
		var body = _character.GetNodeOrNull<Node2D>("Body");
		if (body != null)
		{
			var tw = CreateTween();
			tw.TweenProperty(body, "modulate:a", 0.0f, RespawnDelay * 0.5f);
			await ToSignal(tw, Tween.SignalName.Finished);
		}
		await ToSignal(GetTree().CreateTimer(RespawnDelay * 0.5f), SceneTreeTimer.SignalName.Timeout);
	}

	private async System.Threading.Tasks.Task RespawnSequence()
	{
		var body = _character.GetNodeOrNull<Node2D>("Body");
		if (body == null) return;

		var modulate = body.Modulate;
		body.Modulate = new Color(modulate.R, modulate.G, modulate.B, 0f);
		var tw = CreateTween();
		tw.TweenProperty(body, "modulate:a", 1.0f, 0.3f);
		await ToSignal(tw, Tween.SignalName.Finished);
	}

	private Vector2 GetRespawnPosition()
	{
		if (CheckpointComponent.LastCheckpoint != null)
			return CheckpointComponent.RespawnPosition;
		return DefaultRespawnPosition;
	}

	private void TeleportToRespawn()
	{
		_character.GlobalPosition = GetRespawnPosition();
		_character.Velocity = Vector2.Zero;
	}

	private void SetCharacterEnabled(bool value)
	{
		foreach (Node child in _character.GetChildren())
		{
			if (child == this) continue;
			if (child.Get("enabled").VariantType != Variant.Type.Nil)
				child.Set("enabled", value);
		}
	}

	private void RestoreCharacter()
	{
		if (_healthComp != null)
		{
			if (_healthComp is Components.HealthComponent hc)
			{
				hc.SetCurrentHealth(hc.MaxHealth);
			}
			else
			{
				var max = _healthComp.Get("max_health");
				if (max.VariantType != Variant.Type.Nil)
					_healthComp.Set("current_health", max);

				if (_healthComp.HasSignal("health_changed"))
				{
					float ratio = 1.0f;
					if (_healthComp.HasMethod("get_health_percent"))
						ratio = _healthComp.Call("get_health_percent").AsSingle();
					_healthComp.EmitSignal("health_changed", ratio);
				}
			}
		}

		SetCharacterEnabled(true);
	}

	private void ResetTimeAndBuffs()
	{
		var tc = TimeController.Instance;
		if (tc != null)
		{
			tc.SetAllTimeScale(1f);
			if (tc.IsTimeFrozen)
				tc.SetTimeFreeze(false);
		}

		foreach (Node child in _character.GetChildren())
		{
			if (child is BuffComponent buff)
				buff.ClearAll();
		}
	}
}
