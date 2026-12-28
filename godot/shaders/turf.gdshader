shader_type spatial;
// The pitch: blades from tools/blender/grass.py, mowing bands, wear and painted lines, all laid out in world metres.
render_mode diffuse_burley, specular_schlick_ggx;
#include "turf.gdshaderinc"
varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; }

void fragment() {
	vec2 p = world.xz;
	float px = max(length(fwidth(p)) * .72, .002), patch = texture(noise, p * .043 + .7).g, wear;
	vec3 plain = textureLod(blades, vec2(.5), 9.).rgb, fine = untiled(blades, p * .92, patch);
	float mean = dot(plain, vec3(.33));
	vec3 grass = lawn(p, px, CAMERA_POSITION_WORLD.xz, fine, plain, wear);

	// Paint sits on the blades, so it is broken up by them from close by.
	float ink = lines(p, px) * mix(.93, .72 + .42 * smoothstep(.3, 1.2, dot(fine, vec3(.33)) / mean), clamp(1. - px * 40., 0., 1.));
	ALBEDO = mix(grass, vec3(.80, .82, .78) * (.88 + .12 * texture(noise, p * .071 + .3).g), clamp(ink, 0., 1.));
	vec3 n = untiled(bumps, p * .92, patch);
	NORMAL_MAP = n;
	NORMAL_MAP_DEPTH = .55;
	ROUGHNESS = .82;
	SPECULAR = .22;
	BACKLIGHT = grass * .15 * (1. - ink);
}
