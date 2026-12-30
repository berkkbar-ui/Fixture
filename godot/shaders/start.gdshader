shader_type canvas_item;

// The green of the picture that stands on the screen while the game loads, as splash() in tools/icon.py draws it.
uniform vec2 size = vec2(1600, 900);
const vec3 above = vec3(59, 145, 59) / 255.0, below = vec3(29, 100, 38) / 255.0;

void fragment() {
	// The picture covers the screen and keeps its shape.
	vec2 at = (UV - .5) * size / max(size.x / 16.0, size.y / 9.0) / vec2(16, 9);
	float x = at.x * 2.0, y = at.y + .5;
	vec3 green = mix(above, below, y * y * (3.0 - 2.0 * y)) + 12.0 / 255.0 * pow(max(0.0, 1.0 - length(vec2(x * .8, y * 1.2))), 2.0);
	COLOR = vec4(green + (fract(sin(dot(FRAGCOORD.xy, vec2(12.9898, 78.233))) * 43758.5453) - .5) / 255.0, COLOR.a);
}
