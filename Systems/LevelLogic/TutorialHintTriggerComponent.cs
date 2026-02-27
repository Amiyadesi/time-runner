using Godot;

namespace Components;

[GlobalClass]
public partial class TutorialHintTriggerComponent : Area2D
{
	[Signal] public delegate void HintShownEventHandler(StringName hintId, string text);

	[Export] public StringName HintId { get; set; } = "rewind_echo_intro";
	[Export(PropertyHint.MultilineText)] public string HintText { get; set; } = "按住回溯，松开后会释放回声重走轨迹。";
	[Export] public bool OneShot { get; set; } = true;
	[Export] public StringName PlayerGroup { get; set; } = "player";

	private bool _triggered;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node2D body)
	{
		if (_triggered && OneShot)
			return;
		if (!body.IsInGroup(PlayerGroup))
			return;
		_triggered = true;
		EmitSignal(SignalName.HintShown, HintId, HintText);
	}
}
