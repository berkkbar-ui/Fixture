// A calm surface in the colours of two teams: each comes in softly from its own side and fades into the night. All sizes are in units of the board it lies on.
uniform vec4 area;
uniform float radius = 20.;
// Colour, and how much of it there is where it is strongest.
uniform vec4 left : source_color = vec4(0.);
uniform vec4 right : source_color = vec4(0.);
// What is under them, and how much of the picture behind shows through.
uniform vec4 ground : source_color = vec4(0., 0., 0., 1.);
// Whether it is a whole page, over which the light falls from above.
uniform float page = 0.;
varying vec2 at;

void vertex() {
	at = VERTEX;
}

// Steps between two dark colours are wider than the eye forgives. Half a step of noise, the same in every picture, hides them.
vec3 dithered(vec3 colour, vec2 pixel) {
	return colour + (fract(52.9829189 * fract(dot(pixel, vec2(.06711056, .00583715)))) - .5) * 1.6 / 255.;
}

// How much of this pixel the card covers.
float covered() {
	vec2 half_size = area.zw * .5, p = abs(at - area.xy - half_size) - half_size + radius;
	float d = length(max(p, 0.)) + min(max(p.x, p.y), 0.) - radius;
	return clamp(.5 - d / max(fwidth(d), 1e-4), 0., 1.);
}

vec3 lit(vec3 under) {
	vec2 uv = (at - area.xy) / area.zw;
	float l = page > .5 ? 1. - smoothstep(0., 1., length((uv - vec2(.02, -.08)) * vec2(1.05, .92))) : 1. - smoothstep(0., .46, uv.x);
	float r = page > .5 ? 1. - smoothstep(0., 1., length((uv - vec2(.98, -.08)) * vec2(1.05, .92))) : 1. - smoothstep(0., .46, 1. - uv.x);
	l *= left.a;
	r *= right.a;
	// Where the two meet neither has more of a say than the other.
	float both = max(1., l + r);
	return mix(under, (left.rgb * l + right.rgb * r) / max(l + r, 1e-4), (l + r) / both);
}
