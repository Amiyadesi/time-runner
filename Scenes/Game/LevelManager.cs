using Godot;
using System.Collections.Generic;
using SaveSystem;

public partial class LevelManager : Node2D, ISaveable
{
	private const string LevelPath = "res://Scenes/Game/Levels";

	[Export] public int level = 1;

	// Transition support
	[Export] public bool UseTransition { get; set; } = true;
	[Export] public string TransitionScenePath { get; set; } = "res://Scenes/UI/UIorgan/Transition/TransitionScene.tscn";
	private Node _activeTransition;
	private int _pendingLevel = -1;

	[Export] private BaseLevel _currentLevel;
	private static readonly Dictionary<string, PackedScene> _levelCache = new();

	public string NodeUuid => "level_manager";

	public override void _Ready()
	{
		var saveManager = GetNodeOrNull<SaveManager>("/root/SaveManager");
		saveManager?.Register(this);

		if (saveManager != null && saveManager.HasSave())
		{
			saveManager.LoadGame();
		}
		else
		{
			LoadCurrentLevel();
		}
	}

	private void LoadCurrentLevel()
	{
		UnloadCurrentLevel();

		var scene = GetLevelScene(level);
		if (scene == null)
		{
			GD.PushError($"[LevelManager] 无法加载关卡: level_{level}.tscn");
			return;
		}

		var instance = scene.Instantiate<BaseLevel>();
		instance.levelManager = this;
		AddChild(instance);
		_currentLevel = instance;
	}

	private void UnloadCurrentLevel()
	{
		if (_currentLevel != null && IsInstanceValid(_currentLevel))
		{
			_currentLevel.QueueFree();
			_currentLevel = null;
		}
	}
	
	public void NextLevel()
	{
		StartLevelTransition(level + 1);
	}

	public void StartLevelTransition(int targetLevel)
	{
		// if transition disabled or transition scene missing, fall back to immediate load
		if (!UseTransition)
		{
			level = targetLevel;
			LoadCurrentLevel();
			return;
		}

		var transitionPacked = ResourceLoader.Load<PackedScene>(TransitionScenePath);
		if (transitionPacked == null)
		{
			GD.PushWarning($"[LevelManager] 找不到过渡场景: {TransitionScenePath} — 直接加载关卡");
			level = targetLevel;
			LoadCurrentLevel();
			return;
		}

		// verify target level exists before showing transition
		var targetScenePath = $"{LevelPath}/level_{targetLevel}.tscn";
		var targetPacked = ResourceLoader.Load<PackedScene>(targetScenePath);
		if (targetPacked == null)
		{
			GD.PushError($"[LevelManager] 无法加载目标关卡：{targetScenePath}");
			return;
		}

		_pendingLevel = targetLevel;

		_activeTransition = transitionPacked.Instantiate();
		// tell transition to operate in-stage (emit transition_end instead of changing whole scene)
		_activeTransition.Set("is_stage_transition", true);
		_activeTransition.Set("next_scene_path", targetScenePath);

		_activeTransition.Connect("transition_end", new Callable(this, nameof(OnTransitionEnd)));

		// add to scene root so UI overlay renders correctly
		GetTree().Root.AddChild(_activeTransition);
	}

	private void OnTransitionEnd(PackedScene nextPackedVar)
	{
		// finalize pending level (prefer pendingLevel if available)
		int loadLevel = _pendingLevel > 0 ? _pendingLevel : level + 1;
		_pendingLevel = -1;

		// remove current and instantiate the new level
		UnloadCurrentLevel();

		PackedScene scene = nextPackedVar != null ? nextPackedVar : GetLevelScene(loadLevel);

		if (scene == null)
		{
			GD.PushError($"[LevelManager] 无法在过渡后加载关卡 {loadLevel}");
		}
		else
		{
			var instance = scene.Instantiate<BaseLevel>();
			instance.levelManager = this;
			AddChild(instance);
			_currentLevel = instance;
			level = loadLevel;
		}

		// remove overlay
		if (_activeTransition != null && IsInstanceValid(_activeTransition))
	{
		_activeTransition.QueueFree();
		_activeTransition = null;
		}
	}

	private static PackedScene GetLevelScene(int lvl)
	{
		var path = $"{LevelPath}/level_{lvl}.tscn";
		if (_levelCache.TryGetValue(path, out var cached) && cached != null)
			return cached;

		var scene = ResourceLoader.Load<PackedScene>(path);
		if (scene != null)
			_levelCache[path] = scene;
		return scene;
	}

	public Dictionary<string, Variant> GetSaveData()
	{
		return new Dictionary<string, Variant>
		{
			["level"] = level,
		};
	}

	public void ApplySaveData(Dictionary<string, Variant> data)
	{
		if (data != null && data.TryGetValue("level", out var v))
		{
			level = v.AsInt32();
		}
		LoadCurrentLevel();
	}
}
