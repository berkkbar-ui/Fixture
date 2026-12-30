// A calm surface with round corners. All sizes are in units of the board it lies on.
uniform vec4 area;
uniform float radius = 14.;
// Its colour, and how much of the picture behind it shows through.
uniform vec4 ground : source_color = vec4(0., 0., 0., 1.);
varying vec2 at;

void vertex() {
	at = VERTEX;
}

// How much of this pixel the card covers.
float covered() {
	vec2 half_size = area.zw * .5, p = abs(at - area.xy - half_size) - half_size + radius;
	float d = length(max(p, 0.)) + min(max(p.x, p.y), 0.) - radius;
	return clamp(.5 - d / max(fwidth(d), 1e-4), 0., 1.);
}
