using Godot;
using System;
using Components;

[GlobalClass]
public partial class GameButton : TriggerZoneComponent
{
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		base._Ready();
		BodyEntered += OnBodyEntered;
		BodyExited += OnBodyExited;
	}

	

	protected void OnBodyEntered(Node2D body)
	{
		base.OnBodyEntered(body);
		Tween tween = CreateTween();
		tween.TweenProperty(this, "modulate:b", 0, .3).SetEase(Tween.EaseType.InOut)
			.SetTrans(Tween.TransitionType.Cubic);
	}
	
	protected void OnBodyExited(Node2D body)
	{
		base.OnBodyExited(body);
		if(TriggerCount >= MaxTriggers) return;
		Tween tween = CreateTween();
		tween.TweenProperty(this, "modulate:b", 1, .3).SetEase(Tween.EaseType.InOut)
			.SetTrans(Tween.TransitionType.Cubic);
	}

	
}
