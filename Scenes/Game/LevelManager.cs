using System;
using Godot;
using System.Collections.Generic;
using SaveSystem;

public partial class LevelManager : Node2D, ISaveable
{
	private const string LevelPath = "res://Scenes/Game/Levels";
	
	public event Action LevelEntered;

	[Export] public int level = 1;

	// Transition support
	[Export] public bool UseTransition { get; set; } = true;
	[Export] public PackedScene TransitionScenePacked { get; set; }
	private Transition _activeTransition;
	private int _pendingLevel = -1;

	private BaseLevel currentLevelField;
	private BaseLevel _currentLevel
	{
		get => currentLevelField;
		set
		{
			if (value == currentLevelField || value == null) return;
			currentLevelField = value;
			LevelEntered?.Invoke();
		}
	}

	private static readonly Dictionary<string, PackedScene> _levelCache = new();

	public string NodeUuid => "level_manager";

	public override void _Ready()
	{
		MusicPlayer.Instance.PlayBgm();
		SaveManager.Instance?.Register(this);

		if (SaveManager.Instance != null && SaveManager.Instance.HasSave())
		{
			SaveManager.Instance.LoadGame();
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
		instance.LevelManager = this;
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

	/// <summary>重新加载当前关卡（能量耗尽时调用）</summary>
	public void RestartLevel()
	{
		StartLevelTransition(level);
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

		if (TransitionScenePacked == null)
		{
			GD.PushWarning($"[LevelManager] 找不到过渡场景: — 直接加载关卡");
			
			level = targetLevel;
			LoadCurrentLevel();
			return;
		}

		// verify target level exists before showing transition
		var targetScenePath = $"{LevelPath}/level_{targetLevel}.tscn";
		
		if (ResourceLoader.Exists(targetScenePath) == false)
		{
			GD.PushError($"[LevelManager] 无法加载目标关卡：{targetScenePath}");
			return;
		}

		_pendingLevel = targetLevel;
		if (_activeTransition == null)
		{
			_activeTransition = TransitionScenePacked.Instantiate<Transition>();
			LevelEntered += _activeTransition.OnTransitionEnd;
		// tell transition to operate in-stage (emit transition_end instead of changing whole scene)
			_activeTransition.mode = Transition.Mode.MODIFY;
			_activeTransition.TransitionEnd += node2D => OnTransitionEnd(node2D);
			GetTree().Root.AddChild(_activeTransition);
		}
		// add to scene root so UI overlay renders correctly
		_activeTransition.Start(targetScenePath);
	}

	private void OnTransitionEnd(Node2D nextLevel)
	{
		// finalize pending level (prefer pendingLevel if available)
		int loadLevel = _pendingLevel > 0 ? _pendingLevel : level + 1;
		_pendingLevel = -1;

		// remove current and instantiate the new level
		UnloadCurrentLevel();
		if (nextLevel is BaseLevel nextlevel)
		{
			InitAndAddLevel(nextlevel);
		}
		else{

			PackedScene scene = GetLevelScene(loadLevel);

			if (scene == null)
			{
				GD.PushError($"[LevelManager] 无法在过渡后加载关卡 {loadLevel}");
				return;
			}
			else
			{
				var instance = scene.Instantiate<BaseLevel>();
				InitAndAddLevel(instance);
			}
		}

		level = loadLevel;

		
	}

	private void InitAndAddLevel(BaseLevel _level)
	{
		_level.LevelManager = this;
		_currentLevel = _level;
		AddChild(_level);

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
