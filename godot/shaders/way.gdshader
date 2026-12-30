shader_type spatial;
// The first metres of the way of a ball (see Ribbon.cs): short white strokes that get fainter the further they are from the boot.
render_mode unshaded, shadows_disabled, depth_draw_never, cull_disabled;

uniform vec3 tint : source_color = vec3(1.);
uniform float strength = 1.;
// So many strokes.
const float STROKES = 9.;

void fragment() {
	// UV.x runs along the way, UV.y across it.
	float across = abs(UV.y * 2. - 1.), soft = fwidth(UV.y) * 2.5 + .12;
	float along = abs(fract(UV.x * STROKES) - .5), edge = fwidth(UV.x) * STROKES + .02;
	ALBEDO = tint * 1.4;
	ALPHA = strength * (1. - smoothstep(1. - soft, 1., across)) * (1. - smoothstep(.27, .27 + edge, along)) * smoothstep(0., .06, UV.x) * .85 * pow(1. - UV.x, 1.3);
}
