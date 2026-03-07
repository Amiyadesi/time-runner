using Godot;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 管理玩家运动录制，并在回溯结束后实例化 EchoBody。
/// 支持连续多次回溯，每次产生一个独立的 EchoBody，直到其被后续回溯推过出生时刻后自动消亡。
///
/// 典型流程：
///   1. 玩家探路 → StartRecording → TickRecording 收集帧
///   2. 玩家按下回溯 → StopRecording → 玩家时间轴倒退
///   3. 回溯结束 → PlayGhost → 生成 EchoBody，播放录制动作
///   4. 若再次回溯，已有 EchoBody 自动向后回溯；出生时刻之前则消亡
/// </summary>
[GlobalClass]
public partial class GhostReplayComponent : ComponentBase
{
	// ── 信号 ────────────────────────────────────────────────────────────────
	[Signal] public delegate void RecordingStartedEventHandler();
	[Signal] public delegate void RecordingStoppedEventHandler(int frameCount);
	[Signal] public delegate void PlaybackStartedEventHandler();
	[Signal] public delegate void PlaybackFinishedEventHandler();

	// ── 导出属性 ─────────────────────────────────────────────────────────────
	[Export] public int     RecordFps    { get; set; } = 20;
	[Export(PropertyHint.Range, "0,1,0.01")]
	 public float   GhostAlpha   { get; set; } = 0.35f;
	[Export] public Color   GhostColor   { get; set; } = new Color(0.5f, 0.8f, 1f, 0.35f);
	[Export] public bool    LoopPlayback { get; set; }
	[Export] public SpriteFrames GhostSpriteFrames { get; set; }
	/// <summary>EchoBody 预制场景；留空时自动加载默认路径。</summary>
	[Export] public PackedScene EchoBodyScene { get; set; }
	/// <summary>回声所在 Godot 组名（透传给 EchoBody）。</summary>
	[Export] public StringName GhostGroup { get; set; } = "ghost";
	/// <summary>回声碰撞层（0 = 继承玩家层）。</summary>
	[Export] public uint GhostCollisionLayer { get; set; } = 0;
	[Export] public uint GhostCollisionMask  { get; set; } = 0;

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
	private Sprite2D _ghostStaticSprite;
	private CharacterBody2D _ghostContainer;
	private CollisionShape2D _ghostCollision;
	private Tween _blinkTween;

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
		ConfigureGhostFromTarget();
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
		else
		{
			var sprite2D = _recordTarget.GetNodeOrNull<Sprite2D>("Body/Sprite2D");
			if (sprite2D != null)
			{
				frame.FrameIndex = sprite2D.Frame;
			}
		}

		_recordedFrames.Add(frame);
	}

		public void PlayGhost()
	{
		PlayGhost(_recordedFrames);
	}

	public void PlayGhost(IReadOnlyList<GhostFrame> frames)
	{
		_playbackData = new List<GhostFrame>();
		if (frames != null)
		{
			foreach (var f in frames)
				_playbackData.Add(new GhostFrame
				{
					Time = f.Time,
					Position = f.Position,
					Heading = f.Heading,
					Animation = f.Animation,
					FrameIndex = f.FrameIndex,
				});
		}
		NormalizePlaybackTimes(_playbackData);
		if (_playbackData.Count == 0)
		{
			GD.PushWarning("[GhostReplayComponent] 没有数据可回放");
			return;
		}

		_playbackTime = 0f;
		_playbackIndex = 0;
		_isPlaying = true;
		ShowGhost(true);
		StartBlinkTween();
		EmitSignal(SignalName.PlaybackStarted);
	}

	public void StopPlayback()
	{
		_isPlaying = false;
		StopBlinkTween();
		ShowGhost(false);
	}

	
	private void NormalizePlaybackTimes(List<GhostFrame> frames)
	{
		if (frames == null || frames.Count == 0)
			return;

		bool monotonic = true;
		for (int i = 1; i < frames.Count; i++)
		{
			if (frames[i].Time <= frames[i - 1].Time)
			{
				monotonic = false;
				break;
			}
		}
		if (monotonic)
			return;

		float dt = 1f / Mathf.Max(1, RecordFps);
		float t = 0f;
		for (int i = 0; i < frames.Count; i++)
		{
			frames[i].Time = t;
			t += dt;
		}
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

		if (_ghostSprite != null && _ghostSprite.Visible)
		{
			if (current.Animation != "" && _ghostSprite.Animation != current.Animation)
				_ghostSprite.Play(current.Animation);
			_ghostSprite.Frame = current.FrameIndex;
			_ghostSprite.FlipH = current.Heading < 0;
		}
		else if (_ghostStaticSprite != null && _ghostStaticSprite.Visible)
		{
			_ghostStaticSprite.Frame = current.FrameIndex;
			_ghostStaticSprite.Scale = new Vector2(current.Heading < 0 ? -1 : 1, 1);
		}
	}

	private void SetupGhostVisual()
	{
		_ghostContainer = new CharacterBody2D { Name = "Ghost" };
		AddChild(_ghostContainer);

		// 加入专属组，让机关可区分玩家与回声
		if (GhostGroup != "")
			_ghostContainer.AddToGroup(GhostGroup);

		_ghostCollision = new CollisionShape2D { Name = "CollisionShape2D" };
		_ghostContainer.AddChild(_ghostCollision);

		ShowGhost(false);
	}

	private void ShowGhost(bool show)
	{
		if (_ghostContainer != null)
		{
			_ghostContainer.ProcessMode = show ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
			_ghostContainer.Visible = show;
		}
	}

	private void ConfigureGhostFromTarget()
	{
		if (_recordTarget == null || _ghostContainer == null)
			return;

		_ghostContainer.CollisionLayer = GhostCollisionLayer != 0 ? GhostCollisionLayer : _recordTarget.CollisionLayer;
		_ghostContainer.CollisionMask = GhostCollisionMask != 0 ? GhostCollisionMask : _recordTarget.CollisionMask;
		_ghostContainer.GlobalPosition = _recordTarget.GlobalPosition;

		var targetShape = _recordTarget.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		if (targetShape != null && _ghostCollision != null)
			_ghostCollision.Shape = targetShape.Shape;

		// 娓呯悊鏃х殑绮剧伒鑺傜偣锛屼繚璇佷簩鑰呬负浜掓枼鍏崇郴
		if (_ghostSprite != null && IsInstanceValid(_ghostSprite))
		{
			_ghostSprite.QueueFree();
			_ghostSprite = null;
		}
		if (_ghostStaticSprite != null && IsInstanceValid(_ghostStaticSprite))
		{
			_ghostStaticSprite.QueueFree();
			_ghostStaticSprite = null;
		}

		var sourceAnim = _recordTarget.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D");
		var sourceSprite = _recordTarget.GetNodeOrNull<Sprite2D>("Body/Sprite2D");

		if (sourceAnim != null)
		{
			_ghostSprite = new AnimatedSprite2D { Name = "GhostAnimatedSprite" };
			_ghostSprite.SpriteFrames = sourceAnim.SpriteFrames;
			var c = GhostColor;
			c.A = GhostAlpha;
			_ghostSprite.Modulate = c;
			_ghostContainer.AddChild(_ghostSprite);
		}
		else if (sourceSprite != null)
		{
			_ghostStaticSprite = new Sprite2D { Name = "GhostSprite2D" };
			_ghostStaticSprite.Texture = sourceSprite.Texture;
			_ghostStaticSprite.Hframes = sourceSprite.Hframes;
			_ghostStaticSprite.Vframes = sourceSprite.Vframes;

			var c = GhostColor;
			c.A = GhostAlpha;
			_ghostStaticSprite.Modulate = c;
			_ghostContainer.AddChild(_ghostStaticSprite);
		}
	}

	private void StartBlinkTween()
	{
		if (_ghostContainer == null) return;

		if (_blinkTween != null && GodotObject.IsInstanceValid(_blinkTween))
			_blinkTween.Kill();

		Node2D target = null;
		if (_ghostSprite != null && _ghostSprite.Visible)
			target = _ghostSprite;
		else if (_ghostStaticSprite != null && _ghostStaticSprite.Visible)
			target = _ghostStaticSprite;

		if (target == null) return;

		var color = target.Modulate;
		color.A = 0.9f;
		target.Modulate = color;

		_blinkTween = CreateTween();
		// loop indefinitely while ghost is playing (use -1 for infinite loops)
		_blinkTween.SetLoops(-1);
		_blinkTween.TweenProperty(target, "modulate:a", 0.6f, 0.5f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
		_blinkTween.TweenProperty(target, "modulate:a", 0.9f, 0.5f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
	}

	private void StopBlinkTween()
	{
		if (_blinkTween != null && GodotObject.IsInstanceValid(_blinkTween))
		{
			_blinkTween.Kill();
			_blinkTween = null;
		}
	}

	public float GetRecordedDuration()
	{
		if (_recordedFrames.Count == 0)
			return 0f;
		return _recordedFrames[^1].Time;
	}

	public bool IsRecording => _isRecording;
	public bool IsPlaying => _isPlaying;
}


