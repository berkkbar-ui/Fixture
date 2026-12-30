// What the pitch looks like at a point, for the ground (turf.gdshader) and for the blades that stand on it (blades.gdshader): bands, wear and painted lines in world metres.
uniform sampler2D blades : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D bumps : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise : filter_linear_mipmap_anisotropic, repeat_enable;
const vec2 HALF = vec2(52.5, 34.);
const float PAINT = .06;       // half the width of a line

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

// A sheet laid in overlapping six-sided pieces, each shifted by chance, so that neither a repeat nor the edge of a piece can be seen (after Mikkelsen, Practical Real-Time
// Hex-Tiling, 2022). size: of a piece, in sheets.
vec3 pieced(sampler2D sheet, vec2 uv, float size) {
	vec2 dx = dFdx(uv), dy = dFdy(uv), at = uv / size;
	vec2 skewed = vec2(at.x - at.y * .57735027, at.y * 1.15470054), base = floor(skewed), f = fract(skewed);
	float third = 1. - f.x - f.y, up = step(third, 0.);
	// How near each of the three pieces is, sharpened so that two of them rarely mix.
	vec3 w = up < .5 ? vec3(third, f.y, f.x) : vec3(-third, 1. - f.x, 1. - f.y);
	vec2 a = base + up, b = base + vec2(0., 1.), c = base + vec2(1., 0.);
	w = pow(max(w, 0.), vec3(5.));
	w /= w.x + w.y + w.z;
	return textureGrad(sheet, uv + scatter(a), dx, dy).rgb * w.x + textureGrad(sheet, uv + scatter(b), dx, dy).rgb * w.y + textureGrad(sheet, uv + scatter(c), dx, dy).rgb * w.z;
}

// Which way a strip was mown at a point: 1 or -1, soft over a hand's breadth where two meet. 5.25 m along the pitch, as many as fit it exactly.
float mown(float at, float width, float px) {
	float edge = sin(at * 3.14159265 / width);
	return clamp(edge / (.035 + px * .7), -1., 1.);
}

// The colour of the grass at a point. px: how much of the pitch a point of the picture covers, eye: where it is seen from on the ground, fine: the blades from close by,
// plain: their mean, grain: the finest light and dark that the stand still sees, about 0. wear comes back as the share of bare earth.
vec3 lawn(vec2 p, float px, vec2 eye, vec3 fine, vec3 plain, float grain, out float wear) {
	// Close by the blades give the light and the dark. The hue is that of ryegrass in the sun as a camera sees it, and not of a crayon: more red than one thinks, and little blue.
	float value = dot(fine, vec3(.3, .6, .1)) / dot(plain, vec3(.3, .6, .1));
	vec3 grass = vec3(.043, .104, .024) * mix(value, 1., smoothstep(.012, .05, px) * .85);
	// Dead blades among the green ones.
	grass = mix(grass, vec3(.20, .19, .075) * value, .55 * smoothstep(.04, .22, fine.r - .82 * fine.g) * (1. - smoothstep(.004, .02, px)));

	// What the stand still sees of the blades is a grain as fine as its picture. Broader than a hand the grass of a stadium is even, but for the slow drift of soil and shade.
	vec2 turned = mat2(vec2(.8, .6), vec2(-.6, .8)) * p;

	float drift = texture(noise, p * .0115 + .2).r + .6 * texture(noise, turned * .031).b - .8;
	grass *= 1. + .30 * grain;
	grass *= 1. + .22 * drift;
	grass = mix(grass, grass * vec3(1.16, 1.0, .84), clamp(.5 + 1.8 * drift, 0., 1.) * .32);

	// The mower lays the blades down one way in one strip and the other way in the next. Seen from behind they show their shining backs, seen from the front their shaded tips: so a strip is
	// light or dark by where one stands, and the difference fades as one looks across the way it was mown.
	float edge = (texture(noise, p * .23).b - .5) * .16;
	vec2 look = normalize(p - eye + .001);
	float along = mown(p.x + edge, 5.25, px) * step(abs(p.x), HALF.x + 2.6), across = mown(p.y + edge + 2.8333, 5.6667, px);
	float bent = -.120 * along * look.y + .050 * across * look.x;
	grass *= (1. + bent) * mix(vec3(1.), vec3(1.05, 1., .90), clamp(bent * 5., -1., 1.) * .5 + .5);

	// Studs wear the goalmouths, the spots and the touchline where the assistant runs.
	vec2 q = abs(p);
	float worn = texture(noise, p * .37 + .1).r * .65 + texture(noise, turned * 1.9).g * .35;
	wear = .85 * exp(-dot((q - vec2(50.9, 0.)) * vec2(.46, .24), (q - vec2(50.9, 0.)) * vec2(.46, .24)));
	wear += .40 * exp(-dot(q - vec2(41.5, 0.), q - vec2(41.5, 0.)) * .9) + .22 * exp(-dot(q, q) * .22);
	wear += .30 * exp(-pow((q.y - 35.2) * 1.7, 2.));
	// Scuffs of an hour of football, thickest where most of it is played.
	wear += .10 * exp(-dot(p * vec2(.028, .040), p * vec2(.028, .040))) * smoothstep(.60, .72, texture(noise, p * .53 + .77).b);
	wear = clamp(wear * smoothstep(.22, .74, worn + .30 * wear), 0., .72);
	grass = mix(grass, mix(vec3(.17, .155, .075), vec3(.115, .083, .048), smoothstep(.25, .7, wear)) * (.72 + .56 * value * .5 + .25 * grain), wear);
	return grass;
}
