shader_type spatial;
// The pitch: photographed lawn, mowing bands, wear and painted lines, all laid out in world metres.
render_mode diffuse_burley, specular_schlick_ggx;
#include "turf.gdshaderinc"
varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; }

void fragment() {
	vec2 p = world.xz;
	float px = max(length(fwidth(p)) * .72, .0008), wear;
	vec3 grass = lawn(p, px, CAMERA_POSITION_WORLD, wear);
	// From a few metres on the single blades are finer than a point of the picture.
	float close = smoothstep(.055, .006, px);
	vec3 fine = vec3(1.);
	vec2 slope = vec2(0.);
	if (close > 0.) fine = mix(fine, endless(p / TILE, slope), close);
	// Bright tips over dark gaps: a photograph taken from above shows less of that than a man sees who looks along the lawn.
	fine = max(mix(vec3(1.), fine, 1.45), .12);
	float level = dot(fine, vec3(.33));
	grass *= fine;

	// Paint is sprayed on the blades: it is thick on their tips, thin between them, and nowhere quite even.
	vec3 patch_ = texture(ground, p * .31 + .2).rgb;
	float edge = (patch_.g - .5) * .035 * close + (texture(ground, p * 2.3).g - .5) * .020 * close;
	float ink = lines(p + edge, px) * mix(.90, smoothstep(.25, .95, level + .25 * patch_.r), close);
	ink *= .86 + .22 * patch_.r;
	ALBEDO = mix(grass, CHALK * mix(1., .72 + .28 * level, close), clamp(ink, 0., 1.) * mix(.80, .93, close));
	NORMAL_MAP = vec3(slope * .5 + .5, 1.);
	NORMAL_MAP_DEPTH = .8 * close;
	ROUGHNESS = .80;
	SPECULAR = SHEEN * mix(1., .5 + .5 * level, close);
	// The sky does not reach down between the blades.
	AO = mix(1., clamp(.35 + .65 * level, 0., 1.), close);
	AO_LIGHT_AFFECT = .35;
	EMISSION = ALBEDO * fill;
	BACKLIGHT = grass * .22 * (1. - ink);
}
