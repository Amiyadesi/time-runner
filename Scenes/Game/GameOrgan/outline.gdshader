shader_type canvas_item;

uniform vec4 out_line_color : source_color = vec4(0.06, 0.08, 0.12, 1.0);
uniform float out_line_size = 1.0;
uniform bool draw_inside = false;
uniform float speed;

void vertex() {
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	vec2 pixel = TEXTURE_PIXEL_SIZE * out_line_size * sin(TIME*speed);

	float max_neighbor_alpha = 0.0;
	float min_neighbor_alpha = 1.0;

	for (int x = -1; x <= 1; x++) {
		for (int y = -1; y <= 1; y++) {
			if (x == 0 && y == 0) {
				continue;
			}
			float a = texture(TEXTURE, UV + vec2(float(x), float(y)) * pixel).a;
			max_neighbor_alpha = max(max_neighbor_alpha, a);
			min_neighbor_alpha = min(min_neighbor_alpha, a);
		}
	}

	if (draw_inside) {
		float edge = step(0.001, tex.a) * step(0.001, 1.0 - min_neighbor_alpha);
		vec4 outline = vec4(out_line_color.rgb, out_line_color.a * tex.a);
		COLOR = mix(tex, outline, edge);
	} else {
		float edge = step(0.001, max_neighbor_alpha) * (1.0 - step(0.001, tex.a));
		vec4 outline = vec4(out_line_color.rgb, out_line_color.a * edge);
		COLOR = tex + outline;
	}
}

//void light() {
//	// Called for every pixel for every light affecting the CanvasItem.
//	// Uncomment to replace the default light processing function with this one.
//}
