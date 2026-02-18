using Godot;

namespace Components;

[GlobalClass]
public partial class CharacterComponentBase : ComponentBase
{
	[Export] public bool SelfDriven { get; set; } = true;
	[ExportGroup("Dependencies")]
	[Export] public CharacterComponent Character { get; set; }

	public override void _Ready()
	{
		AutoBindCharacter();
		if (!SelfDriven)
		{
			SetProcess(false);
			SetPhysicsProcess(false);
		}
		base._Ready();
	}

	protected override void ComponentReady()
	{
		CharacterComponentReady();
	}

	protected virtual void CharacterComponentReady() { }

	private void AutoBindCharacter()
	{
		if (Character != null) return;

		if (Owner is CharacterComponent ownerCharacter)
		{
			Character = ownerCharacter;
			return;
		}

		if (GetParent() is CharacterComponent parentCharacter)
		{
			Character = parentCharacter;
			return;
		}

		GD.PushWarning($"[{Name}] 未找到 CharacterBody2D，组件可能无法正常工作");
	}

	public virtual void PhysicsTick(float delta) { }
	public virtual void Tick(float delta) { }

	public override Godot.Collections.Dictionary GetComponentData()
	{
		var data = base.GetComponentData();
		data["self_driven"] = SelfDriven;
		data["has_character"] = Character != null;
		return data;
	}

	public T FindComponent<T>() where T : Node => Character?.GetComponent<T>();

	#region StateCoordinator helpers

	private bool _coordinatorRulesRegistered;

	protected StateCoordinator GetCoordinator()
	{
		var c = StateCoordinator.Instance;
		if (c == null || Character == null) return null;
		var parent = Character.GetNodeOrNull<Node>("%Components")
			?? Character.GetNodeOrNull<Node>("Components");
		if (parent != null) c.BindComponentsParent(parent);
		return c;
	}

	protected virtual void RegisterCoordinatorRules(StateCoordinator coordinator) { }

	private void EnsureCoordinatorRules()
	{
		if (_coordinatorRulesRegistered) return;
		var c = GetCoordinator();
		if (c == null) return;
		RegisterCoordinatorRules(c);
		_coordinatorRulesRegistered = true;
	}

	protected void ActivateState(StringName stateName)
	{
		EnsureCoordinatorRules();
		GetCoordinator()?.ActivateState(stateName);
	}

	protected void DeactivateState(StringName stateName)
	{
		EnsureCoordinatorRules();
		GetCoordinator()?.DeactivateState(stateName);
	}

	protected bool IsStateActive(StringName stateName)
		=> GetCoordinator()?.IsStateActive(stateName) ?? false;

	#endregion
}
