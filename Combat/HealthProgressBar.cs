using Godot;
using System;
using Components;

public partial class HealthProgressBar : ProgressBar
{
    [Export] private HealthComponent healthComponent;

    public override void _Ready()
    {
        Value = healthComponent != null ? healthComponent.GetHealthPercent() : 0f;
        if (healthComponent != null)
            healthComponent.HealthChanged += OnHealthChanged;
    }

    private void OnHealthChanged(float percent)
    {
        Value = percent;
    }

    public override void _Process(double delta) { }
}
