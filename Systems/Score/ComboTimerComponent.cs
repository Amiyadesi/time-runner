using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class ComboTimerComponent : Node
{
	[Signal] public delegate void ComboStartedEventHandler();
	[Signal] public delegate void ComboIncreasedEventHandler(int count, float multiplier);
	[Signal] public delegate void ComboEndedEventHandler(int finalCount, int totalScore);
	[Signal] public delegate void ScoreChangedEventHandler(int score);
	[Signal] public delegate void NewHighComboEventHandler(int count);

	[Export] public float ComboWindow { get; set; } = 2f;
	[Export] public float ComboWindowExtension { get; set; } = 0.1f;
	[Export] public float MaxComboWindow { get; set; } = 4f;

	public enum MultiplierMode
	{
		Linear,
		Logarithmic,
		Step,
	}

	[Export] public MultiplierMode Mode { get; set; } = MultiplierMode.Step;
	[Export] public float MultiplierPerCombo { get; set; } = 0.1f;
	[Export] public Godot.Collections.Array<float> MultiplierSteps { get; set; } = new Godot.Collections.Array<float> { 5f, 1.5f, 10f, 2f, 20f, 3f, 50f, 5f };

	private readonly Dictionary<StringName, int> _actionScores = new();
	private readonly List<StringName> _recentActions = new();

	public int ComboCount { get; private set; }
	public float ComboTimer { get; private set; }
	public float CurrentMultiplier { get; private set; } = 1f;
	public int TotalScore { get; private set; }
	public int CurrentComboScore { get; private set; }
	public int HighestCombo { get; private set; }
	public bool IsInCombo { get; private set; }
	private float _diversityBonus = 1f;

	public override void _Process(double delta)
	{
		if (!IsInCombo) return;
		ComboTimer -= (float)delta;
		if (ComboTimer <= 0f)
			EndCombo();
	}

	public void RegisterAction(StringName actionName, int baseScore = 10)
	{
		_actionScores[actionName] = baseScore;
	}

	public void TriggerAction(StringName actionName, int overrideScore = -1)
	{
		int baseScore = overrideScore >= 0
			? overrideScore
			: (_actionScores.TryGetValue(actionName, out var score) ? score : 10);

		if (!IsInCombo)
		{
			IsInCombo = true;
			ComboCount = 0;
			CurrentComboScore = 0;
			_recentActions.Clear();
			_diversityBonus = 1f;
			EmitSignal(SignalName.ComboStarted);
		}

		ComboCount += 1;

		if (!_recentActions.Contains(actionName))
		{
			_diversityBonus += 0.1f;
			_recentActions.Add(actionName);
		}

		CurrentMultiplier = CalculateMultiplier();
		int actionScore = Mathf.RoundToInt(baseScore * CurrentMultiplier * _diversityBonus);
		CurrentComboScore += actionScore;
		TotalScore += actionScore;

		float window = Mathf.Min(ComboWindow + ComboWindowExtension * ComboCount, MaxComboWindow);
		ComboTimer = window;

		EmitSignal(SignalName.ComboIncreased, ComboCount, CurrentMultiplier);
		EmitSignal(SignalName.ScoreChanged, TotalScore);
		GameEvents.EmitScoreChanged(TotalScore);

		if (ComboCount > HighestCombo)
		{
			HighestCombo = ComboCount;
			EmitSignal(SignalName.NewHighCombo, HighestCombo);
		}
	}

	private float CalculateMultiplier()
	{
		switch (Mode)
		{
			case MultiplierMode.Linear:
				return 1f + (ComboCount - 1) * MultiplierPerCombo;
			case MultiplierMode.Logarithmic:
				return 1f + Mathf.Log(Mathf.Max(ComboCount, 1)) * 0.5f;
			case MultiplierMode.Step:
			default:
				float result = 1f;
				for (int i = 0; i < MultiplierSteps.Count - 1; i += 2)
				{
					int threshold = (int)MultiplierSteps[i];
					float mult = MultiplierSteps[i + 1];
					if (ComboCount >= threshold) result = mult;
					else break;
				}
				return result;
		}
	}

	private void EndCombo()
	{
		if (!IsInCombo) return;

		int finalCount = ComboCount;
		int finalScore = CurrentComboScore;

		IsInCombo = false;
		ComboCount = 0;
		ComboTimer = 0f;
		CurrentMultiplier = 1f;
		CurrentComboScore = 0;
		_recentActions.Clear();
		_diversityBonus = 1f;

		EmitSignal(SignalName.ComboEnded, finalCount, finalScore);
	}

	public void BreakCombo() => EndCombo();

	public void ResetAll()
	{
		EndCombo();
		TotalScore = 0;
		HighestCombo = 0;
		EmitSignal(SignalName.ScoreChanged, 0);
	}

	public float GetTimerRatio()
	{
		if (!IsInCombo) return 0f;
		float window = Mathf.Min(ComboWindow + ComboWindowExtension * ComboCount, MaxComboWindow);
		return window <= 0f ? 0f : ComboTimer / window;
	}

	public Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["combo_count"] = ComboCount,
			["current_multiplier"] = CurrentMultiplier,
			["total_score"] = TotalScore,
			["highest_combo"] = HighestCombo,
			["is_in_combo"] = IsInCombo,
			["timer_ratio"] = GetTimerRatio(),
			["diversity_bonus"] = _diversityBonus,
		};
	}
}
