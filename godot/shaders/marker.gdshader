shader_type spatial;
// A mark on the grass under a player or where a ball comes down: a fine ring with a dark rim, so that it can be seen on sunlit and on shaded grass alike, and with a point in the
// direction in which he looks.
render_mode unshaded, shadows_disabled, depth_draw_never;

uniform vec3 tint : source_color = vec3(1.);
// Metres: from the middle to the edge of the square, to the ring, and how thick the ring is.
uniform float reach = 1.;
uniform float radius = .5;
uniform float width = .04;
// How bright all of it is, how far the ring is filled, whether it points somewhere and whether it is broken into dashes.
uniform float strength = 1.;
uniform float fill = .2;
uniform float point = 0.;
uniform float dashes = 0.;

void fragment() {
	vec2 at = (UV * 2. - 1.) * reach;
	float r = length(at), soft = max(fwidth(at.x), fwidth(at.y)) + .004;
	float off = abs(r - radius);
	float gaps = dashes > 0. ? smoothstep(-.15, .15, sin(atan(at.y, at.x) * dashes) + .35) : 1.;
	float ring = (1. - smoothstep(width * .5, width * .5 + soft, off)) * gaps;
	float rim = .5 * (1. - smoothstep(width * .5, width * .5 + .05 + soft, off)) * gaps;
	float inside = step(r, radius) * fill * pow(r / radius, 3.);
	// The point: a small arrow head outside the ring, towards the top of the square.
	vec2 q = vec2(abs(at.x), -at.y - radius - .09);
	float edge = max(-q.y, q.y + q.x * 1.25 - .2);
	float head = point * smoothstep(soft, -soft, edge), shade = point * .5 * smoothstep(soft + .05, -soft, edge);
	float light = clamp(max(max(ring, head), inside), 0., 1.), dark = max(rim, shade);
	// The light lies over its own rim.
	float whole = light + dark * (1. - light);
	// Brighter than white cloth in the sun, or the camera turns yellow into khaki.
	ALBEDO = tint * 1.7 * light / max(whole, .001);
	ALPHA = strength * whole;
}
