using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class TimeZoneComponent : Area2D
{
	[Signal] public delegate void BodyEnteredZoneEventHandler(Node2D body);
	[Signal] public delegate void BodyExitedZoneEventHandler(Node2D body);

	[Export(PropertyHint.Range, "0,5,0.01")] public float TimeScaleInZone { get; set; } = 0.5f;
	[Export(PropertyHint.Range, "0,2,0.01")] public float TransitionDuration { get; set; } = 0.3f;
	[Export] public bool AffectGlobalTime { get; set; }
	[Export] public bool AffectPlayer { get; set; } = true;
	[Export] public bool AffectEnemies { get; set; } = true;

	private readonly Dictionary<Node2D, Godot.Collections.Dictionary> _bodiesInZone = new();
	private BuffEffectData _timeBuff;

	public override void _Ready()
	{
		_timeBuff = BuffEffectData.Create($"time_zone_{GetInstanceId()}", BuffEffectData.BuffType.TimeScale, TimeScaleInZone, -1f);
		BodyEntered += OnBodyEntered;
		BodyExited += OnBodyExited;
	}

	private void OnBodyEntered(Node2D body)
	{
		if (!ShouldAffect(body)) return;
		var info = new Godot.Collections.Dictionary();

		var buffComp = FindBuffComponent(body);
		if (buffComp != null)
		{
			buffComp.AddBuff(_timeBuff);
			info["has_buff_comp"] = true;
		}

		if (AffectGlobalTime)
		{
			info["original_time_scale"] = (float)Engine.TimeScale;
			if (TransitionDuration > 0)
			{
				var tw = CreateTween();
				tw.TweenMethod(Callable.From<float>(SetEngineTimeScale), (float)Engine.TimeScale, TimeScaleInZone, TransitionDuration);
				info["tween"] = tw;
			}
			else
			{
				SetEngineTimeScale(TimeScaleInZone);
			}
		}

		_bodiesInZone[body] = info;
		EmitSignal(SignalName.BodyEnteredZone, body);
		GameEvents.EmitTimeScaleChanged(TimeScaleInZone);
	}

	private void OnBodyExited(Node2D body)
	{
		if (!_bodiesInZone.TryGetValue(body, out var info)) return;

		var buffComp = FindBuffComponent(body);
		if (buffComp != null)
			buffComp.RemoveBuff(_timeBuff.Id);

		if (AffectGlobalTime)
		{
			float original = info.ContainsKey("original_time_scale") ? info["original_time_scale"].AsSingle() : 1f;
			if (info.ContainsKey("tween") && info["tween"].Obj is Tween oldTween)
				oldTween.Kill();

			if (TransitionDuration > 0)
			{
				var tw = CreateTween();
				tw.TweenMethod(Callable.From<float>(SetEngineTimeScale), (float)Engine.TimeScale, original, TransitionDuration);
			}
			else
			{
				SetEngineTimeScale(original);
			}
		}

		_bodiesInZone.Remove(body);
		EmitSignal(SignalName.BodyExitedZone, body);
		if (AffectGlobalTime) GameEvents.EmitTimeScaleChanged((float)Engine.TimeScale);
	}

	private bool ShouldAffect(Node2D body)
	{
		if (body is CharacterBody2D)
		{
			if (body.IsInGroup("player") && !AffectPlayer) return false;
			if (body.IsInGroup("enemy") && !AffectEnemies) return false;
		}
		return true;
	}

	private static BuffComponent FindBuffComponent(Node2D body)
	{
		foreach (Node child in body.GetChildren())
		{
			if (child is BuffComponent buff) return buff;
		}
		return null;
	}

	private void SetEngineTimeScale(float value)
	{
		TimeController.Instance.EngineTimeScale = value;
	}

	public void SetZoneTimeScale(float newScale)
	{
		TimeScaleInZone = newScale;
		_timeBuff.Value = newScale;

		foreach (var kv in _bodiesInZone)
		{
			var buffComp = FindBuffComponent(kv.Key);
			if (buffComp == null) continue;
			buffComp.RemoveBuff(_timeBuff.Id);
			buffComp.AddBuff(_timeBuff);
		}

		if (AffectGlobalTime) SetEngineTimeScale(newScale);
	}

	public Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["time_scale_in_zone"] = TimeScaleInZone,
			["affect_global_time"] = AffectGlobalTime,
			["bodies_count"] = _bodiesInZone.Count,
		};
	}
}
