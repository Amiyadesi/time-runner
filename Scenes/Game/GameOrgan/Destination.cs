using Godot;
using System;
using Components;

public partial class Destination : TriggerZoneComponent
{
	private BaseLevel currentLevel;
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		base._Ready();
		if (Owner is BaseLevel owner)
		{
			currentLevel = owner;
		}
		else
		{
			GD.PrintErr("Destination is not a child of BaseLevel");
		}

		Triggered += currentLevel.OnLevelEnd;
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	
}
