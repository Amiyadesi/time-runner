shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture;

// existing UI controls
uniform float vignette_intensity : hint_range(0.0, 1.0) = 0.0;
uniform vec4 vignette_color : source_color = vec4(0.0, 0.1, 0.3, 0.8);
uniform float saturation : hint_range(0.0, 1.5) = 1.0;
uniform float chromatic_aberration : hint_range(0.0, 10.0) = 0.0;
uniform vec4 color_overlay : source_color = vec4(1.0, 1.0, 1.0, 0.0);

// new: time-echo (screen-space ghosting) - cheap approximation using multi-sample blend
uniform float echo_strength : hint_range(0.0, 1.0) = 0.0;
uniform int echo_samples : hint_range(0, 6) = 0;

// new: immunity visual overlay (golden glow)
uniform float immune_intensity : hint_range(0.0, 1.0) = 0.0;
uniform vec4 immune_color : source_color = vec4(1.0, 0.9, 0.3, 0.0);

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 center = vec2(0.5);
	
	// 色差（Chromatic Aberration）
	float ca = chromatic_aberration * .005;
	vec2 dir = uv - center;
	float r = texture(screen_texture, uv + dir * ca).r;
	float g = texture(screen_texture, uv).g;
	float b = texture(screen_texture, uv - dir * ca).b;
	vec3 col = vec3(r, g, b);
	
	// 饱和度
	float gray = dot(col, vec3(0.299, 0.587, 0.114));
	col = mix(vec3(gray), col, saturation);
	
	// 颜色叠加
	col = mix(col, color_overlay.rgb, color_overlay.a);

	// --- time-echo: accumulate a few offset samples along radial direction to fake temporal ghosting ---
	if (echo_samples > 0 && echo_strength > 0.001) {
		vec3 acc = vec3(0.0);
		float total = 0.0;
		// clamp samples for safety
		int samples = clamp(echo_samples, 1, 6);
		for (int i = 1; i <= samples; ++i) {
			float t = float(i) / float(samples);
			// offset along radial vector (produces smear that works for motion & rewind feel)
			vec2 off = dir * (echo_strength * t * 0.14);
			float w = 1.0 - 0.6 * t; // decreasing weight
			acc += texture(screen_texture, uv - off).rgb * w;
			total += w;
		}
		vec3 ghost = acc / max(total, 0.0001);
		// blend ghost with original color
		col = mix(col, ghost, echo_strength * 0.7);
	}
	
	// 渐晕
	float dist = distance(uv, center);
	float vig = smoothstep(0.3, 0.9, dist) * vignette_intensity;
	col = mix(col, vignette_color.rgb, vig * vignette_color.a);

	// immunity overlay (golden tint) - additive-style blend driven by immune_intensity
	if (immune_intensity > 0.001 && immune_color.a > 0.001) {
		col = mix(col, mix(col, immune_color.rgb, immune_color.a), clamp(immune_intensity, 0.0, 1.0));
	}
	
	COLOR = vec4(col, 1.0);
}