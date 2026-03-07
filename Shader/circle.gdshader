shader_type canvas_item;

uniform float radius:hint_range(0.0, .5, 0.01) = .5;
uniform vec2 center = vec2(.5);

void vertex() {
	// Called for every vertex the material is visible on.
}

bool isInCircle(vec2 point) {
	float compare = (pow(point.x - center.x,2.) + pow(point.y - center.y,2.)) - pow(radius,2.);
	if (compare < 0.0001){
		return true;
		}
	else{
		return false;
	}
	
}

void fragment() {
	vec2 uv = UV;
	uv.x /= TEXTURE_PIXEL_SIZE.x / TEXTURE_PIXEL_SIZE.y;
	if (isInCircle(uv) == false) discard;
}

//void light() {
//	// Called for every pixel for every light affecting the CanvasItem.
//	// Uncomment to replace the default light processing function with this one.
//}
