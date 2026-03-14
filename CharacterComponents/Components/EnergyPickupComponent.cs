using Godot;
using System;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class EnergyPickupComponent : TriggerZoneComponent
{
	[Export] public float RecoveryAmount { get; set; } = 20f;
	[Export] public bool DestroyOnPickup { get; set; } = true;

	private Callable _gainEnergyCallback;
	private bool _gainEnergySubscribed = false;

	public override void _Ready()
	{
		base._Ready();
		// subscribe with a normal Callable and keep reference so we can unsubscribe later
		_gainEnergyCallback = new Callable(this, nameof(OnPickupTriggered));
		EventBusHelper.Subscribe("GainEnergy", _gainEnergyCallback);
		_gainEnergySubscribed = true;
		var tween = CreateTween();
		tween.SetLoops(-1);
		tween.TweenProperty(this, "global_position", GlobalPosition - new Vector2(0, 5), 3);
		tween.TweenProperty(this, "global_position", GlobalPosition + new Vector2(0, 5), 3);

		// Ensure we have reasonable defaults for a pickup if not set
		if (MaxTriggers == 0 && DestroyOnPickup) MaxTriggers = 1;
		if (Mode == TriggerMode.OnEnter) Mode = TriggerMode.OnEnter; // Default is OnEnter anyway
	}

	public override void _ExitTree()
	{
		// cleanup subscription
		if (_gainEnergySubscribed)
		{
			EventBusHelper.Unsubscribe("GainEnergy", _gainEnergyCallback);
			_gainEnergySubscribed = false;
		}
		base._ExitTree();
	}

	private void OnPickupTriggered(Godot.Collections.Dictionary dict)
	{
		if (dict == null) return; // be robust against empty emits

		// Only handle events emitted by this pickup's own trigger.
		// Other pickups send the same event name (e.g. "GainEnergy"), so we must filter by the trigger reference.
		if (dict.ContainsKey("trigger"))
		{
			var triggerObj = dict["trigger"];
			if (triggerObj is Godot.Variant tv)
			{
				var triggerNode = tv.Obj as Node;
				if (triggerNode != null && triggerNode != this)
				{
					return;
				}
			}
		}

		if (!dict.ContainsKey("body"))
		{
			GD.PrintErr("[EnergyPickupComponent] GainEnergy received without 'body' key");
			return;
		}
		var val = dict["body"];
		Node body = null;
		if (val is Godot.Variant vv)
			body = vv.Obj as Node;
		if (body == null)
		{
			GD.PrintErr("[EnergyPickupComponent] GainEnergy 'body' is not a Node");
			return;
		}

		var energy = FindEnergyComponent(body);
		if (energy != null)
		{
			energy.Restore(RecoveryAmount);
			MusicPlayer.Instance.PlaySfx("GainEnergy");
			
			if (DestroyOnPickup)
			{
				QueueFree();
			}
		}
	}

	private EnergyComponent FindEnergyComponent(Node body)
	{
		
		// 3. Check for a "Components" container (common pattern in this project)
		var componentsNode = body.GetNodeOrNull("Components") ?? body.GetNodeOrNull("%Components");
		if (componentsNode != null)
		{
			foreach (var child in componentsNode.GetChildren())
			{
				if (child is EnergyComponent ec) return ec;
			}
		}

		return null;
	}
}
