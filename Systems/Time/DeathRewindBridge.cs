using Godot;
using Components;

/// <summary>
/// 死亡回溯桥接器：死亡时冻结游戏 + 停止回声录制，
/// 迫使玩家主动使用"回溯"能力回到死亡前，以此解冻游戏。
///
/// 设计意图：
///   - 死亡不再是"传送回出生点"，而是"必须用回溯否则卡在死亡时刻"
///   - 因此关卡可以设计成"玩家必须先死一次，然后踩着回声（过去的自己）通过障碍"
///   - 例如：超长刺墙 → 死亡 → 回溯 → 回声沿伸到刺墙里 → 踩着回声飞跃刺墙
///
/// 挂载位置：Player 节点（与 CharacterBody2D 同节点或子节点）
///
/// 依赖（自动查找，无需手动指定）：
///   HealthComponent、TimeRewindComponent、EchoDirector、TimeAbilityComponent
/// </summary>
[GlobalClass]
public partial class DeathRewindBridge : ComponentBase
{

	/// <summary>死亡后显示的提示文字（HUD 上方）</summary>
	[Export] public string DeathHintText { get; set; } = "回溯以逃脱死亡";

	private HealthComponent _health;
	private TimeRewindComponent _rewind;
	private EchoDirector _ghost;
	private TimeAbilityComponent _ability;

	private bool _inDeathState;

	// HUD 提示标签（运行时动态创建）
	private Label _hintLabel;

	public bool IsInDeathState => _inDeathState;

	public override void _Ready()
	{
		CallDeferred(MethodName.ConnectComponents);
	}

	private void ConnectComponents()
	{
		var root = Owner ?? GetParent();

		_health = FindDeep<HealthComponent>(root);
		_rewind = FindDeep<TimeRewindComponent>(root);
		_ghost = FindDeep<EchoDirector>(root);
		_ability = FindDeep<TimeAbilityComponent>(root);

		if (_health == null)
		{
			GD.PushWarning("[DeathRewindBridge] 找不到 HealthComponent");
			return;
		}
		if (_rewind == null)
		{
			GD.PushWarning("[DeathRewindBridge] 找不到 TimeRewindComponent");
			return;
		}

		_health.Died += OnDied;
		_health.HealthChanged += OnHealthRestored;
		_rewind.RewindEnded += OnRewindEnded;

		BuildHintLabel();
	}

	// ── 死亡处理 ────────────────────────────────────────────────────────────

	private void OnDied()
	{
		if (!Enabled || _inDeathState) return;

		_inDeathState = true;

		// 停止正在录制的回声
		if (_ghost != null && _ghost.IsRecording)
			_ghost.StopRecording();

		// 冻结时间（玩家因 TimeImmune=true 仍可操作回溯）
		var tc = TimeController.Instance;
		if (tc != null)
			tc.SetTimeFreeze(true);

		// 禁用伤害防止二次死亡
		if (_health != null)
			_health.Enabled = false;

		ShowHint(true);

		GameEvents.EmitPlayerDied(); // 通知其他组件（如 TimeRewindComponent）停止录制
		GD.Print("[DeathRewindBridge] 死亡 → 游戏冻结，等待玩家回溯");
	}

	// ── 回溯结束后检测血量是否已恢复 ──────────────────────────────────────

	private void OnRewindEnded()
	{
		if (!_inDeathState) return;

		// 回溯结束时不再强制修改血量，让健康组件自身的恢复逻辑决定状态。
		// 只要玩家不再处于“死亡”状态，即可退出死亡流程。
		if (_health != null && _health.CurrentHealth > 0f)
			CallDeferred(MethodName.ExitDeathState);
	}

	private void OnHealthRestored(float _percent)
	{
		// 保留：外部途径（如水晶）回血时如果还在死亡状态也可解冻
		if (_inDeathState && _health != null && _health.CurrentHealth > 0f)
			CallDeferred(MethodName.ExitDeathState);
	}

	private void ExitDeathState()
	{
		if (!_inDeathState) return;
		_inDeathState = false;

		// 恢复时间
		var tc = TimeController.Instance;
		if (tc != null)
			tc.SetTimeFreeze(false);

		// 重新启用伤害
		if (_health != null)
			_health.Enabled = true;

		ShowHint(false);

		GameEvents.EmitPlayerRespawned(); // 通知录制可以恢复
		GD.Print("[DeathRewindBridge] 血量恢复 → 游戏解冻");
	}

	// ── HUD 提示 ─────────────────────────────────────────────────────────────

	private void BuildHintLabel()
	{
		// 挂到最近的 CanvasLayer（玩家 UI 层）
		var canvas = FindDeep<CanvasLayer>(Owner ?? GetParent());
		if (canvas == null) return;

		_hintLabel = new Label
		{
			Text = DeathHintText,
			Visible = false,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_hintLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
		_hintLabel.OffsetTop = 60;
		_hintLabel.OffsetBottom = 90;
		_hintLabel.OffsetLeft = -150;
		_hintLabel.OffsetRight = 150;
		_hintLabel.AddThemeFontSizeOverride("font_size", 14);
		_hintLabel.AddThemeColorOverride("font_color", new Color(1f, 0.35f, 0.35f));
		canvas.AddChild(_hintLabel);
	}

	private void ShowHint(bool show)
	{
		if (_hintLabel == null) return;
		_hintLabel.Visible = show;

		if (show)
		{
			// 闪烁效果
			var tween = _hintLabel.CreateTween();
			tween.SetLoops(-1);
			tween.TweenProperty(_hintLabel, "modulate:a", 0.3f, 0.5f);
			tween.TweenProperty(_hintLabel, "modulate:a", 1.0f, 0.5f);
		}
	}

	// ── 死亡状态下通过重开键退出 ─────────────────────────────────────────────

	/// <summary>
	/// 死亡冻结期间场景树暂停，但玩家节点因 TimeImmune 保持 Always 处理模式，
	/// 因此 _UnhandledInput 仍能收到按键，用以处理重开关卡。
	/// </summary>
	public override void _UnhandledInput(InputEvent @event)
	{
		if (!_inDeathState) return;
		if (@event.IsActionPressed("relode"))
		{
			GetViewport().SetInputAsHandled();
			CallDeferred(MethodName.RestartFromDeathState);
		}
	}

	private void RestartFromDeathState()
	{
		if (!_inDeathState) return;
		_inDeathState = false;

		// 解冻，确保新关卡初始化不受暂停状态影响
		TimeController.Instance?.SetTimeFreeze(false);

		ShowHint(false);

		var baseLevel = FindBaseLevel();
		baseLevel?.LevelManager?.RestartLevel();
	}

	/// <summary>沿父节点链向上查找 BaseLevel。</summary>
	private BaseLevel FindBaseLevel()
	{
		Node n = GetParent();
		while (n != null)
		{
			if (n is BaseLevel bl) return bl;
			n = n.GetParent();
		}
		return null;
	}

}
