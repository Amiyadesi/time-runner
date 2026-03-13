using Godot;
using System;
using Components;

public partial class GameBg : TextureRect
{
	private ShaderMaterial _shaderMat;
	private Vector2 _savedScroll;

	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		

		Tween tween = CreateTween();
		// loop indefinitely to make alpha flicker
		tween.SetLoops(-1);
		tween.TweenMethod(new Callable(this, "SetShaderAlpha"), 0.3f, 0.6f, 1f);
		tween.TweenMethod(new Callable(this, "SetShaderAlpha"), 0.6f, 0.3f, 1f);

		
	}

	private void SetShaderAlpha(float alpha)
	{
		SetInstanceShaderParameter("alpha", alpha);
	}



	
}
