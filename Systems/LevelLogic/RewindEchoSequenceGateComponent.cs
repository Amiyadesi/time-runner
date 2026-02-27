using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class RewindEchoSequenceGateComponent : Node
{
	[Signal] public delegate void GateOpenedEventHandler();
	[Signal] public delegate void GateResetEventHandler();

	[Export] public float WindowSeconds { get; set; } = 2.0f;
	[Export] public Godot.Collections.Array<StringName> RequiredSteps { get; set; } = new();
	[Export] public bool AutoResetAfterOpen { get; set; } = false;

	private readonly List<(StringName step, double t)> _timeline = new();
	private bool _opened;

	public override void _Process(double delta)
	{
		if (_opened || WindowSeconds <= 0)
			return;
		TrimExpired();
	}

	public void PushStep(StringName step)
	{
		if (_opened)
			return;
		if (step == "")
			return;

		_timeline.Add((step, Time.GetTicksMsec() / 1000.0));
		TrimExpired();
		if (IsSatisfied())
		{
			_opened = true;
			EmitSignal(SignalName.GateOpened);
			if (AutoResetAfterOpen)
				ResetGate();
		}
	}

	public void ResetGate()
	{
		_timeline.Clear();
		_opened = false;
		EmitSignal(SignalName.GateReset);
	}

	private void TrimExpired()
	{
		if (WindowSeconds <= 0)
			return;
		double now = Time.GetTicksMsec() / 1000.0;
		while (_timeline.Count > 0 && now - _timeline[0].t > WindowSeconds)
			_timeline.RemoveAt(0);
	}

	private bool IsSatisfied()
	{
		if (RequiredSteps == null || RequiredSteps.Count == 0)
			return false;
		int index = 0;
		for (int i = 0; i < _timeline.Count && index < RequiredSteps.Count; i++)
		{
			if (_timeline[i].step == RequiredSteps[index])
				index++;
		}
		return index >= RequiredSteps.Count;
	}
}

