shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture;
uniform float vignette_intensity : hint_range(0.0, 1.0) = 0.0;
uniform vec4 vignette_color : source_color = vec4(0.0, 0.1, 0.3, 0.8);
uniform float saturation : hint_range(0.0, 1.5) = 1.0;
uniform float chromatic_aberration : hint_range(0.0, 10.0) = 0.0;
uniform vec4 color_overlay : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 center = vec2(0.5);
	
	// 色差（Chromatic Aberration）
	float ca = chromatic_aberration * .03;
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
	
	// 渐晕
	float dist = distance(uv, center);
	float vig = smoothstep(0.3, 0.9, dist) * vignette_intensity;
	col = mix(col, vignette_color.rgb, vig * vignette_color.a);
	
	COLOR = vec4(col, 1.0);
}