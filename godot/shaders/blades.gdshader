shader_type spatial;
// Grass as it stands, around the camera when that is close to the ground (see Blades.cs): tufts of a few blades, 24 mm high as on a pitch that is ready for a match. They lie in a
// square that repeats itself for ever, so that the camera can go anywhere without one of them being moved.
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled, shadows_disabled;
#include "turf.gdshaderinc"
// Metres: the side of the square, how far away the last ones stand, and their height.
uniform float side = 16.;
uniform float reach = 8.;
uniform float tall = .024;
// Where they are thickest: on the ground in front of the camera.
uniform vec2 middle = vec2(0.);
varying flat vec3 tone;
varying flat float ink;
varying float up;

void vertex() {
	vec2 spot = MODEL_MATRIX[3].xz, p = middle + (fract((spot - middle) / side + .5) - .5) * side;
	vec4 chance = INSTANCE_CUSTOM;
	float away = length(p - middle) / reach, wear;
	vec3 plain = textureLod(blades, vec2(.5), 9.).rgb;
	ink = lines(p, .02);
	tone = lawn(p, .06, CAMERA_POSITION_WORLD.xz, plain, plain, wear);
	// They shrink towards the rim and where the ground is worn, and lie the way the mower went.
	float high = tall * (.65 + .7 * chance.x) * (1. - smoothstep(.55, 1., away)) * (1. - 1.6 * wear);
	// Paint weighs nothing on a blade, but green ones in front of a line would hide it from a low camera, which real grass is too thick for.
	high *= 1. - .6 * step(ink, .1) * step(.01, lines(p + normalize(CAMERA_POSITION_WORLD.xz - p) * -.12, .12));
	float band = sign(sin(p.x * 3.14159 / 5.25));
	up = VERTEX.y;
	vec2 lean = vec2((chance.y - .5) * .9, band * .45 + (chance.z - .5) * .9) * up * up;
	vec2 turned = vec2(chance.w * 6.2832);
	turned = vec2(cos(turned.x), sin(turned.x));
	vec2 flat_ = vec2(VERTEX.x * turned.x - VERTEX.z * turned.y, VERTEX.x * turned.y + VERTEX.z * turned.x);
	vec3 at = vec3(p.x + flat_.x + lean.x * high, up * high, p.y + flat_.y + lean.y * high);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(high > .002 ? at : vec3(p.x, -1., p.y), 1.)).xyz;
	// Lit like the ground they stand on, or they would glitter.
	NORMAL = inverse(mat3(MODEL_MATRIX)) * normalize(vec3(lean.x * .5, 1., lean.y * .5));
	tone *= .88 + .24 * chance.x;
}

void fragment() {
	ALBEDO = mix(tone, vec3(.80, .82, .78) * .92, ink * smoothstep(.1, .5, up)) * mix(.78, 1.22, up);
	ROUGHNESS = .7;
	SPECULAR = .25;
	BACKLIGHT = tone * .35 * up;
	NORMAL = normalize(FRONT_FACING ? NORMAL : -NORMAL);
}
