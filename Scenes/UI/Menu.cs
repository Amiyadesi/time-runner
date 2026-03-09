using Godot;
using System.Collections.Generic;
using SaveSystem;

public partial class Menu : Control, ISaveable
{
	public string NodeUuid => "Menu";

	[Export] private Button _startButton;
	[Export] private Button _exitButton;
	[Export] private PackedScene _transition_scene;

	/// <summary>
	/// true = 玩家从未完整走过一遍主线流程，应直接进入关卡管理器。
	/// false = 玩家已游玩过，显示选关页面。
	/// </summary>
	private bool FirstGame = true;

	public override void _Ready()
	{
		_startButton.Pressed += OnStartButtonPressed;
		_exitButton.Pressed += () => GetTree().Quit();
		MusicPlayer.Instance.PlayBgm();

		// 尝试读取存档，还原 FirstGame 标志
		var saveManager = GetNode<SaveManager>("/root/SaveManager");
		if (saveManager.HasSave())
		{
			saveManager.Register(this); // 注册后 LoadGame 会自动调用 ApplySaveData
			saveManager.LoadGame();
		}
		// 无存档时 FirstGame 保持默认值 true
	}

	private void OnStartButtonPressed()
	{
		if (FirstGame)
		{
			// 第一次游玩：使用过渡场景进入关卡管理器
			var transition = _transition_scene.Instantiate<Transition>();
			transition.mode = Transition.Mode.SEND;
			AddChild(transition);
			transition.Start("res://Scenes/Game/level_manager.tscn");
		}
		else
		{
			// 非第一次：进入选关页面
			Node guitransitions = GetTree().Root.GetNode("GuiTransitions");
			guitransitions.Call("go_to", "ChosenLevels");
		}
	}

	// ──────── ISaveable ────────

	public Dictionary<string, Variant> GetSaveData()
	{
		return new Dictionary<string, Variant>
		{
			["first_game"] = FirstGame
		};
	}

	public void ApplySaveData(Dictionary<string, Variant> data)
	{
		if (data != null && data.TryGetValue("first_game", out var v))
		{
			FirstGame = v.AsBool();
		}
	}
}
