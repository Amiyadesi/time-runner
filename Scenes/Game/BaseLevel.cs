using Godot;
using System;
using Components;
using Systems.Connection;

[GlobalClass]
public partial class BaseLevel : Node2D
{
	// Called when the node enters the scene tree for the first time.
	
	[Export] protected Marker2D SpawnPoint;
	
	protected PlayerComponent Player;
	public LevelManager LevelManager;
	private ConnectionBeam    _beam;

	protected bool _isGameOver;
	public override void _Ready()
	{
		foreach (EchoBody ghost in GetTree().GetNodesInGroup("ghosts'"))
		{
			ghost.Kill();
		}

		ProcessMode = ProcessModeEnum.Pausable;
		Player = GetPlayer();
		_beam = new ConnectionBeam();
		_beam.PlayerNode = Player;
		AddChild(_beam);

		if (Player == null)
		{
			GD.PushWarning("[BaseLevel] 未在 'player' 组中找到玩家节点，跳过初始化。");
			return;
		}

		if (SpawnPoint != null)
			Player.GlobalPosition = SpawnPoint.GlobalPosition;
		else
			GD.PushWarning("[BaseLevel] SpawnPoint 未赋值，玩家位置保持不变。");

		Player.Reset();
		Player.GetComponent<InputComponent>().Enabled = true; // ensure player input is enabled at level start
		TimeController.Instance?.SetTimeFreeze(false); // ensure time is running at level start
		GD.Print(Player.GlobalPosition);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("relode") && LevelManager != null)
			LevelManager.RestartLevel();
	}

	public void OnLevelEnd()
	{
		if (_isGameOver) return; // 防止重复触发
		_isGameOver = true;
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
