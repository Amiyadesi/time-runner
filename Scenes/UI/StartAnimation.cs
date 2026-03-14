using Godot;
using System;

public partial class StartAnimation : Control
{
	[Export] private String _mainScenePath = "res://Scenes/Game/level_manager.tscn";
	private AnimationPlayer _animationPlayer;
	// Called when the node enters the scene tree for the first time.
	public async override void _Ready()
	{
		_animationPlayer = GetNode<AnimationPlayer>("AnimationPlayer");
		_animationPlayer.Play("start");
		await ToSignal(_animationPlayer, "animation_finished");
		GetTree().ChangeSceneToFile(_mainScenePath);
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}
}
