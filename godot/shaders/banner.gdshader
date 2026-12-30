shader_type spatial;
// Large flags that supporters swing over their heads, in the colours of their club. Custom data: random, visitors.
render_mode cull_disabled, diffuse_lambert, specular_disabled;
uniform vec3 home : source_color = vec3(.1, .3, .8);
uniform vec3 away : source_color = vec3(.8, .1, .1);
uniform vec2 mood = vec2(0.);
varying flat vec3 cloth;
varying flat float kind;
varying float light_;

void vertex() {
	vec4 c = INSTANCE_CUSTOM;
	float heat = .35 + .65 * clamp(c.y > .5 ? mood.y + .15 : mood.x, 0., 1.), turn = TIME * (1.1 + .7 * c.x) * (.6 + heat) + c.x * 40.;
	cloth = c.y > .5 ? away : home;
	kind = floor(c.z * 4.);
	// The pole swings from side to side, and the cloth trails behind it.
	float x = UV.x, swing = sin(turn) * (.35 + .55 * heat);
	vec3 v = VERTEX;
	float wave = sin(x * 7. - turn * 3.1 + c.x * 9.) * .16 * x + sin(x * 13. - turn * 4.7) * .05 * x;
	v.z += wave;
	v.y -= x * x * .35 * (1. - .6 * abs(cos(turn)));
	v.xy = mat2(vec2(cos(swing), sin(swing)), vec2(-sin(swing), cos(swing))) * v.xy;
	// Only some of them are up while nothing happens.
	v *= step(c.w, .25 + heat);
	VERTEX = v;
	light_ = .80 + 1.6 * cos(x * 7. - turn * 3.1 + c.x * 9.) * .16;
}

void fragment() {
	vec3 white = vec3(.62), c = cloth;
	if (kind < 1.) c = mix(cloth, white, step(.33, UV.y) * step(UV.y, .66));
	else if (kind < 2.) c = mix(cloth, white, step(.5, fract(UV.x * 1.5 + step(.5, UV.y) * .5)));
	else if (kind < 3.) c = mix(cloth, white, step(abs(UV.y - UV.x * .9), .11));
	ALBEDO = c * .62 * light_;
	BACKLIGHT = c * .30;
}