shader_type spatial;
// Football boots. UV.x runs along the boot from the back of the heel (0) to the tip (1), UV.y around it: 0 and 1 are the line of the laces, .5 is the middle of the sole, and the outside
// of the foot comes first (tools/blender/footballer.py). Below .30 of the way from the sole to the laces lies the plate, an edge of its own. The laces are bands with UV.x from 2 on.
render_mode diffuse_burley, specular_schlick_ggx;
uniform vec3 upper : source_color = vec3(.05);
uniform vec3 accent : source_color = vec3(1., .35, .1);
uniform vec3 sole : source_color = vec3(.12);
// 0 a knitted boot, 1 one of smooth leather.
uniform float leather = 0.;
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;
instance uniform float dirt : instance_index(0) = 0.;

float line(float d, float w) { float soft_ = fwidth(d) + .0005; return 1. - smoothstep(w - soft_, w + soft_, abs(d)); }

void fragment() {
	float along = UV.x, round_ = abs(UV.y - .5) * 2.;      // 0 the sole, 1 the laces
	bool outside = UV.y < .5;
	float close = 1. - smoothstep(.002, .010, fwidth(UV.x));
	bool band = UV.x > 1.5;
	float rim = .30, plate = band ? 0. : 1. - smoothstep(rim - .004, rim + .004, round_);
	vec3 c = upper;
	// Two rising bars, the maker's mark, on both sides, and an accent that climbs the heel.
	float slant = along + (round_ - .5) * .22;
	float bars = max(line(slant - .47, .018), line(slant - .535, .018)) * smoothstep(rim + .02, rim + .05, round_) * (1. - smoothstep(.78, .82, round_)) * (outside ? 1. : .0);
	c = mix(c, accent, bars);
	float heel = 1. - smoothstep(-.012, .012, along + (round_ - .4) * .16 - .15);
	c = mix(c, accent, heel);
	// Tongue and laces.
	float inlay = smoothstep(.350, .362, along) * (1. - smoothstep(.635, .650, along)) * smoothstep(.835, .85, round_);
	c = mix(c, upper * .55, inlay);
	float lace = band ? 1. : 0.;
	// Woven, and in the shade under each other.
	c = mix(c, mix(accent, vec3(.80), .7) * (.82 + .18 * sin(UV.x * 160.)), lace);
	// Knit, or a few seams on leather. Ribs over the instep grip the ball.
	vec2 k = vec2(UV.x * 92., UV.y * 118.);
	k.x += .5 * mod(floor(k.y), 2.);
	float hole = (1. - smoothstep(.15, .38, length(fract(k) - .5))) * close * (1. - leather);
	float ribs = close * smoothstep(.62, .66, along) * (1. - smoothstep(.90, .94, along)) * smoothstep(.55, .62, round_) * (1. - inlay) * (.5 + .5 * sin(along * 260.));
	c *= 1. - .24 * hole - .10 * ribs;
	c = mix(c, sole * (outside ? 1. : .92), plate);
	// Where the upper is glued to the plate it is dark, and the lining shows around the ankle.
	c *= 1. - .45 * smoothstep(rim + .045, rim, round_) * (1. - plate) * (1. - lace);

	// Grass and earth stick to the plate, the toe and the edges.
	vec3 g = texture(grain, UV * vec2(2.3, 1.7)).rgb;
	float low = plate * .7 + smoothstep(.72, 1., along) * .35 + smoothstep(rim + .22, rim, round_) * .4;
	float mud = smoothstep(.62, 1.05, low * (.20 + dirt) + (g.r - .5) * .7 + (g.b - .5) * .3);
	c = mix(c, mix(vec3(.050, .062, .020), vec3(.085, .058, .034), g.g), mud * .75);
	ALBEDO = c * .92 + .004;
	ROUGHNESS = mix(mix(mix(.62, .30, leather), .34, plate), .9, max(mud, lace));
	SPECULAR = .42;
	// The knit and the laces stand off a little.
	float bump = lace * .6 - inlay * .4 - hole * .35 + ribs * .25;
	NORMAL_MAP = vec3(clamp(vec2(-dFdx(bump), dFdy(bump)) * .8 * close, -.4, .4) + .5, 1.);
	NORMAL_MAP_DEPTH = 1.;
}
