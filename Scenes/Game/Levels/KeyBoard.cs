using Godot;
using System;
using System.Collections.Generic;

public partial class KeyBoard : CanvasLayer
{
	[Export] Godot.Collections.Array<ColorRect> _keyboard_paths;

	private readonly Dictionary<string, ColorRect> _lookup = new();

	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		// build name->rect map (names expected to match key labels, e.g. "W")
		foreach (var rect in _keyboard_paths)
		{
			if (rect == null) continue;
			_lookup[rect.Name] = rect;
		}
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventKey ek)
		{
			// ignore autorepeat
			if (ek.Echo) return;
			string keyName = ek.Keycode.ToString().ToUpper();
			if (keyName.StartsWith("KEY"))
				keyName = keyName.Substring(3);
			if (_lookup.TryGetValue(keyName, out var rect))
			{
				Color target = ek.Pressed ? Colors.Green : Colors.White;
				Tween tween = CreateTween();
				tween.TweenProperty(rect, "modulate", target, 0.15f)
					.SetEase(Tween.EaseType.InOut)
					.SetTrans(Tween.TransitionType.Cubic);
			}
		}
	}
}
