using Godot;
using System;
using Components;

public partial class Level1 : BaseLevel
{
	[Export] public EnemyComponent EnemyComponent;
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		base._Ready();
		if (EnemyComponent != null && Player != null)
			EnemyComponent.PlayerTarget = Player;
		// EnemyComponent.Start();
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}
}
