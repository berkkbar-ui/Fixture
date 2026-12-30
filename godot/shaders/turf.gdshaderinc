// What the pitch looks like at a point, for the ground (turf.gdshader) and for the blades that stand on it (blades.gdshader): bands, wear and painted lines in world metres.
// The photographs of tools/turf.py: how a place differs from the mean of the lawn, a fifth as large, and how it is turned.
uniform sampler2D blades : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D bumps : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
// Patches of growth, tufts, dry blades.
uniform sampler2D ground : filter_linear_mipmap_anisotropic, repeat_enable;
const float PART = 5.;
// The mean of a watered pitch in linear light. Lawns reflect 4 to 7 % of red, 9 to 13 % of green and 2 to 4 % of blue light. AgX takes colour out of what is bright, so red and blue
// lie below that here, and the picture shows what a lawn looks like.
const vec3 GREEN = vec3(.034, .094, .0155);
// What reaches the grass in the shade, besides the sky: light that the lit pitch and the stands send back, and that the blades hand on to each other (Stadium.cs). The sky alone
// would turn it blue.
uniform vec3 fill = vec3(0.);
// Blades stand on end and mirror no sky. More than this lays a grey veil over the pitch, the flatter one looks and the less sun there is the thicker.
const float SHEEN = .03;
const vec3 EARTH = vec3(.115, .098, .052);
const vec3 CHALK = vec3(.70, .72, .69);
const vec2 HALF = vec2(52.5, 34.);
const float PAINT = .06;       // half the width of a line
// How many metres of lawn the photograph shows.
const float TILE = 1.5;

// Share of a pixel of width px that a line of half width PAINT at distance d covers.
float stroke(float d, float px) { return clamp(min(d + px * .5, PAINT) - max(d - px * .5, -PAINT), 0., px) / px; }

float frame(vec2 p, vec2 centre, vec2 size, float px) {
	vec2 q = abs(p - centre) - size;
	return stroke(length(max(q, 0.)) + min(max(q.x, q.y), 0.), px);
}

// Lines of one half; the pitch is symmetrical. The outer edges of the lines are the limits of each area.
float lines(vec2 p, float px) {
	vec2 q = abs(p);
	float ink = frame(p, vec2(0.), HALF - PAINT, px);
	ink = max(ink, stroke(q.x, px) * step(q.y, HALF.y));
	float r = length(q);
	ink = max(ink, stroke(r - 9.15 + PAINT, px));
	ink = max(ink, 1. - smoothstep(.11 - px, .11 + px, r));
	ink = max(ink, frame(q, vec2(HALF.x - 8.25, 0.), vec2(8.25, 20.16) - PAINT, px));
	ink = max(ink, frame(q, vec2(HALF.x - 2.75, 0.), vec2(2.75, 9.16) - PAINT, px));
	float spot = length(q - vec2(HALF.x - 11., 0.));
	ink = max(ink, 1. - smoothstep(.11 - px, .11 + px, spot));
	ink = max(ink, stroke(spot - 9.15 + PAINT, px) * step(q.x, HALF.x - 16.5));
	ink = max(ink, stroke(length(q - HALF) - 1. + PAINT, px) * step(q.x, HALF.x) * step(q.y, HALF.y));
	return ink;
}

vec2 scatter(vec2 cell) { return fract(sin(vec2(dot(cell, vec2(127.1, 311.7)), dot(cell, vec2(269.5, 183.3)))) * 43758.5453); }

// A photograph without an end: the plane is laid out in six-sided fields, each of which shows another part of it, turned another way, and the fields fade into each other where
// the tufts are high (Mikkelsen, Practical Real-Time Hex-Tiling, 2022). Returns the colour, and turned gets the slope of the surface.
vec3 endless(vec2 uv, out vec2 slope) {
	vec2 dx = dFdx(uv), dy = dFdy(uv);
	mat2 skew = mat2(vec2(1., 0.), vec2(-.57735027, 1.15470054));
	vec2 at = skew * uv * 2.4, base = floor(at);
	vec3 near = vec3(fract(at), 0.);
	near.z = 1. - near.x - near.y;
	float s = step(0., -near.z), t = 2. * s - 1.;
	vec3 share = vec3(-near.z * t, s - near.y * t, s - near.x * t);
	vec2 cells[3] = { base + s, base + vec2(s, 1. - s), base + vec2(1. - s, s) };
	vec3 colours[3];
	vec2 slopes[3];
	vec3 weight;
	for (int i = 0; i < 3; i++) {
		vec2 dice = scatter(cells[i]);
		float turn = dice.x * 6.2832;
		mat2 m = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn)));
		colours[i] = textureGrad(blades, m * uv + dice, m * dx, m * dy).rgb * PART;
		vec2 n = textureGrad(bumps, m * uv + dice, m * dx, m * dy).xy * 2. - 1.;
		slopes[i] = n * m;
		weight[i] = (share[i] * share[i] * share[i] * share[i]) * (.3 + dot(colours[i], vec3(.33)));
	}
	weight /= weight.x + weight.y + weight.z;
	slope = slopes[0] * weight.x + slopes[1] * weight.y + slopes[2] * weight.z;
	return colours[0] * weight.x + colours[1] * weight.y + colours[2] * weight.z;
}

// The colour of the grass at a point, for blades of an even colour. px: how much of the pitch a point of the picture covers, eye: where it is seen from. wear comes back as the
// share of bare earth.
vec3 lawn(vec2 p, float px, vec3 eye, out float wear) {
	// The two never line up, as one of them is turned.
	vec3 wide = texture(ground, p * .0137).rgb, broad = texture(ground, mat2(vec2(.8, .6), vec2(-.6, .8)) * p * .051 + .3).rgb;
	vec3 near = texture(ground, mat2(vec2(.6, -.8), vec2(.8, .6)) * p * .23 + .6).rgb;
	vec3 grass = GREEN;
	// Growth differs from place to place, and with it the colour: thick grass is cooler and darker, thin grass paler and yellower.
	float growth = (wide.r - .5) * .9 + (broad.r - .5) * .8;
	grass *= 1. + .34 * growth;
	grass = mix(grass, grass * vec3(1.20, 1.04, .82), clamp(.35 + 1.5 * growth, 0., 1.) * .75);
	// Tufts are what the stand still sees of the blades, and at last not even those.
	float tufts = (near.g - .5) * smoothstep(.26, .05, px) + (broad.g - .5) * .8;
	// What is left of single tufts from the gantry: a fine, uneven grain, without which the pitch looks like cloth.
	float fine = (texture(ground, mat2(vec2(.8, -.6), vec2(.6, .8)) * p * .83 + .1).g - .5) * smoothstep(.13, .03, px);
	grass *= 1. + .62 * tufts + .95 * fine;
	grass += vec3(.030, .026, .010) * smoothstep(.55, .9, near.b) * smoothstep(.08, .02, px);

	// The mower lays the blades down on its way there and back, 5.25 m wide: they shine towards whoever looks along them. A fainter cut runs across it, and every lane of the
	// machine, a metre wide, is a little different.
	float wobble = (broad.b - .5) * .05 + (broad.r - .5) * .10;
	float along = sin((p.x + wobble) * 3.14159 / 5.25), across = sin((p.y + wobble) * 3.14159 / 5.6667 + 1.5708), w = px * .6 + .10;
	float inside = step(abs(p.x), HALF.x + 3.);
	float band = clamp(along / w, -1., 1.) * inside, cross_band = clamp(across / w, -1., 1.);
	float lane = fract(sin(floor((p.x + wobble * .5) / 1.05) * 91.7) * 437.5) - .5;
	vec3 look = normalize(vec3(p.x, 0., p.y) - eye);
	// The cross cut turns towards nobody on the gantry, but it is still seen from there, as the blades that lie across are longer.
	float shine = band * look.z * .120 + cross_band * (-look.x * .09 + .055) + lane * .06;
	grass *= 1. - shine;
	grass *= vec3(1. - .20 * shine, 1., 1. + .35 * shine);
	// Looking flat over it one sees only the tips, which let the light through and are a fresher green.
	float flat_ = pow(1. - abs(look.y), 5.);
	grass = mix(grass, grass * vec3(1.08, 1.10, .86), flat_ * .8);

	// Studs tear out divots, a hand wide, wherever play goes, and most where it goes often: dark earth on one side, the loose sod, dry and pale, on the other.
	vec2 cell = floor(p / 1.9), dice = scatter(cell), hole = (fract(p / 1.9) - .25 - .5 * dice) * 1.9;
	float torn_ = fract(dice.x * 57.3 + dice.y * 91.7), size = .035 + .05 * dice.y;
	if (torn_ < .20 + .28 * exp(-pow(abs(p.x) / 30., 4.)) && abs(p.x) < HALF.x && abs(p.y) < HALF.y) {
		vec2 way = vec2(cos(dice.x * 40.), sin(dice.x * 40.));
		float soft = size * .5 + px, ragged = (near.g - .5) * .05, far = min(1., size / px);
		float open_ = smoothstep(size + soft, size - soft * .5, length(hole * vec2(1., 1.35)) + ragged), sod = smoothstep(size + soft, size - soft * .5, length(hole - way * size * 1.7) + ragged);
		grass = mix(grass, EARTH * .42, open_ * .70 * far);
		grass = mix(grass, grass * vec3(1.55, 1.28, 1.1), sod * .6 * far);
	}

	// Studs wear the goalmouths, the spots, the middle and the touchline where the assistant runs.
	vec2 q = abs(p);
	vec2 mouth = (q - vec2(50.4, 0.)) * vec2(.50, .30), box = (q - vec2(46.5, 0.)) * vec2(.16, .12);
	wear = .80 * exp(-dot(mouth, mouth)) + .26 * exp(-dot(box, box)) + .34 * exp(-dot(q - vec2(41.5, 0.), q - vec2(41.5, 0.)) * 1.1) + .30 * exp(-dot(q, q) * .22);
	wear += .30 * exp(-pow((q.y - 35.2) * 1.5, 2.)) * step(1.5, q.x);
	float torn = broad.g * .5 + near.g * .5 + near.r * .35;
	wear = clamp((wear * (.45 + 1.25 * torn) - .30) * 1.3, 0., .62);
	// Bruised before it is bare.
	grass = mix(grass, grass * vec3(1.42, 1.16, 1.05), smoothstep(0., .28, wear) * .75);
	grass = mix(grass, EARTH * (.75 + .5 * near.r), smoothstep(.16, .62, wear) * .75);
	return grass;
}
