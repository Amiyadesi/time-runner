shader_type canvas_item;

uniform vec2 scroll_speed = vec2(0.08, 0.02);
instance uniform float alpha = 1;

void fragment() {
    vec2 uv = UV + scroll_speed * TIME;
    vec4 bg = texture(TEXTURE, fract(uv));

    COLOR = vec4(bg.rgb, alpha);
}
