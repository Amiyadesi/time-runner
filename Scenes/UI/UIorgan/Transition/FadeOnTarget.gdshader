shader_type canvas_item;

global uniform vec2 player_viewport_pos;
uniform vec4 fade_color: source_color;
uniform vec2 viewport_size = vec2(640,360);
uniform float radius;
uniform bool is_test = false;
uniform vec2 test_center;

bool isInCircle(vec2 point) {
	vec2 center;
	if (is_test == false)
		center = player_viewport_pos / viewport_size;
	else
		center = test_center / viewport_size;
	center.x *= viewport_size.x/viewport_size.y;
	float compare = (pow(point.x - center.x,2.) + pow(point.y - center.y,2.)) - pow(radius,2.);
	if (compare < 0.0001){
		return true;
		}
	else{
		return false;
	}
	
}

void vertex() {
	// Called for every vertex the material is visible on.
}

void fragment() {
	vec2 uv = UV;
	uv.x /= SCREEN_PIXEL_SIZE.x / SCREEN_PIXEL_SIZE.y;
	if (isInCircle(uv) == false){
		COLOR = fade_color;
	}
	else discard;
}

//void light() {
//	// Called for every pixel for every light affecting the CanvasItem.
//	// Uncomment to replace the default light processing function with this one.
//}
