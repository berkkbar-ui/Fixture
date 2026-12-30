shader_type spatial;
// Grass as it stands, around the camera when that is close to the ground (see Blades.cs): tufts of a few blades, up to 40 mm high, a little more than is mown, so that boots stand in them as on a pitch that is ready for a match. They lie in a
// square that repeats itself for ever, so that the camera can go anywhere without one of them being moved.
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;
#include "turf.gdshaderinc"
// Metres: the side of the square, how far away the last ones stand, and their height.
uniform float side = 16.;
uniform float reach = 8.;
uniform float tall = .040;
// Where they are thickest: on the ground in front of the camera.
uniform vec2 middle = vec2(0.);
varying flat vec3 tone;
varying flat float ink;
varying flat float stands;
varying float up;

void vertex() {
	vec2 spot = MODEL_MATRIX[3].xz, p = middle + (fract((spot - middle) / side + .5) - .5) * side;
	vec4 chance = INSTANCE_CUSTOM;
	float away = length(p - middle) / reach, wear;
	ink = lines(p, .02);
	tone = lawn(p, .02, CAMERA_POSITION_WORLD, wear);
	// Towards the rim there are fewer and fewer of them, in no order, so that nobody sees where they end. They are shorter where the ground is worn, and lie the way the mower went.
	stands = 1. - smoothstep(.2, 1., away);
	float high = tall * (.65 + .7 * chance.x) * step(chance.y, stands * 1.05) * (.55 + .45 * stands) * (1. - 1.6 * wear);
	// Paint weighs nothing on a blade, but green ones in front of a line would hide it from a low camera, which real grass is too thick for.
	high *= 1. - .6 * step(ink, .1) * step(.01, lines(p + normalize(CAMERA_POSITION_WORLD.xz - p) * -.12, .12));
	// A line is mown short before it is marked, which keeps its edges straight.
	high *= 1. - .5 * ink;
	float band = sign(sin(p.x * 3.14159 / 5.25));
	up = VERTEX.y;
	vec2 lean = vec2((fract(chance.y * 7.) - .5) * .9, band * .45 + (chance.z - .5) * .9) * up * up;
	vec2 turned = vec2(chance.w * 6.2832);
	turned = vec2(cos(turned.x), sin(turned.x));
	vec2 flat_ = vec2(VERTEX.x * turned.x - VERTEX.z * turned.y, VERTEX.x * turned.y + VERTEX.z * turned.x);
	vec3 at = vec3(p.x + flat_.x + lean.x * high, up * high, p.y + flat_.y + lean.y * high);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(high > .002 ? at : vec3(p.x, -1., p.y), 1.)).xyz;
	// Lit like the ground they stand on, or they would glitter.
	NORMAL = inverse(mat3(MODEL_MATRIX)) * normalize(vec3(lean.x * .5, 1., lean.y * .5));
	tone *= .78 + .44 * chance.x;
	// One in nine is dry.
	tone = mix(tone, tone * vec3(1.75, 1.32, 1.1), step(.89, chance.z));
}

void fragment() {
	ALBEDO = mix(tone, CHALK, ink * smoothstep(.1, .5, up)) * mix(1., mix(.42, 1.45, up), stands);
	ROUGHNESS = .82;
	SPECULAR = SHEEN;
	EMISSION = ALBEDO * fill;
	BACKLIGHT = tone * .30 * up * (1. - ink);
	NORMAL = normalize(FRONT_FACING ? NORMAL : -NORMAL);
}
