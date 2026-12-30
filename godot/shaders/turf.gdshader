shader_type spatial;
// The pitch: blades from tools/blender/grass.py, mowing bands, wear and painted lines, all laid out in world metres.
render_mode diffuse_burley, specular_schlick_ggx;
#include "turf.gdshaderinc"
varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; }

void fragment() {
	vec2 p = world.xz;
	float px = max(length(fwidth(p)) * .72, .002), wear;
	vec3 plain = textureLod(blades, vec2(.5), 9.).rgb, fine = plain, n = vec3(.5, .5, 1.);
	// From the stand nothing is left of single blades, and nobody has to look for them.
	float close = 1. - smoothstep(.02, .06, px);
	if (close > 0.) {
		fine = mix(plain, pieced(blades, p * 1.15, .42), close);
		n = mix(n, pieced(bumps, p * 1.15, .42), close);
	}
	float grain = pieced(noise, mat2(vec2(.8, .6), vec2(-.6, .8)) * p * 1.9, .37).r + pieced(noise, p.yx * .83 + .4, .41).g - 1.;
	vec3 grass = lawn(p, px, CAMERA_POSITION_WORLD.xz, fine, plain, grain, wear);

	// Paint sits on the blades, so it is broken up by them from close by, and studs carry some of it off.
	float value = dot(fine, vec3(.33)) / dot(plain, vec3(.33)), scuffed = texture(noise, p * .9 + .2).r;
	float ink = lines(p, px) * mix(.90, .62 + .50 * smoothstep(.35, 1.15, value), close) * (.80 + .20 * smoothstep(.25, .55, scuffed)) * (1. - .55 * wear);
	ALBEDO = mix(grass, vec3(.70, .72, .68) * (.9 + .1 * scuffed), clamp(ink, 0., 1.));
	NORMAL_MAP = n;
	NORMAL_MAP_DEPTH = .75 * close;
	ROUGHNESS = mix(.74, .92, wear);
	SPECULAR = .16 * (1. - wear) * (1. - .4 * ink);
	// Light comes through the blades from behind, which is why a pitch glows against a low sun.
	BACKLIGHT = grass * vec3(.20, .26, .10) * (1. - ink) * (1. - wear);
}
