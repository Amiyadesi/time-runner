using Godot;
using System;
using Components;

public partial class BaseLevel : Node
{
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	protected PlayerComponent GetPlayer()
	{
		PlayerComponent player = GetTree().GetFirstNodeInGroup("player") as PlayerComponent;
		return player;
	}
}
