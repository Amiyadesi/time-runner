using Godot;
using System;
using Components;

[GlobalClass]
public partial class BaseLevel : Node2D
{
	// Called when the node enters the scene tree for the first time.
	
	[Export] protected Marker2D spawnPoint;
	
	protected PlayerComponent player;
	public LevelManager levelManager;
	public override void _Ready()
	{
		player = GetPlayer();
		player.GetComponent<InputComponent>().Enabled = true; // ensure player input is enabled at level start
		TimeController.Instance.SetTimeFreeze(false); // ensure time is running at level start
		player.GlobalPosition = spawnPoint.GlobalPosition;
		GD.Print(player.GlobalPosition);
		player.GetComponent<RespawnComponent>().DefaultRespawnPosition = spawnPoint.GlobalPosition;
	}

	private void OnLevelEnd()
	{
		levelManager.NextLevel();
		player.GetComponent<InputComponent>().Enabled = false; // disable player input during transition
		TimeController.Instance.SetTimeFreeze(true);
		// Optionally add a delay or transition effect here before loading the next level
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	protected PlayerComponent GetPlayer()
	{
		PlayerComponent player = GetTree().GetFirstNodeInGroup("player") as PlayerComponent;
		return player;
	}
}
