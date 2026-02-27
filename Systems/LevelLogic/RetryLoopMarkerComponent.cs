using Godot;

namespace Components;

[GlobalClass]
public partial class RetryLoopMarkerComponent : Node
{
	[Signal] public delegate void LoopRestartedEventHandler(int totalRestarts);

	[Export] public StringName LoopId { get; set; } = "default_loop";
	[Export] public bool ResetOnSceneReload { get; set; } = true;

	private int _restartCount;

	public override void _EnterTree()
	{
		if (ResetOnSceneReload)
			_restartCount = 0;
	}

	public void MarkRestart()
	{
		_restartCount++;
		EmitSignal(SignalName.LoopRestarted, _restartCount);
	}

	public int GetRestartCount() => _restartCount;
}
