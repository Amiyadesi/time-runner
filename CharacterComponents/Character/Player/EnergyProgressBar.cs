using Godot;
using System;
using Components;

public partial class EnergyProgressBar : ProgressBar
{
    [Export] private EnergyComponent energyComponent;

    // Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		Value = energyComponent.EnergyRatio;
		energyComponent.EnergyChanged += EnergyComponentOnEnergyChanged;
		energyComponent.EnergyConsumed += EnergyComponentOnEnergyChanged;
	}

	private void EnergyComponentOnEnergyChanged(float current, float max, float ratio)
	{
		Value = ratio;
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}
}
