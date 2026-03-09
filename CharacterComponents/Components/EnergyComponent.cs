using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class EnergyComponent : CharacterComponentBase
{
	public event Action<float, float, float> EnergyChanged;
	public event Action<float, float, float> EnergyConsumed;
	public event Action<float, float> EnergyInsufficient;

	[ExportGroup("Energy")]
	[Export] public float MaxEnergy { get; set; } = 100f;
	[Export] public float StartEnergy { get; set; } = 100f;
	[Export] public bool AutoRecovery { get; set; } // 默认关闭自动恢复，改为水晶补充
	[Export] public float RegenPerSecond { get; set; } // 默认不自动恢复
	[Export] public float RegenDelayAfterConsume { get; set; } = 0.35f;
	[Export] public bool UseUnscaledDelta { get; set; } = true;

	public float CurrentEnergy { get; private set; }
	public float EnergyRatio => MaxEnergy <= 0f ? 0f : CurrentEnergy / MaxEnergy;

	private float _regenDelayTimer;

	protected override void CharacterComponentReady()
	{
		MaxEnergy = Mathf.Max(1f, MaxEnergy);
		CurrentEnergy = Mathf.Clamp(StartEnergy, 0f, MaxEnergy);
		EmitEnergyChanged();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!SelfDriven) return;
		PhysicsTick((float)delta);
	}

	public override void PhysicsTick(float delta)
	{
		if (!Enabled) return;

		float dt = UseUnscaledDelta ? GetUnscaledDelta(delta) : delta;
		if (dt <= 0f) return;

		if (_regenDelayTimer > 0f)
		{
			_regenDelayTimer = Mathf.Max(0f, _regenDelayTimer - dt);
			return;
		}

		if (!AutoRecovery || RegenPerSecond <= 0f || CurrentEnergy >= MaxEnergy) return;

		CurrentEnergy = Mathf.Min(MaxEnergy, CurrentEnergy + RegenPerSecond * dt);
		EmitEnergyChanged();
	}

	public bool HasEnough(float amount)
	{
		if (amount <= 0f) return true;
		return CurrentEnergy >= amount;
	}

	public bool TryConsume(float amount)
	{
		amount = Mathf.Max(0f, amount);
		if (amount <= 0f) return true;
		if (!HasEnough(amount))
		{
			EnergyInsufficient?.Invoke(amount, CurrentEnergy);
			return false;
		}

		CurrentEnergy = Mathf.Max(0f, CurrentEnergy - amount);
		_regenDelayTimer = RegenDelayAfterConsume;
		EnergyConsumed?.Invoke(amount, CurrentEnergy, MaxEnergy);
		EmitEnergyChanged();
		return true;
	}

	public void Restore(float amount)
	{
		if (amount <= 0f) return;
		CurrentEnergy = Mathf.Clamp(CurrentEnergy + amount, 0f, MaxEnergy);
		EmitEnergyChanged();
	}

	public void Reset()
	{
		CurrentEnergy = MaxEnergy;
		_regenDelayTimer = 0f;
		EmitEnergyChanged();
	}

	public void SetCurrentEnergy(float value)
	{
		CurrentEnergy = Mathf.Clamp(value, 0f, MaxEnergy);
		EmitEnergyChanged();
	}

	public void SetMaxEnergy(float value, bool keepRatio = true)
	{
		float ratio = EnergyRatio;
		MaxEnergy = Mathf.Max(1f, value);
		CurrentEnergy = keepRatio ? Mathf.Clamp(MaxEnergy * ratio, 0f, MaxEnergy) : Mathf.Clamp(CurrentEnergy, 0f, MaxEnergy);
		EmitEnergyChanged();
	}

	private void EmitEnergyChanged()
	{
		EnergyChanged?.Invoke(CurrentEnergy, MaxEnergy, EnergyRatio);
	}

	private static float GetUnscaledDelta(float scaledDelta)
	{
		var tc = TimeController.Instance;
		if (tc == null) return scaledDelta;
		return tc.GetRealDelta(scaledDelta);
	}

	public override Godot.Collections.Dictionary GetComponentData()
	{
		var data = base.GetComponentData();
		data["max_energy"] = MaxEnergy;
		data["current_energy"] = CurrentEnergy;
		data["energy_ratio"] = EnergyRatio;
		data["auto_recovery"] = AutoRecovery;
		data["regen_per_second"] = RegenPerSecond;
		data["regen_delay_after_consume"] = RegenDelayAfterConsume;
		return data;
	}
}
