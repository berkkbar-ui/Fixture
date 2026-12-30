shader_type spatial;
// A mark on the grass under a player or where a ball comes down: a fine ring with a dark rim, so that it can be seen on sunlit and on shaded grass alike. Under a man
// it is a crescent that opens behind him.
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
	float around = atan(at.x, -at.y);
	// Whoever looks somewhere has no whole ring but a crescent: strong and broad where he points, and gone behind his back.
	float ahead = mix(1., smoothstep(2.35, .5, abs(around)), point), thick = width * mix(1., .55 + 1.1 * ahead, point);
	float gaps = dashes > 0. ? smoothstep(-.15, .15, sin(around * dashes) + .35) : 1.;
	float light = max((1. - smoothstep(thick * .5, thick * .5 + soft, off)) * gaps * ahead, step(r, radius) * fill * pow(r / radius, 3.) * ahead);
	float dark = .45 * (1. - smoothstep(thick * .5, thick * .5 + .05 + soft, off)) * gaps * ahead;
	// The light lies over its own rim.
	float whole = light + dark * (1. - light);
	// Brighter than white cloth in the sun, or the camera turns yellow into khaki.
	ALBEDO = tint * 1.7 * light / max(whole, .001);
	ALPHA = strength * whole;
}
