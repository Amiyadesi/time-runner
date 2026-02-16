using Godot;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

/// <summary>
/// 连击计时器 C# 版 —— 跑酷风格分数系统
/// 高性能版本，适合需要精确计分的场景
/// </summary>
[GlobalClass]
public partial class ComboTimerComponentCS : Node
{
    [Signal] public delegate void ComboStartedEventHandler();
    [Signal] public delegate void ComboIncreasedEventHandler(int count, float multiplier);
    [Signal] public delegate void ComboEndedEventHandler(int finalCount, int totalScore);
    [Signal] public delegate void ScoreChangedEventHandler(int score);
    [Signal] public delegate void NewHighComboEventHandler(int count);

    public enum MultiplierMode { Linear, Logarithmic, Step }

    [Export] public float ComboWindow { get; set; } = 2f;
    [Export] public float ComboWindowExtension { get; set; } = 0.1f;
    [Export] public float MaxComboWindow { get; set; } = 4f;
    [Export] public MultiplierMode Mode { get; set; } = MultiplierMode.Step;
    [Export] public float MultiplierPerCombo { get; set; } = 0.1f;
    [Export] public float[] MultiplierSteps { get; set; } = { 5, 1.5f, 10, 2f, 20, 3f, 50, 5f };

    public int ComboCount { get; private set; }
    public float ComboTimer { get; private set; }
    public float CurrentMultiplier { get; private set; } = 1f;
    public int TotalScore { get; private set; }
    public int CurrentComboScore { get; private set; }
    public int HighestCombo { get; private set; }
    public bool IsInCombo { get; private set; }

    private readonly Dictionary<StringName, int> _actionScores = new();
    private readonly HashSet<StringName> _recentActions = new();
    private float _diversityBonus = 1f;

    public override void _Process(double delta)
    {
        if (!IsInCombo) return;
        ComboTimer -= (float)delta;
        if (ComboTimer <= 0) EndCombo();
    }

    public void RegisterAction(StringName actionName, int baseScore = 10)
    {
        _actionScores[actionName] = baseScore;
    }

    public void TriggerAction(StringName actionName, int overrideScore = -1)
    {
        int baseVal = overrideScore >= 0
            ? overrideScore
            : (_actionScores.TryGetValue(actionName, out int s) ? s : 10);

        if (!IsInCombo)
        {
            IsInCombo = true;
            ComboCount = 0;
            CurrentComboScore = 0;
            _recentActions.Clear();
            _diversityBonus = 1f;
            EmitSignal(SignalName.ComboStarted);
        }

        ComboCount++;

        if (_recentActions.Add(actionName))
            _diversityBonus += 0.1f;

        CurrentMultiplier = CalculateMultiplier();
        int score = (int)(baseVal * CurrentMultiplier * _diversityBonus);
        CurrentComboScore += score;
        TotalScore += score;

        float window = Mathf.Min(ComboWindow + ComboWindowExtension * ComboCount, MaxComboWindow);
        ComboTimer = window;

        EmitSignal(SignalName.ComboIncreased, ComboCount, CurrentMultiplier);
        EmitSignal(SignalName.ScoreChanged, TotalScore);

        if (ComboCount > HighestCombo)
        {
            HighestCombo = ComboCount;
            EmitSignal(SignalName.NewHighCombo, HighestCombo);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float CalculateMultiplier()
    {
        switch (Mode)
        {
            case MultiplierMode.Linear:
                return 1f + (ComboCount - 1) * MultiplierPerCombo;
            case MultiplierMode.Logarithmic:
                return 1f + Mathf.Log(ComboCount) * 0.5f;
            case MultiplierMode.Step:
                float result = 1f;
                if (MultiplierSteps != null)
                {
                    for (int i = 0; i < MultiplierSteps.Length - 1; i += 2)
                    {
                        if (ComboCount >= (int)MultiplierSteps[i])
                            result = MultiplierSteps[i + 1];
                        else break;
                    }
                }
                return result;
            default:
                return 1f;
        }
    }

    private void EndCombo()
    {
        if (!IsInCombo) return;
        int fc = ComboCount, fs = CurrentComboScore;

        IsInCombo = false;
        ComboCount = 0;
        ComboTimer = 0;
        CurrentMultiplier = 1f;
        CurrentComboScore = 0;
        _recentActions.Clear();
        _diversityBonus = 1f;

        EmitSignal(SignalName.ComboEnded, fc, fs);
    }

    public void BreakCombo() => EndCombo();

    public void ResetAll()
    {
        EndCombo();
        TotalScore = 0;
        HighestCombo = 0;
        EmitSignal(SignalName.ScoreChanged, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float GetTimerRatio()
    {
        if (!IsInCombo) return 0f;
        float window = Mathf.Min(ComboWindow + ComboWindowExtension * ComboCount, MaxComboWindow);
        return ComboTimer / window;
    }

    public Godot.Collections.Dictionary GetComponentData() => new()
    {
        ["combo_count"] = ComboCount,
        ["multiplier"] = CurrentMultiplier,
        ["total_score"] = TotalScore,
        ["highest_combo"] = HighestCombo,
        ["is_in_combo"] = IsInCombo,
    };
}
