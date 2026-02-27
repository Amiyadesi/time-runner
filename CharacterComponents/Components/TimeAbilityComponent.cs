using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class TimeAbilityComponent : CharacterComponentBase
{
	public enum AbilityType
	{
		Slow,
		Fast,
		Freeze,
		Rewind,
		Echo,
		Immunity,
	}

	[Signal] public delegate void AbilityTriggeredEventHandler(StringName ability);
	[Signal] public delegate void AbilityFailedEventHandler(StringName ability, StringName reason);
	[Signal] public delegate void AbilityUnlockedEventHandler(StringName ability, bool unlocked);

	[ExportGroup("Dependencies")]
	[Export] public EnergyComponent Energy { get; set; }
	[Export] public TimeRewindComponent RewindComponent { get; set; }
	[Export] public GhostReplayComponent GhostReplay { get; set; }

	[ExportGroup("Input")]
	[Export] public bool HandleInput { get; set; } = true;
	[Export] public StringName SlowAction { get; set; } = "time_slow";
	[Export] public StringName FastAction { get; set; } = "time_fast";
	[Export] public StringName FreezeAction { get; set; } = "time_freeze";
	[Export] public StringName RewindAction { get; set; } = "rewind";
	[Export] public StringName EchoAction { get; set; } = "time_echo";
	[Export] public StringName ImmunityAction { get; set; } = "time_immunity";

	[ExportGroup("Unlock")]
	[Export] public bool SlowUnlocked { get; set; } = true;
	[Export] public bool FastUnlocked { get; set; } = true;
	[Export] public bool FreezeUnlocked { get; set; } = true;
	[Export] public bool RewindUnlocked { get; set; } = true;
	[Export] public bool EchoUnlocked { get; set; } = false;
	[Export] public bool ImmunityUnlocked { get; set; } = false;

	[ExportGroup("Slow")]
	[Export] public float SlowEnergyCost { get; set; } = 20f;
	[Export] public float SlowDuration { get; set; } = 2.5f;
	[Export] public float SlowCooldown { get; set; } = 4f;
	[Export] public float SlowScale { get; set; } = 0.4f;

	[ExportGroup("Fast")]
	[Export] public float FastEnergyCost { get; set; } = 20f;
	[Export] public float FastDuration { get; set; } = 1.2f;
	[Export] public float FastCooldown { get; set; } = 5f;
	[Export] public float FastScale { get; set; } = 1.8f;

	[ExportGroup("Freeze")]
	[Export] public float FreezeEnergyCost { get; set; } = 30f;
	[Export] public float FreezeDuration { get; set; } = 1.5f;
	[Export] public float FreezeCooldown { get; set; } = 6f;

	[ExportGroup("Rewind")]
	[Export] public float RewindStartEnergyCost { get; set; } = 10f;
	[Export] public float RewindEnergyPerSecond { get; set; } = 18f;
	[Export] public float RewindMaxDuration { get; set; } = 2.0f;
	[Export] public float RewindCooldown { get; set; } = 1.0f;

	[ExportGroup("Echo")]
	[Export] public float EchoEnergyPerSecond { get; set; } = 15f;
	[Export] public float EchoMaxDuration { get; set; } = 3.0f;
	[Export] public float EchoCooldown { get; set; } = 3.0f;
	[Export] public bool AutoReleaseEchoAfterRewindStop { get; set; } = true;
	[Export] public float EchoReleaseCost { get; set; } = 20f;
	[Export] public float EchoMinRewindDuration { get; set; } = 0.2f;
	[Export] public bool UseRewindConsumedFramesForEcho { get; set; } = true;

	[ExportGroup("Immunity")]
	[Export] public float ImmunityEnergyCost { get; set; } = 70f;
	[Export] public float ImmunityDuration { get; set; } = 3f;
	[Export] public float ImmunityCooldown { get; set; } = 15f;

	private readonly Dictionary<AbilityType, float> _cooldowns = new();

	private AbilityType? _activeScaleAbility;
	private float _activeScaleTimer;

	private bool _freezeActive;
	private float _freezeTimer;

	private bool _rewindActive;
	private float _rewindTimer;
	private bool _rewindEchoRecording;
	private bool _echoActive;
	private float _echoTimer;
	private Vector2 _echoStartPosition;
	private Vector2 _echoStartVelocity;

	private bool _immunityActive;
	private float _immunityTimer;

	protected override void CharacterComponentReady()
	{
		Energy ??= FindComponent<EnergyComponent>();
		RewindComponent ??= FindDescendantOfType<TimeRewindComponent>(Character);
		GhostReplay ??= FindDescendantOfType<GhostReplayComponent>(Character);

		if (RewindComponent != null)
		{
			RewindComponent.HandleInput = false;
		}

		foreach (AbilityType ability in System.Enum.GetValues(typeof(AbilityType)))
			_cooldowns[ability] = 0f;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!Enabled || !HandleInput) return;

		if (TryIsActionPressed(@event, SlowAction)) TryUseAbility(AbilityType.Slow);
		if (TryIsActionPressed(@event, FastAction)) TryUseAbility(AbilityType.Fast);
		if (TryIsActionPressed(@event, FreezeAction)) TryUseAbility(AbilityType.Freeze);
		if (TryIsActionPressed(@event, EchoAction)) TryUseAbility(AbilityType.Echo);
		if (TryIsActionPressed(@event, ImmunityAction)) TryUseAbility(AbilityType.Immunity);

		if (RewindAction != "" && InputMap.HasAction(RewindAction))
		{
			if (@event.IsActionPressed(RewindAction))
				TryUseAbility(AbilityType.Rewind);
			else if (@event.IsActionReleased(RewindAction))
				StopRewindAbility();
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!SelfDriven) return;
		PhysicsTick((float)delta);
	}

	public override void PhysicsTick(float delta)
	{
		if (!Enabled) return;

		float dt = GetUnscaledDelta(delta);
		if (dt <= 0f) return;

		UpdateCooldowns(dt);
		UpdateScaleAbility(dt);
		UpdateFreezeAbility(dt);
		UpdateRewindAbility(dt);
		UpdateEchoAbility(dt);
		UpdateImmunityAbility(dt);
	}

	public bool TryUseAbility(AbilityType ability)
	{
		if (!IsUnlocked(ability)) return Fail(ability, "locked");
		if (GetCooldown(ability) > 0f) return Fail(ability, "cooldown");

		return ability switch
		{
			AbilityType.Slow => TryStartScaleAbility(AbilityType.Slow, SlowEnergyCost, SlowDuration, SlowScale, SlowCooldown),
			AbilityType.Fast => TryStartScaleAbility(AbilityType.Fast, FastEnergyCost, FastDuration, FastScale, FastCooldown),
			AbilityType.Freeze => TryStartFreezeAbility(),
			AbilityType.Rewind => TryStartRewindAbility(),
			AbilityType.Echo => TryStartEchoAbility(),
			AbilityType.Immunity => TryStartImmunityAbility(),
			_ => false,
		};
	}

	public void SetAbilityUnlocked(AbilityType ability, bool unlocked)
	{
		switch (ability)
		{
			case AbilityType.Slow: SlowUnlocked = unlocked; break;
			case AbilityType.Fast: FastUnlocked = unlocked; break;
			case AbilityType.Freeze: FreezeUnlocked = unlocked; break;
			case AbilityType.Rewind: RewindUnlocked = unlocked; break;
			case AbilityType.Echo: EchoUnlocked = unlocked; break;
			case AbilityType.Immunity: ImmunityUnlocked = unlocked; break;
		}

		EmitSignal(SignalName.AbilityUnlocked, AbilityToName(ability), unlocked);
	}

	public bool IsUnlocked(AbilityType ability)
	{
		return ability switch
		{
			AbilityType.Slow => SlowUnlocked,
			AbilityType.Fast => FastUnlocked,
			AbilityType.Freeze => FreezeUnlocked,
			AbilityType.Rewind => RewindUnlocked,
			AbilityType.Echo => EchoUnlocked,
			AbilityType.Immunity => ImmunityUnlocked,
			_ => false,
		};
	}

	public float GetCooldown(AbilityType ability) => _cooldowns.TryGetValue(ability, out float value) ? value : 0f;

	private bool TryStartScaleAbility(AbilityType ability, float energyCost, float duration, float scale, float cooldown)
	{
		if (_freezeActive || _rewindActive) return Fail(ability, "busy");
		if (_activeScaleAbility.HasValue) return Fail(ability, "busy");
		if (!TryConsumeEnergy(ability, energyCost)) return false;

		var tc = TimeController.Instance;
		if (tc == null) return Fail(ability, "missing_time_controller");

		tc.EngineTimeScale = Mathf.Max(0f, scale);
		_activeScaleAbility = ability;
		_activeScaleTimer = Mathf.Max(0f, duration);
		SetCooldown(ability, cooldown);
		EmitSignal(SignalName.AbilityTriggered, AbilityToName(ability));
		return true;
	}

	private bool TryStartFreezeAbility()
	{
		if (_freezeActive || _rewindActive) return Fail(AbilityType.Freeze, "busy");
		if (_activeScaleAbility.HasValue) return Fail(AbilityType.Freeze, "busy");
		if (!TryConsumeEnergy(AbilityType.Freeze, FreezeEnergyCost)) return false;

		var tc = TimeController.Instance;
		if (tc == null) return Fail(AbilityType.Freeze, "missing_time_controller");

		tc.SetTimeFreeze(true);
		_freezeActive = true;
		_freezeTimer = Mathf.Max(0f, FreezeDuration);
		SetCooldown(AbilityType.Freeze, FreezeCooldown);
		EmitSignal(SignalName.AbilityTriggered, AbilityToName(AbilityType.Freeze));
		return true;
	}

	private bool TryStartRewindAbility()
	{
		if (_freezeActive) return Fail(AbilityType.Rewind, "busy");
		if (_activeScaleAbility.HasValue) return Fail(AbilityType.Rewind, "busy");
		if (_rewindActive) return true;
		if (RewindComponent == null) return Fail(AbilityType.Rewind, "missing_rewind_component");
		if (!TryConsumeEnergy(AbilityType.Rewind, RewindStartEnergyCost)) return false;

		bool before = RewindComponent.IsRewinding;
		RewindComponent.StartRewind();
		if (!before && !RewindComponent.IsRewinding)
			return Fail(AbilityType.Rewind, "rewind_rejected");

		_rewindActive = true;
		_rewindTimer = 0f;
		BeginRewindEchoRecord();
		EmitSignal(SignalName.AbilityTriggered, AbilityToName(AbilityType.Rewind));
		return true;
	}

	public void StopRewindAbility()
	{
		if (!_rewindActive && (RewindComponent == null || !RewindComponent.IsRewinding)) return;

		float rewoundDuration = _rewindTimer;
		RewindComponent?.StopRewind();
		_rewindActive = false;
		_rewindTimer = 0f;
		SetCooldown(AbilityType.Rewind, RewindCooldown);
		EndRewindEchoRecordAndTryRelease(rewoundDuration);
	}

	
	private void BeginRewindEchoRecord()
	{
		if (!AutoReleaseEchoAfterRewindStop || !EchoUnlocked || GhostReplay == null)
			return;

		_rewindEchoRecording = true;
		if (UseRewindConsumedFramesForEcho)
		{
			GhostReplay.StopRecording();
			return;
		}

		if (Character == null)
			return;
		GhostReplay.StopRecording();
		GhostReplay.StartRecording(Character);
	}

	private void EndRewindEchoRecordAndTryRelease(float rewoundDuration)
	{
		if (!_rewindEchoRecording)
			return;

		_rewindEchoRecording = false;
		if (!UseRewindConsumedFramesForEcho)
			GhostReplay?.StopRecording();

		if (!AutoReleaseEchoAfterRewindStop || !EchoUnlocked || GhostReplay == null)
			return;
		if (rewoundDuration < EchoMinRewindDuration)
			return;
		if (GetCooldown(AbilityType.Echo) > 0f)
			return;
		if (!TryConsumeEnergy(AbilityType.Echo, EchoReleaseCost))
			return;

		bool played = false;
		if (UseRewindConsumedFramesForEcho && RewindComponent != null)
		{
			var echoFrames = RewindComponent.BuildEchoFramesFromLastRewind();
			if (echoFrames.Count > 1)
			{
				GhostReplay.PlayGhost(echoFrames);
				played = true;
			}
		}

		if (!played)
			GhostReplay.PlayGhost();

		SetCooldown(AbilityType.Echo, EchoCooldown);
		EmitSignal(SignalName.AbilityTriggered, AbilityToName(AbilityType.Echo));
	}
	private void UpdateCooldowns(float dt)
	{
		foreach (AbilityType ability in System.Enum.GetValues(typeof(AbilityType)))
		{
			float value = GetCooldown(ability);
			if (value <= 0f) continue;
			_cooldowns[ability] = Mathf.Max(0f, value - dt);
		}
	}

	private void UpdateScaleAbility(float dt)
	{
		if (!_activeScaleAbility.HasValue) return;

		_activeScaleTimer -= dt;
		if (_activeScaleTimer > 0f) return;

		var tc = TimeController.Instance;
		if (tc != null)
			tc.EngineTimeScale = 1f;

		_activeScaleAbility = null;
		_activeScaleTimer = 0f;
	}

	private void UpdateFreezeAbility(float dt)
	{
		if (!_freezeActive) return;
		_freezeTimer -= dt;
		if (_freezeTimer > 0f) return;

		var tc = TimeController.Instance;
		if (tc != null)
			tc.SetTimeFreeze(false);

		_freezeActive = false;
		_freezeTimer = 0f;
	}

	private void UpdateRewindAbility(float dt)
	{
		if (!_rewindActive) return;

		if (RewindComponent == null || !RewindComponent.IsRewinding)
		{
			// 处理外部打断回溯（比如机关或状态切换），保持与手动停止一致。
			float rewoundDuration = _rewindTimer;
			_rewindActive = false;
			_rewindTimer = 0f;
			SetCooldown(AbilityType.Rewind, RewindCooldown);
			EndRewindEchoRecordAndTryRelease(rewoundDuration);
			return;
		}

		_rewindTimer += dt;
		if (RewindMaxDuration > 0f && _rewindTimer >= RewindMaxDuration)
		{
			StopRewindAbility();
			return;
		}

		if (RewindEnergyPerSecond > 0f)
		{
			if (Energy == null)
			{
				StopRewindAbility();
				Fail(AbilityType.Rewind, "missing_energy_component");
				return;
			}

			if (!Energy.TryConsume(RewindEnergyPerSecond * dt))
			{
				StopRewindAbility();
				Fail(AbilityType.Rewind, "energy_insufficient");
			}
		}
	}

	private bool TryStartEchoAbility()
	{
		if (_echoActive)
		{
			EndEchoAbility(true);
			return true;
		}

		if (_freezeActive || _rewindActive) return Fail(AbilityType.Echo, "busy");
		if (_activeScaleAbility.HasValue) return Fail(AbilityType.Echo, "busy");
		if (GhostReplay == null) return Fail(AbilityType.Echo, "missing_ghost_replay");

		if (EchoEnergyPerSecond > 0f && Energy == null)
			return Fail(AbilityType.Echo, "missing_energy_component");

		_echoActive = true;
		_echoTimer = 0f;
		_echoStartPosition = Character?.GlobalPosition ?? Vector2.Zero;
		_echoStartVelocity = Character?.Velocity ?? Vector2.Zero;

		GhostReplay.StartRecording(Character);

		EmitSignal(SignalName.AbilityTriggered, AbilityToName(AbilityType.Echo));
		return true;
	}

	private void EndEchoAbility(bool fromInputOrLimit)
	{
		if (!_echoActive) return;

		GhostReplay?.StopRecording();

		if (Character != null)
		{
			Character.GlobalPosition = _echoStartPosition;
			Character.Velocity = _echoStartVelocity;
		}

		GhostReplay?.PlayGhost();

		_echoActive = false;
		_echoTimer = 0f;
		SetCooldown(AbilityType.Echo, EchoCooldown);
	}

	private void UpdateEchoAbility(float dt)
	{
		if (!_echoActive) return;

		_echoTimer += dt;

		bool endByDuration = EchoMaxDuration > 0f && _echoTimer >= EchoMaxDuration;
		bool endByEnergy = false;

		if (EchoEnergyPerSecond > 0f)
		{
			if (Energy == null)
			{
				Fail(AbilityType.Echo, "missing_energy_component");
				endByEnergy = true;
			}
			else if (!Energy.TryConsume(EchoEnergyPerSecond * dt))
			{
				Fail(AbilityType.Echo, "energy_insufficient");
				endByEnergy = true;
			}
		}

		if (endByDuration || endByEnergy)
			EndEchoAbility(false);
	}

	private bool TryStartImmunityAbility()
	{
		if (_immunityActive) return true;
		if (!TryConsumeEnergy(AbilityType.Immunity, ImmunityEnergyCost)) return false;

		if (Character != null)
			Character.TimeImmune = true;

		_immunityActive = true;
		_immunityTimer = ImmunityDuration;
		SetCooldown(AbilityType.Immunity, ImmunityCooldown);
		EmitSignal(SignalName.AbilityTriggered, AbilityToName(AbilityType.Immunity));
		return true;
	}

	private void UpdateImmunityAbility(float dt)
	{
		if (!_immunityActive) return;

		_immunityTimer -= dt;
		if (_immunityTimer > 0f) return;

		if (Character != null)
			Character.TimeImmune = false;

		_immunityActive = false;
		_immunityTimer = 0f;
	}

	private bool TryConsumeEnergy(AbilityType ability, float cost)
	{
		if (cost <= 0f) return true;
		if (Energy == null) return Fail(ability, "missing_energy_component");
		if (!Energy.TryConsume(cost)) return Fail(ability, "energy_insufficient");
		return true;
	}

	private void SetCooldown(AbilityType ability, float cooldown)
	{
		_cooldowns[ability] = Mathf.Max(0f, cooldown);
	}

	private bool Fail(AbilityType ability, StringName reason)
	{
		EmitSignal(SignalName.AbilityFailed, AbilityToName(ability), reason);
		return false;
	}

	private static bool TryIsActionPressed(InputEvent @event, StringName action)
	{
		return action != "" && InputMap.HasAction(action) && @event.IsActionPressed(action);
	}

	private static float GetUnscaledDelta(float scaledDelta)
	{
		var tc = TimeController.Instance;
		if (tc == null) return scaledDelta;
		return tc.GetRealDelta(scaledDelta);
	}

	private static StringName AbilityToName(AbilityType ability)
	{
		return ability switch
		{
			AbilityType.Slow => "slow",
			AbilityType.Fast => "fast",
			AbilityType.Freeze => "freeze",
			AbilityType.Rewind => "rewind",
			AbilityType.Echo => "echo",
			AbilityType.Immunity => "immunity",
			_ => "unknown",
		};
	}

	private static T FindDescendantOfType<T>(Node root) where T : Node
	{
		if (root == null) return null;
		var stack = new Stack<Node>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			var current = stack.Pop();
			foreach (Node child in current.GetChildren())
			{
				if (child is T typed) return typed;
				stack.Push(child);
			}
		}
		return null;
	}

	public override Godot.Collections.Dictionary GetComponentData()
	{
		var data = base.GetComponentData();
		data["slow_unlocked"] = SlowUnlocked;
		data["fast_unlocked"] = FastUnlocked;
		data["freeze_unlocked"] = FreezeUnlocked;
		data["rewind_unlocked"] = RewindUnlocked;
		data["echo_unlocked"] = EchoUnlocked;
		data["immunity_unlocked"] = ImmunityUnlocked;
		data["slow_cd"] = GetCooldown(AbilityType.Slow);
		data["fast_cd"] = GetCooldown(AbilityType.Fast);
		data["freeze_cd"] = GetCooldown(AbilityType.Freeze);
		data["rewind_cd"] = GetCooldown(AbilityType.Rewind);
		data["echo_cd"] = GetCooldown(AbilityType.Echo);
		data["immunity_cd"] = GetCooldown(AbilityType.Immunity);
		data["active_scale"] = _activeScaleAbility.HasValue ? AbilityToName(_activeScaleAbility.Value) : "";
		data["freeze_active"] = _freezeActive;
		data["rewind_active"] = _rewindActive;
		data["immunity_active"] = _immunityActive;
		return data;
	}
}









