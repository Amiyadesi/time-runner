using Godot;
using System;
using Components;

[GlobalClass]
public partial class BaseLevel : Node2D
{
	// Called when the node enters the scene tree for the first time.
	
	[Export] protected Marker2D SpawnPoint;
	
	protected PlayerComponent Player;
	public LevelManager LevelManager;
	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Pausable;
		Player = GetPlayer();
		Player.GlobalPosition = SpawnPoint.GlobalPosition;
		Player.Reset();
		Player.GetComponent<InputComponent>().Enabled = true; // ensure player input is enabled at level start
		TimeController.Instance.SetTimeFreeze(false); // ensure time is running at level start
		GD.Print(Player.GlobalPosition);
		Player.GetComponent<RespawnComponent>().DefaultRespawnPosition = SpawnPoint.GlobalPosition;
	}

	public void OnLevelEnd()
	{
		LevelManager.NextLevel();
		Player.GetComponent<InputComponent>().Enabled = false; // disable player input during transition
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
