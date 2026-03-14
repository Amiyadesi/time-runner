using Godot;
using System;

public partial class Level12 : BaseLevel
{
	[Export] private AudioStream _audioStream;
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		base._Ready();
		MusicPlayer.Instance.PlayBgm();
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}
}
