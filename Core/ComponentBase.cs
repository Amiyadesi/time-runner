using Godot;
using System;
using System.Linq;

namespace Components;

public interface IComponentWithData
{
	Godot.Collections.Dictionary GetComponentData();
}

[GlobalClass]
public partial class ComponentBase : Node, IComponentWithData
{
	[Signal] public delegate void EnabledChangedEventHandler(bool isEnabled);

	public event Action<bool> OnEnabledChanged;

	private bool _enabled = true;
	[Export]
	public bool Enabled
	{
		get => _enabled;
		set
		{
			if (_enabled == value) return;
			_enabled = value;
			EmitSignal(SignalName.EnabledChanged, _enabled);
			OnEnabledChanged?.Invoke(_enabled);
			if (_enabled) OnEnable();
			else OnDisable();
		}
	}

	public override void _Ready()
	{
		ComponentReady();
	}

	protected virtual void ComponentReady() { }
	protected virtual void OnEnable() { }
	protected virtual void OnDisable() { }

	public virtual Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["enabled"] = Enabled,
		};
	}

	public T FindSibling<T>() where T : Node
	{
		var root = Owner ?? GetParent();
		if (root == null) return null;

		foreach (Node child in root.GetChildren())
		{
			if (child != this && child is T typed) return typed;
		}

		return null;
	}

	public System.Collections.Generic.List<T> FindSiblings<T>() where T : Node
	{
		var result = new System.Collections.Generic.List<T>();
		var root = Owner ?? GetParent();
		if (root == null) return result;

		foreach (Node child in root.GetChildren())
		{
			if (child != this && child is T typed) result.Add(typed);
		}

		return result;
	}

	public Node FindSiblingByClass(StringName className)
	{
		var root = Owner ?? GetParent();
		if (root == null) return null;

		foreach (Node child in root.GetChildren())
		{
			if (child == this) continue;
			if (child.GetClass() == className) return child;
		}

		return null;
	}

	public T FindDeep<T>(Node root) where T : Node
	{
		// breadth-first recursive search for the first descendant of type T
		if (root == null) return null;

		foreach (Node child in root.GetChildren())
		{
			if (child is T tchild)
			{
				return tchild;
			}

			// recurse into child subtree
			T result = FindDeep<T>(child);
			if (result != null)
			{
				return result;
			}
		}

		return null;
	}
}
