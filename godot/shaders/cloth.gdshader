shader_type spatial;
// Match kit. UV is the kit sheet, laid out like a tailor's pattern by tools/blender/kit.py. The folds are pictures of real drapes (tools/blender/folds.py): one as he stands, and
// others for running, for arms held up and for bending forward, which AthleteCloth.cs mixes by what his limbs do.
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;
// The direction of the cloth in red and green, how deep a place lies in blue.
uniform sampler2D stand : hint_default_white, filter_linear_mipmap_anisotropic;
uniform sampler2D run : hint_default_white, filter_linear_mipmap_anisotropic;
uniform sampler2D raise : hint_default_white, filter_linear_mipmap_anisotropic;
uniform sampler2D bow : hint_default_white, filter_linear_mipmap_anisotropic;
// How far away the nearest seam is (red), the seam down the side (green), and the edge of a cuff or a hem (blue), up to REACH metres.
uniform sampler2D seams : hint_default_white, filter_linear_mipmap_anisotropic;
// The second colour, the trim and the print.
uniform sampler2D sheet : hint_default_black, filter_linear_mipmap_anisotropic;
uniform sampler2D letters : source_color, hint_default_transparent, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec3 primary : source_color = vec3(.1, .3, .7);
uniform vec3 secondary : source_color = vec3(.2, .4, .8);
uniform vec3 trim : source_color = vec3(1.);
uniform vec3 print : source_color = vec3(1.);
uniform vec3 outline : source_color = vec3(0.);
// How wide the panel down each side, the cuff and the hem are, in metres.
uniform vec3 bands = vec3(.0, .012, .0);
// Cells of the page of letters: the player's, and the club's badge.
uniform vec2 cell;
uniform vec2 badge;
uniform bool lettered = true;
// Whether the sleeves end at the wrists.
uniform bool long_sleeves = false;
uniform bool captain = false;
uniform float seed = 0.;
// 0 shirt, 1 shorts, 2 socks.
uniform int part = 0;
// A tracksuit instead of a kit, for the people beside the pitch: a jacket with a zip, and trousers that fall over the shoes.
uniform bool suited = false;
// How far loose cloth trails behind the body, in metres, and the dirt of the match from 0 to 1.
instance uniform vec3 sway : instance_index(1) = vec3(0.);
instance uniform float dirt : instance_index(0) = 0.;
// How far he runs with the left leg ahead, with the right one, and how far his left and right arm are up; the same for the legs, and how far he bends forward.
instance uniform vec4 arms : instance_index(3) = vec4(0.);
instance uniform vec4 legs : instance_index(4) = vec4(0.);

// The same numbers as in kit.py and folds.py.
const float SPAN = 1.25, FLOOR = .86, BASE = .36, COLLAR = .965, SHOULDER = .345, LEGS = 1.6, SHORTS = .50, REACH = .064;

void vertex() {
	float v = 1. - UV.y, loose = 0.;
	if (part == 0) loose = v < SHOULDER ? .4 * smoothstep(.24, .12, v) : smoothstep(1.30, .92, (v - BASE) * SPAN + FLOOR) * step(v, COLLAR);
	else if (part == 1) loose = .8 * smoothstep(.95, .66, v * LEGS + SHORTS);
	// Cloth is pressed to the body on the side the air comes from and stands off on the other.
	float speed = length(sway), away = speed > .0001 ? clamp(dot(NORMAL, sway / speed) + .25, 0., 1.) : 0.;
	VERTEX += sway * loose * away;
	float wave = sin(TIME * 11. + seed * 40. + VERTEX.y * 19. + VERTEX.x * 9.) + .6 * sin(TIME * 17. + seed * 17. - VERTEX.y * 31. + VERTEX.z * 23.);
	VERTEX += NORMAL * wave * loose * speed * .10;
	if (suited) VERTEX += NORMAL * (part == 2 ? mix(.030, .019, smoothstep(0., .7, v)) : part == 0 ? .006 * step(v, COLLAR) : 0.);
}

// A box of the page of letters, placed on the sheet: centre and size in metres.
vec4 decal(vec2 at, vec2 where, vec2 centre, vec2 size, vec2 from, vec2 to) {
	vec2 q = (at - centre) / size + .5;
	if (any(lessThan(q, vec2(0.))) || any(greaterThan(q, vec2(1.)))) return vec4(0.);
	return texture(letters, where + mix(from, to, vec2(q.x, 1. - q.y)) * vec2(1. / 6., .25));
}

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * .1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(hash(i), hash(i + vec2(1., 0.)), f.x), mix(hash(i + vec2(0., 1.)), hash(i + vec2(1.)), f.x), f.y);
}

// A sock is about this wide around and this high, in metres.
const vec2 SOCK = vec2(.33, .37);

// How far the knit of a sock stands off, in metres. at: around the leg from the back, and up from the ankle.
float knit(vec2 at, float close) {
	// It slips down and gathers in rings above the boot, and a little under the turned band.
	float rings = noise(vec2(at.x * 6. + seed, at.y * 25. + sin(at.x * 6.283 + seed * 5.) * 1.3)) * .65 + noise(vec2(at.x * 11. - seed, at.y * 52. + sin(at.x * 12.57) * .8)) * .35;
	float slack = smoothstep(.36, .10, at.y) + .22 * smoothstep(.70, .82, at.y) * step(at.y, .88) + .06;
	// The guard's edge shows through at the front of the shin.
	vec2 plate = abs(vec2((at.x - .5) * SOCK.x, (at.y - .53) * SOCK.y)) - vec2(.036, .062);
	float guard = smoothstep(.010, -.006, length(max(plate, vec2(0.))) + min(max(plate.x, plate.y), 0.) - .016);
	// Fine ribs, wider ones on the band.
	float band = step(.885, at.y), rib = abs(fract(at.x * SOCK.x / mix(.0030, .0056, band)) - .5) * 2.;
	return rings * slack * .0040 * (1. - .75 * guard) + guard * .0016 + band * .0018 + smoothstep(.15, .85, rib) * mix(.0004, .0009, band) * close;
}

float value(vec3 c) { return dot(c, vec3(.3, .6, .1)); }

// Plain print takes the shirt's colour where it would vanish on the pattern.
vec3 legible(vec3 ink, vec3 under) { return mix(primary, ink, smoothstep(.10, .22, abs(value(sqrt(ink)) - value(sqrt(under))))); }

vec3 letter(vec3 c, vec4 l, vec3 fill) { return mix(c, mix(outline, fill, l.r), l.a); }

// The same place on the other half of him.
vec2 twin(vec2 uv) { return vec2((part == 0 && 1. - uv.y < SHOULDER ? 1. : uv.x < .5 ? .5 : 1.5) - uv.x, uv.y); }

// The folds of a drape: how the cloth is turned, and how deep it lies.
vec3 fold(sampler2D drape, vec2 uv) { return texture(drape, uv).rgb * vec3(2., 2., 1.) - vec3(1., 1., 0.); }
vec3 mirrored(sampler2D drape, vec2 uv) { return fold(drape, twin(uv)) * vec3(-1., 1., 1.); }

vec3 folded(vec2 uv) {
	// Half of the players have the shirt of the others in a mirror, so that no two next to each other show the same folds.
	vec3 rest = fract(seed * 1.7) < .5 ? fold(stand, uv) : mirrored(stand, uv);
	vec4 much = part == 0 ? arms : legs;
	float ahead = much.x + much.y, up = 0., forward = legs.z;
	if (part == 0) {
		// Each arm moves its own half of the shirt.
		bool sleeve = 1. - uv.y < SHOULDER;
		float right = sleeve ? step(.5, uv.x) : smoothstep(-.03, .03, uv.x < .5 ? .25 - uv.x : uv.x - .75);
		up = mix(much.z, much.w, right);
		ahead *= 1. - up;
		forward *= 1. - up;
	}
	forward *= 1. - .5 * min(ahead, 1.);
	float still = max(0., 1. - ahead - up - forward);
	vec3 all = rest * still;
	if (much.x > .01) all += fold(run, uv) * much.x * ahead / (much.x + much.y);
	if (much.y > .01) all += mirrored(run, uv) * much.y * ahead / (much.x + much.y);
	if (up > .01) all += fold(raise, uv) * up;
	if (forward > .01) all += fold(bow, uv) * forward;
	return all / (still + ahead + up + forward);
}

void fragment() {
	vec3 c = primary;
	float ink = 0., gather = 0., v = 1. - UV.y, hem = 1.;
	bool back = UV.x > .5;
	vec2 slope = vec2(0.);
	float deep = 1.;
	vec3 sewn = vec3(1.);
	if (part != 2) {
		vec3 f = v < COLLAR - .003 || part == 1 ? folded(UV) : vec3(0., 0., .72);
		slope = f.xy;
		// From the middle of the upper arm on a long sleeve lies over the arm: of the folds of the drape, which hung there in heaps, only a hint stays.
		if (long_sleeves && v < SHOULDER) slope *= mix(1., .22, smoothstep(.12, .22, (SHOULDER - .075 - v) * SPAN * 1.75));
		deep = clamp(f.z / .72, 0., 1.38);
		sewn = texture(seams, UV).rgb;
	}
	// Metres to the reader's right of the spine, and height.
	float x = (UV.x - (back ? .75 : .25)) * SPAN, z = (v - BASE) * SPAN + FLOOR;
	if (part == 0) {
		// A long sleeve is longer than its place on the sheet, and knows for itself how far it is to the cuff.
		bool lower_ = long_sleeves && UV2.y > 1.5;
		vec3 m = texture(sheet, lower_ ? vec2(UV.x, min(UV.y, .97)) : UV).rgb;
		c = mix(mix(c, secondary, m.r), trim, m.g);
		float soft_ = fwidth(sewn.g) + .004, thin = fwidth(sewn.b) + .004;
		if (v > SHOULDER) c = mix(c, trim, bands.x > 0. ? 1. - smoothstep(-soft_, soft_, sewn.g - bands.x / REACH) : 0.);
		c = mix(c, trim, bands.y > 0. ? 1. - smoothstep(-thin, thin, (lower_ ? UV2.x / REACH : long_sleeves && v < SHOULDER ? 1. : sewn.b) - (v < SHOULDER ? bands.y : bands.z) / REACH) : 0.);
		c = mix(c, legible(print, c), m.b);
		ink = m.b;
		if (suited) {
			c = mix(primary, secondary, step(1.40, z) * step(SHOULDER + .001, v));
			ink = 0.;
			if (!back) c = mix(c, print * .5, (1. - smoothstep(.0025, .0035, abs(x))) * step(SHOULDER + .001, v));
		}
		if (v > COLLAR - .003) {
			// Ribbed knit around the neck.
			gather = abs(fract(UV.x * 130.) - .5) * 2.;
			c = suited ? secondary : c;
		} else if (v < SHOULDER) {
			if (captain && !back) {
				// The armband lies above the cuff of the left arm, and at the same height on a long sleeve, which is drawn shorter on the sheet (LONG in tools/blender/kit.py).
				float up = long_sleeves ? (SHOULDER - .075 - v) * SPAN * 1.75 - .135 : sewn.b * REACH, band = step(.018, up) * step(up, .0615);
				float line = band * max(1. - smoothstep(.0205, .0215, up), smoothstep(.0580, .0590, up));
				c = mix(mix(c, vec3(.90, .72, .03), band), vec3(.02), line);
			}
		} else if (lettered && back) {
			vec4 name = decal(vec2(x, z), cell, vec2(0., 1.425), vec2(.33, .073), vec2(0.), vec2(1., .22));
			vec4 number = decal(vec2(x, z), cell, vec2(0., 1.235), vec2(.290, .275), vec2(.05, .24), vec2(.95, 1.));
			c = letter(letter(c, name, print), number, print);
			ink = max(ink, max(name.a, number.a));
		} else if (lettered || suited && !back) {
			vec4 crest = decal(vec2(x, z), badge, vec2(.088, 1.345), vec2(.080, .080), vec2(0.), vec2(1.));
			c = mix(c, crest.rgb, crest.a);
			ink = max(ink, crest.a);
		}
	} else if (part == 1) {
		z = v * LEGS + SHORTS;
		// Each leg has two pieces. Metres to the reader's right of the middle of this one.
		float piece = floor(UV.x * 4.);
		x = (UV.x - (piece + .5) * .25) * LEGS;
		float soft_ = fwidth(sewn.g) + .004;
		if (!suited) {
			c = mix(c, trim, 1. - smoothstep(-soft_, soft_, sewn.g - .017 / REACH));
			c = mix(c, trim, smoothstep(-soft_, soft_, sewn.g - .024 / REACH) * (1. - smoothstep(-soft_, soft_, sewn.g - .029 / REACH)));
		}
		if (lettered && !back) {
			vec4 number = decal(vec2(x, z), cell, vec2(-.030, .685), vec2(.085, .080), vec2(.05, .24), vec2(.95, 1.)) * step(piece, .5);
			vec4 crest = decal(vec2(x, z), badge, vec2(.030, .685), vec2(.060, .060), vec2(0.), vec2(1.)) * step(.5, piece);
			c = mix(c, print, number.r * number.a);
			c = mix(c, crest.rgb, crest.a);
			ink = max(number.a, crest.a);
		}
	} else if (!suited) {
		// A turned band in the second colour with two rings.
		c = mix(c, trim, step(.885, v));
		c = mix(c, primary, step(.912, v) * (1. - step(.930, v)) + step(.948, v) * (1. - step(.966, v)));
	}

	float seam = 0.;
	if (part == 2) {
		vec2 at = vec2(UV.x, v), step_ = vec2(.0009, .0009) / SOCK;
		float close = 1. - clamp(fwidth(UV.x) * SOCK.x / .0030 * 2.6, 0., 1.), here = knit(at, close);
		slope = -(vec2(knit(at + vec2(step_.x, 0.), close), knit(at + vec2(0., step_.y), close)) - here) / .0009;
		if (suited) {
			// Trousers crease where they meet the shoes.
			vec2 crease = vec2(UV.x * 5. + seed, v * 13.);
			float slack = .0045 * smoothstep(.75, .05, v), now = noise(crease);
			slope = -slack * vec2(noise(crease + vec2(.02, 0.)) - now, (noise(crease + vec2(0., .02)) - now) * 2.) / .0013;
		}
		// Little light reaches the grooves.
		gather = suited ? 0. : clamp(1. - here / .0032, 0., 1.) * .7;
	} else {
		// Where two pieces meet the cloth is folded under: a ridge, a groove, and a row of stitches on either side. The hem is turned up and stitched twice.
		float near = 1. - clamp(fwidth(UV.x) * SPAN / .0025, 0., 1.);
		float off = sewn.r * REACH, edge = sewn.b * REACH, dash = step(.35, fract((UV.x + UV.y) * SPAN / .0034));
		seam = near * (1. - smoothstep(.0004, .0016, off)) * .55;
		seam += near * dash * .35 * (1. - smoothstep(.0003, .0009, abs(off - .0042)));
		seam += near * dash * .35 * (1. - smoothstep(.0003, .0009, min(abs(edge - .0165), abs(edge - .0200))));
	}

	// The weave: rows of small stitches, open mesh down the sides. It melts into the colour with distance.
	vec2 k = UV * (part == 1 ? LEGS : SPAN) / .0021;
	k.x += .5 * mod(floor(k.y), 2.);
	float near = 1. - clamp(length(fwidth(k)) * .75, 0., 1.), hole = 1. - smoothstep(.14, .40, length((fract(k) - .5) * vec2(1., 1.25)));
	bool vent = part == 0 && v > SHOULDER && sewn.g * REACH < .035 && z < 1.32;
	float shade = 1.;
	if (part != 2) shade *= 1. - near * hole * (ink > .5 ? .04 : vent ? .50 : .22);
	shade *= 1. - (part == 2 ? .32 : .22 * (1. - clamp(fwidth(UV.x * 130.), 0., 1.))) * gather;
	c *= shade * (1. - seam);

	// Grass and earth from falls: most on the shorts, the socks and the tail of the shirt.
	vec3 g = texture(grain, UV * vec2(1.7, 2.3) + seed).rgb, fine = texture(grain, UV * 9. + seed).rgb;
	float low = part == 0 ? smoothstep(1.35, .88, z) * .55 + .12 : part == 1 ? .85 : 1. - .5 * v;
	float stain = smoothstep(.62, .30, g.r + .35 * (fine.b - .5) + (1. - dirt * low)) * .75;
	c = mix(c, mix(vec3(.060, .075, .020), vec3(.105, .070, .038), step(.5, fine.r)) * (.7 + .6 * fine.g), clamp(stain, 0., .7));
	// Sweat darkens the chest and the back.
	float wet = part == 0 && v > SHOULDER ? dirt * smoothstep(.17, .02, abs(x) + .12 * (g.g - .5)) * smoothstep(1.12, 1.30, z) : 0.;
	// No dye is as pure as the one on a screen.
	c = mix(vec3(value(c)), c, .90);
	// And coloured polyester gives back less of the light than white does.
	c = c * mix(.62, .86, smoothstep(.15, .75, min(c.r, min(c.g, c.b)))) + .005;
	// Fibres stand up from the surface and catch the light along its edges.
	float rim = pow(1. - clamp(dot(NORMAL, VIEW), 0., 1.), 3.);
	ALBEDO = c * (1. - .22 * wet) * (1. + .55 * rim) + .010 * rim;
	ROUGHNESS = mix(mix(part == 2 ? .95 : .80, .55, ink), .60, wet);
	SPECULAR = part == 2 ? .10 : .20;
	NORMAL_MAP = vec3(slope * .5 + .5, 1.);
	NORMAL_MAP_DEPTH = part == 2 ? 1. : 1.7;
	AO = part == 2 ? 1. - .3 * gather : clamp(deep * deep, 0., 1.);
	AO_LIGHT_AFFECT = .60;
	if (!FRONT_FACING) ALBEDO *= .35;
	// Polyester lets a little light through.
	BACKLIGHT = c * .10;
	// Inside the collar no light gets past the neck.
	float hidden = part == 0 ? smoothstep(.009, .017, v - COLLAR) : 0.;
	ALBEDO *= 1. - .6 * hidden;
	SPECULAR *= 1. - hidden;
	BACKLIGHT *= 1. - hidden;
}
