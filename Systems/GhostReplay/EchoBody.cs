using Godot;
using System.Collections.Generic;
using Components;

/// <summary>
/// 独立回声实体，拥有自己的时间轴（生命周期）。
///
/// 生命周期规则：
///   - 由 EchoDirector 在"回溯结束"时实例化并初始化。
///   - 正常游戏：时间轴向前推进，播放玩家录制的运动帧；到达末尾后消亡。
///   - 全局回溯中（TimeRewindComponent.GlobalIsRewinding）：时间轴向后推进；
///     当时间轴回溯到 0 之前（出生之前），回声消亡。
///
/// 因此玩家可以连续多次回溯，每次都会产生一个新回声，
/// 旧回声在本次回溯中也会同步向后，若被推过出生时刻则消失。
///
/// 挂载方式：EchoBody.tscn（CharacterBody2D），由 GhostReplayComponent 实例化。
/// </summary>
[GlobalClass]
public partial class EchoBody : CharacterBody2D
{
	// ── 信号 ────────────────────────────────────────────────────────────────
	/// <summary>回声消亡时触发（播放完毕 或 被回溯过出生时刻）。</summary>
	[Signal] public delegate void EchoDiedEventHandler();

	// ── 外观导出 ─────────────────────────────────────────────────────────────
	/// <summary>加入的 Godot 组名；机关用 IsInGroup 区分回声与玩家。</summary>
	[Export] public StringName EchoGroup { get; set; } = "ghost";
	[Export] public Color EchoColor { get; set; } = new Color(0.5f, 0.8f, 1f, 0.35f);
	[Export] public float EchoAlpha { get; set; } = 0.35f;
	[Export] public bool LoopPlayback { get; set; } = false;
	/// <summary>回溯期间时间轴后退速率的倍率（对应 TimeRewindComponent.RewindSpeed）。</summary>
	[Export] public float RewindSpeed { get; set; } = 1.5f;
	[Export] public bool EnableRewinding { get; set;}
	
	[ExportGroup("死亡固化")]
	/// <summary>true 时，回声碰到危险物体后不消失而是变成固体障碍物</summary>
	[Export] public bool EnableDeathSolidify { get; set; } = false;
	[Export] public Color SolidifyColor { get; set; } = new Color(0.55f, 0.55f, 0.6f, 1f);
	/// <summary>固化后作为“可踩平台”所在的碰撞层；默认 1 = terrain。</summary>
	[Export(PropertyHint.Layers2DPhysics)] public uint SolidifiedCollisionLayer { get; set; } = 1;
	/// <summary>固化后平台主动检测谁；通常 0 即可，由玩家的 mask 去命中它。</summary>
	[Export(PropertyHint.Layers2DPhysics)] public uint SolidifiedCollisionMask { get; set; } = 0;
	/// <summary>危险检测砍码（设为危险物体所在的碰撞层），0 表示不自动检测</summary>
	[Export(PropertyHint.Layers2DPhysics)] public uint HazardDetectMask { get; set; } = 0;
	// ── 私有状态 ─────────────────────────────────────────────────────────────
	private List<EchoDirector.RecordFrame> _frames = new();
	private float _playbackTime;
	private float _totalDuration;
	private int   _playbackIndex;
	private bool  _alive;
	private bool  _dormant;
	private bool  _solidified;

	// 保存初始碰撞层/掩码，用于固化恢复
	private uint _origLayer;
	private uint _origMask;

	// ── 视觉节点 ─────────────────────────────────────────────────────
	private AnimatedSprite2D _animSprite;
	private Sprite2D         _staticSprite;
	private CollisionShape2D _collision;
	private Tween            _blinkTween;
	private Area2D           _hazardSensor;

	// ── 公开属性 ─────────────────────────────────────────────────────────────
	/// <summary>回声实例是否仍在播放生命周期内（未被 Die/Kill）。</summary>
	public bool IsAlive => _alive;

	/// <summary>回声当前是否处于休眠/未激活状态。
	/// 休眠期间实体隐藏并禁用碰撞，通常发生在全局回溯时被推到出生前。
	/// 注意：即使未激活，回声仍然可能存活于场景中。</summary>
	public bool IsDormant => _dormant;

	/// <summary>表示回声是否处于“可见且活动”的状态。</summary>
	public bool IsActiveEcho => _alive && !_dormant;

	// ────────────────────────────────────────────────────────────────────────
	// 初始化（由 GhostReplayComponent 在 AddChild 后调用）
	// ────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// 初始化回声：传入录制帧与视觉配置。
	/// 必须在节点加入场景树（AddChild 之后）调用。
	/// </summary>
	public void Initialize(
		IReadOnlyList<EchoDirector.RecordFrame> frames,
		SpriteFrames spriteFrames,
		Texture2D staticTexture,
		int hframes = 1,
		int vframes = 1,
		uint collisionLayer = 0,
		uint collisionMask  = 0,
		Shape2D collisionShape = null)
	{
		// 复制帧数据
		_frames.Clear();
		if (frames != null)
		{
			foreach (var f in frames)
				_frames.Add(new EchoDirector.RecordFrame
				{
					Time       = f.Time,
					Position   = f.Position,
					Heading    = f.Heading,
					Animation  = f.Animation,
					FrameIndex = f.FrameIndex,
					ForceSolidify = f.ForceSolidify,
				});
		}
		NormalizeFrameTimes(_frames);
		_totalDuration = _frames.Count > 0 ? _frames[^1].Time : 0f;

		// 初始位置
		if (_frames.Count > 0)
			GlobalPosition = _frames[0].Position;

		// 碰撞层/掩码，并记录初始值
		if (collisionLayer != 0)
		{
			CollisionLayer = collisionLayer;
			_origLayer = collisionLayer;
		}
		else
		{
			_origLayer = CollisionLayer;
		}
		if (collisionMask != 0)
		{
			CollisionMask = collisionMask;
			_origMask = collisionMask;
		}
		else
		{
			_origMask = CollisionMask;
		}

		// 碰撞形状
		_collision = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		// 若之前未记录；确保已经保存原始层/掩码
		_origLayer = CollisionLayer;
		_origMask = CollisionMask;
		if (_collision != null && collisionShape != null)
			_collision.Shape = collisionShape;

		// 危险检测传感器（EnableDeathSolidify 且 HazardDetectMask != 0 时启用）
		if (EnableDeathSolidify && HazardDetectMask != 0)
			BuildHazardSensor(collisionShape);

		// 可见外观
		BuildVisual(spriteFrames, staticTexture, hframes, vframes);

		_playbackTime  = 0f;
		_playbackIndex = 0;
		_alive         = _totalDuration > 0f;

		if (!_alive)
			GD.PushWarning("[EchoBody] 收到的帧数为 0，回声立即消亡。");
	}

	// ────────────────────────────────────────────────────────────────────────
	// Godot 生命周期
	// ────────────────────────────────────────────────────────────────────────

	public override void _Ready()
	{
		if (EchoGroup != "")
			AddToGroup(EchoGroup);
	}

	public override void _Process(double delta)
	{
		if (!_alive) return;

		float dt = (float)delta;

		if (TimeRewindComponent.IsGlobalRewind && EnableRewinding)
			TickRewind(dt);
		else
			TickForward(dt);
	}

	// ────────────────────────────────────────────────────────────────────────
	// 时间轴推进
	// ────────────────────────────────────────────────────────────────────────

	private void TickForward(float dt)
	{
		_playbackTime += dt;

		// T<0：出生前，保持休眠
		if (_playbackTime < 0f)
		{
			SetDormant(true);
			return;
		}

		// T 刚从负数回到 ≥0：从出生帧复现
		if (_dormant)
		{
			_playbackTime  = 0f;
			_playbackIndex = 0;
			SetDormant(false);
		}

		if (_playbackTime >= _totalDuration)
		{
			if (LoopPlayback)
			{
				_playbackTime  = Mathf.PosMod(_playbackTime, Mathf.Max(_totalDuration, 0.0001f));
				_playbackIndex = 0;
			}
			else
			{
				_playbackTime = _totalDuration;
				UpdateFrame(_playbackTime);
				if (!_solidified)
					Die();
				return;
			}
		}

		UpdateFrame(_playbackTime);
	}

	/// <summary>全局回溯时，将回声时间轴向后推。T&lt;0 则进入休眠（而非销毁），等待玩家再次向前推动时间轴复现。</summary>
	private void TickRewind(float dt)
	{
		_playbackTime -= dt * RewindSpeed;

		if (_playbackTime < 0f)
		{
			// 进入休眠：隐藏、关碰撞，但保留实例
			SetDormant(true);
			_playbackIndex = 0;
			return;
		}

		// 回溯中解除休眠（从负数被推回正数时）
		if (_dormant) SetDormant(false);

		// 从右向左重新找到当前帧索引
		if (_playbackIndex > 0 && _frames[_playbackIndex].Time > _playbackTime)
			_playbackIndex = Mathf.Max(0, _playbackIndex - 1);

		UpdateFrame(_playbackTime);
	}

	/// <summary>根据 playbackTime 插值并更新位置 + 精灵。</summary>
	private void UpdateFrame(float t)
	{
		if (_frames.Count == 0) return;

		// 重新定位帧索引（向前搜索）
		while (_playbackIndex < _frames.Count - 1 && _frames[_playbackIndex + 1].Time <= t)
			_playbackIndex++;
		// 防止越界
		if (_playbackIndex >= _frames.Count)
			_playbackIndex = _frames.Count - 1;

		var cur  = _frames[_playbackIndex];
		var next = _frames[Mathf.Min(_playbackIndex + 1, _frames.Count - 1)];

		if (cur.ForceSolidify && EnableDeathSolidify && !_solidified)
		{
			Solidify();
			return;
		}

		float span  = Mathf.Max(next.Time - cur.Time, 0.0001f);
		float frac  = Mathf.Clamp((t - cur.Time) / span, 0f, 1f);

		GlobalPosition = cur.Position.Lerp(next.Position, frac);

		if (_animSprite != null && _animSprite.Visible)
		{
			if (cur.Animation != "" && _animSprite.Animation != cur.Animation)
				_animSprite.Play(cur.Animation);
			_animSprite.Frame = cur.FrameIndex;
			_animSprite.FlipH = cur.Heading < 0;
		}
		else if (_staticSprite != null && _staticSprite.Visible)
		{
			_staticSprite.Frame = cur.FrameIndex;
			_staticSprite.Scale = new Vector2(cur.Heading < 0 ? -1 : 1, 1);
		}
	}

	// ────────────────────────────────────────────────────────────────────────
	// 消亡
	// ────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// 休眠状态切换：dormant=true 时隐藏并禁用碰撞，false 时恢复。
	/// </summary>
	private void SetDormant(bool dormant)
	{
		if (_dormant == dormant) return;
		_dormant = dormant;
		Visible  = !dormant;
		if (_collision != null) _collision.Disabled = dormant;
		if (dormant)
			StopBlink();
		else
		{
			// 恢复时重新启动闪烁
			Node2D target = _animSprite != null ? (Node2D)_animSprite : (Node2D)_staticSprite;
			if (target != null) StartBlink(target);
		}
	}

	private void Die()
	{

		QueueFree();

	}

	/// <summary>外部强制立即销毁（如关卡重置）。</summary>
	public void Kill() => Die();

	/// <summary>
	/// 回声死亡固化：停止回放、保持可见，并转为静态实体（不销毁）。
	/// </summary>
	public void Solidify()
	{
		if (_solidified || !_alive) return;

		_solidified = true;
		_alive = false;
		_dormant = false;

		// 危险检测回调通常发生在物理回调期间，这里只做状态标记；
		// 真正的碰撞/处理模式切换延迟到安全时机执行。
		CallDeferred(nameof(ApplySolidifyState));
	}

	private void ApplySolidifyState()
	{
		if (!IsInsideTree()) return;

		Visible = true;
		StopBlink();

		// 固化后明确转成“平台/地形”层，而不是继续保留 echo/player 层。
		uint finalLayer = SolidifiedCollisionLayer != 0 ? SolidifiedCollisionLayer : 1u;
		uint finalMask  = SolidifiedCollisionMask;
		SetDeferred("collision_layer", finalLayer);
		SetDeferred("collision_mask", finalMask);

		if (_collision != null)
			_collision.SetDeferred("disabled", false);

		if (_hazardSensor != null)
		{
			_hazardSensor.SetDeferred("monitoring", false);
			_hazardSensor.SetDeferred("monitorable", false);
			_hazardSensor.CallDeferred("queue_free");
			_hazardSensor = null;
		}

		if (_animSprite != null)
		{
			_animSprite.Stop();
			_animSprite.Modulate = SolidifyColor;
		}
		if (_staticSprite != null)
			_staticSprite.Modulate = SolidifyColor;
		Modulate = new Color(1f, 1f, 1f);
	}

	// ────────────────────────────────────────────────────────────────────────
	// 危险传感器
	// ────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// 如果 EnableDeathSolidify 且 HazardDetectMask != 0，在 EchoBody 上挂载一个 Area2D 子节点。
	/// 刺等危险物为 Area2D，监听 AreaEntered 信号即可触发固化。
	/// </summary>
	private void BuildHazardSensor(Shape2D shape)
	{
		_hazardSensor = new Area2D
		{
			Name           = "HazardSensor",
			CollisionLayer = 0,
			CollisionMask  = HazardDetectMask,
			Monitoring     = true,
			Monitorable    = false,
		};
		if (shape != null)
		{
			var cs = new CollisionShape2D { Shape = shape };
			_hazardSensor.AddChild(cs);
		}
		AddChild(_hazardSensor);

		// 危险物为 Area2D（如刺）→ AreaEntered
		_hazardSensor.AreaEntered += _ =>
		{
			if (_alive && !_solidified) Solidify();
		};
		// 危险物为 StaticBody2D / RigidBody2D → BodyEntered
		_hazardSensor.BodyEntered += _ =>
		{
			if (_alive && !_solidified) Solidify();
		};
	}

	// ────────────────────────────────────────────────────────────────────────
	// 视觉构建
	// ────────────────────────────────────────────────────────────────────────

	private void BuildVisual(SpriteFrames spriteFrames, Texture2D staticTexture, int hframes, int vframes)
	{
		// 清理旧精灵
		if (_animSprite   != null && IsInstanceValid(_animSprite))   { _animSprite.QueueFree();   _animSprite   = null; }
		if (_staticSprite != null && IsInstanceValid(_staticSprite)) { _staticSprite.QueueFree(); _staticSprite = null; }

		var c = EchoColor; c.A = EchoAlpha;

		if (spriteFrames != null)
		{
			_animSprite = new AnimatedSprite2D { Name = "EchoAnimSprite" };
			_animSprite.SpriteFrames = spriteFrames;
			_animSprite.Modulate     = c;
			AddChild(_animSprite);
			StartBlink(_animSprite);
		}
		else if (staticTexture != null)
		{
			_staticSprite = new Sprite2D { Name = "EchoSprite2D" };
			_staticSprite.Texture  = staticTexture;
			_staticSprite.Hframes  = hframes;
			_staticSprite.Vframes  = vframes;
			_staticSprite.Modulate = c;
			AddChild(_staticSprite);
			StartBlink(_staticSprite);
		}
	}

	private void StartBlink(Node2D target)
	{
		StopBlink();
		_blinkTween = CreateTween().SetLoops(-1);
		_blinkTween
			.TweenProperty(target, "modulate:a", EchoAlpha * 0.55f, 0.5f)
			.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		_blinkTween
			.TweenProperty(target, "modulate:a", EchoAlpha, 0.5f)
			.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
	}

	private void StopBlink()
	{
		if (_blinkTween != null && IsInstanceValid(_blinkTween))
		{
			_blinkTween.Kill();
			_blinkTween = null;
		}
	}

	// ────────────────────────────────────────────────────────────────────────
	// 工具
	// ────────────────────────────────────────────────────────────────────────

	/// <summary>将帧序列的时间轴重新归一化为严格单调递增。</summary>
	private static void NormalizeFrameTimes(List<EchoDirector.RecordFrame> frames)
	{
		if (frames == null || frames.Count == 0) return;

		bool ok = true;
		for (int i = 1; i < frames.Count; i++)
			if (frames[i].Time <= frames[i - 1].Time) { ok = false; break; }
		if (ok) return;

		float dt = 1f / 20f;
		float t  = 0f;
		for (int i = 0; i < frames.Count; i++) { frames[i].Time = t; t += dt; }
	}
}
