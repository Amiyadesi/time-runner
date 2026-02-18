using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class GhostReplayComponent : Node2D
{
	[Signal] public delegate void RecordingStartedEventHandler();
	[Signal] public delegate void RecordingStoppedEventHandler(int frameCount);
	[Signal] public delegate void PlaybackStartedEventHandler();
	[Signal] public delegate void PlaybackFinishedEventHandler();

	[Export] public int RecordFps { get; set; } = 20;
	[Export(PropertyHint.Range, "0,1,0.01")] public float GhostAlpha { get; set; } = 0.35f;
	[Export] public Color GhostColor { get; set; } = new Color(0.5f, 0.8f, 1f, 0.35f);
	[Export] public bool LoopPlayback { get; set; }
	[Export] public SpriteFrames GhostSpriteFrames { get; set; }

	public class GhostFrame
	{
		public float Time;
		public Vector2 Position;
		public int Heading = 1;
		public StringName Animation = "";
		public int FrameIndex;
	}

	private readonly List<GhostFrame> _recordedFrames = new();
	private bool _isRecording;
	private float _recordTimer;
	private float _recordInterval;
	private float _recordElapsed;
	private CharacterBody2D _recordTarget;

	private bool _isPlaying;
	private float _playbackTime;
	private int _playbackIndex;
	private List<GhostFrame> _playbackData = new();

	private AnimatedSprite2D _ghostSprite;
	private Node2D _ghostContainer;

	public override void _Ready()
	{
		_recordInterval = 1f / Mathf.Max(1, RecordFps);
		SetupGhostVisual();
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		if (_isRecording) TickRecording(dt);
		else if (_isPlaying) TickPlayback(dt);
	}

	public void StartRecording(CharacterBody2D target)
	{
		_recordTarget = target;
		_recordedFrames.Clear();
		_recordTimer = 0f;
		_recordElapsed = 0f;
		_isRecording = true;
		EmitSignal(SignalName.RecordingStarted);
	}

	public void StopRecording()
	{
		if (!_isRecording) return;
		_isRecording = false;
		_recordTarget = null;
		EmitSignal(SignalName.RecordingStopped, _recordedFrames.Count);
	}

	private void TickRecording(float delta)
	{
		if (!GodotObject.IsInstanceValid(_recordTarget))
		{
			StopRecording();
			return;
		}

		_recordElapsed += delta;
		_recordTimer += delta;
		if (_recordTimer < _recordInterval) return;
		_recordTimer -= _recordInterval;

		var frame = new GhostFrame
		{
			Time = _recordElapsed,
			Position = _recordTarget.GlobalPosition,
			Heading = _recordTarget.Get("heading").VariantType != Variant.Type.Nil && _recordTarget.Get("heading").AsInt32() < 0 ? -1 : 1,
		};

		var animSprite = _recordTarget.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D");
		if (animSprite != null)
		{
			frame.Animation = animSprite.Animation;
			frame.FrameIndex = animSprite.Frame;
		}

		_recordedFrames.Add(frame);
	}

	public void PlayGhost()
	{
		_playbackData = new List<GhostFrame>(_recordedFrames);
		if (_playbackData.Count == 0)
		{
			GD.PushWarning("[GhostReplayComponent] 没有数据可回放");
			return;
		}

		_playbackTime = 0f;
		_playbackIndex = 0;
		_isPlaying = true;
		ShowGhost(true);
		EmitSignal(SignalName.PlaybackStarted);
	}

	public void StopPlayback()
	{
		_isPlaying = false;
		ShowGhost(false);
	}

	private void TickPlayback(float delta)
	{
		if (_playbackData.Count == 0) return;
		_playbackTime += delta;
		float totalTime = _playbackData[^1].Time;

		if (_playbackTime >= totalTime)
		{
			if (LoopPlayback)
			{
				_playbackTime = Mathf.PosMod(_playbackTime, Mathf.Max(totalTime, 0.0001f));
				_playbackIndex = 0;
			}
			else
			{
				_isPlaying = false;
				ShowGhost(false);
				EmitSignal(SignalName.PlaybackFinished);
				return;
			}
		}

		while (_playbackIndex < _playbackData.Count - 1 && _playbackData[_playbackIndex + 1].Time < _playbackTime)
			_playbackIndex++;

		var current = _playbackData[_playbackIndex];
		var next = _playbackData[Mathf.Min(_playbackIndex + 1, _playbackData.Count - 1)];
		float span = Mathf.Max(next.Time - current.Time, 0.0001f);
		float t = Mathf.Clamp((_playbackTime - current.Time) / span, 0f, 1f);

		if (_ghostContainer != null)
			_ghostContainer.GlobalPosition = current.Position.Lerp(next.Position, t);

		if (_ghostSprite != null)
		{
			if (current.Animation != "" && _ghostSprite.Animation != current.Animation)
				_ghostSprite.Play(current.Animation);
			_ghostSprite.Frame = current.FrameIndex;
			_ghostSprite.FlipH = current.Heading < 0;
		}
	}

	private void SetupGhostVisual()
	{
		_ghostContainer = new Node2D { Name = "Ghost" };
		AddChild(_ghostContainer);

		_ghostSprite = new AnimatedSprite2D { Name = "GhostSprite" };
		_ghostSprite.Modulate = GhostColor;
		_ghostSprite.Modulate = new Color(_ghostSprite.Modulate.R, _ghostSprite.Modulate.G, _ghostSprite.Modulate.B, GhostAlpha);
		if (GhostSpriteFrames != null)
			_ghostSprite.SpriteFrames = GhostSpriteFrames;

		_ghostContainer.AddChild(_ghostSprite);
		ShowGhost(false);
	}

	private void ShowGhost(bool show)
	{
		if (_ghostContainer != null)
			_ghostContainer.Visible = show;
	}
}
