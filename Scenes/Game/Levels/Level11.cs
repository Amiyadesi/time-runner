using Godot;
using System;
using Systems.Connection;

public partial class Level11 : BaseLevel
{
	[Export] private Godot.Collections.Array<DoorComponent> _doors;
	[Export] private Godot.Collections.Array<ConnectionSensor> _sensors;
	[Export] private AudioStream _audioStream;
	[Export] private TextureRect _image;
	private Marker2D _point;
	private Area2D _area;
	private CanvasLayer _canvasLayer;
	
	// Called when the node enters the scene tree for the first time.
	public async override void _Ready()
	{
		base._Ready();
		_point = GetNode<Marker2D>("Point");
		_area = GetNode<Area2D>("Area");
		_canvasLayer = GetNode<CanvasLayer>("CanvasLayer");
		_area.BodyEntered += body =>
		{
			body.GlobalPosition = _point.GlobalPosition;
			MusicPlayer.Instance.PlaySfx("Win");
			MusicPlayer.Instance.CrossfadeBgm(_audioStream);
			_canvasLayer.Visible = true;
			var tween = CreateTween();
			tween.TweenProperty(this, "modulate:a", 0.2, 3);
			tween.TweenProperty(_image, "modulate:a", 1, 3);
			tween.TweenCallback(new Callable(this, "OnTweenFinished"));
		};
		foreach (var door in _doors)
		{
			foreach (var sensor in _sensors)
			{
				sensor.Activated += door.OnTriggerEntered;
				sensor.Deactivated += door.OnTriggerExited;
			}
		}
		
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	private void OnTweenFinished()
	{
		if (_sensors == null) return;
		foreach (var sensor in _sensors)
		{
			if (sensor != null)
				sensor.Visible = false;
		}
	}
}
