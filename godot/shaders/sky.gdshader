shader_type sky;
// A photographed sky (tools/skies.py) turned so that its sun is where the light comes from, or at night a dark one with the glow of a town below it. Nothing moves, so the radiance
// is computed once.
uniform sampler2D photo : filter_linear, repeat_enable;
// Where the sun stands in the photograph, in shares of a turn, and how bright the hour is. Below 0 there is no photograph.
uniform float around = -1.;
uniform vec3 light = vec3(1.);
uniform vec3 top = vec3(.004, .007, .016);
uniform vec3 horizon = vec3(.02, .028, .045);
// What the undersides of roofs and players see: the lit turf and the stands.
uniform vec3 ground = vec3(.17, .22, .13);

void sky() {
	float up = max(EYEDIR.y, 0.);
	vec3 c = mix(horizon, top, pow(up, .55));
	if (around >= 0.) {
		float turn = (atan(EYEDIR.x, -EYEDIR.z) - atan(LIGHT0_DIRECTION.x, -LIGHT0_DIRECTION.z)) / 6.28318;
		// The last half degree above the horizon is haze in the photograph as well.
		c = textureLod(photo, vec2(around + turn, clamp(1. - asin(clamp(EYEDIR.y, 0., 1.)) / 1.570796, .002, .985)), 0.).rgb * light;
		if (!AT_CUBEMAP_PASS) c += LIGHT0_COLOR * (12. * smoothstep(.99990, .99997, dot(EYEDIR, LIGHT0_DIRECTION)) + .5 * smoothstep(.985, 1., dot(EYEDIR, LIGHT0_DIRECTION)));
	}
	COLOR = mix(c, ground, smoothstep(.01, -.06, EYEDIR.y));
}
