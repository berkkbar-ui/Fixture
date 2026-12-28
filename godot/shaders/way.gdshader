shader_type spatial;
// The way of a ball (see Ribbon.cs): a soft white strip that gathers strength towards where it leads.
render_mode unshaded, shadows_disabled, depth_draw_never, cull_disabled;

uniform vec3 tint : source_color = vec3(1.);
uniform float strength = 1.;

void fragment() {
	// UV.x runs along the way, UV.y across it.
	float across = abs(UV.y * 2. - 1.), soft = fwidth(UV.y) * 2.5 + .12;
	ALBEDO = tint;
	ALPHA = strength * (1. - smoothstep(1. - soft, 1., across)) * smoothstep(0., .12, UV.x) * mix(.3, .85, UV.x);
}
