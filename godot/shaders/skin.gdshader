shader_type spatial;
// Bare arms, hands and knees in the colour of the man's face, with the veins, tendons and creases that a sculptor gave them (tools/blender/limbs.py).
render_mode diffuse_burley, specular_schlick_ggx, sss_mode_skin;
// How light (red) and how red (green) a place is, half as large as it is, the pale palms (blue) and the nails (alpha).
uniform sampler2D limbs : hint_default_white, filter_linear_mipmap_anisotropic;
// The direction of the surface, and in blue how deep it lies.
uniform sampler2D relief : hint_default_white, filter_linear_mipmap_anisotropic;
// The sheet of his head, which keeps the colour of his skin in its lower right corner.
uniform sampler2D colours : source_color, hint_default_white, filter_linear_mipmap_anisotropic;
uniform float tan_ = 1.;
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;
// Long sleeves and trousers instead of bare limbs, for the people beside the pitch. UV2.x is 0 on a hand, a half on an arm and 1 on a leg.
uniform bool suited = false;
// A long-sleeved base layer under the shirt, for goalkeepers: the arm itself in cloth, so that nothing can come off it.
uniform bool sleeved = false;
uniform vec3 suit : source_color = vec3(.1);
// Sweat, 0 to 1.
instance uniform float dirt : instance_index(0) = 0.;

void vertex() {
	if (suited && UV2.x > .25) VERTEX += NORMAL * (UV2.x > .75 ? .030 : .014);
	if (sleeved && UV2.x > .25 && UV2.x < .75) VERTEX += NORMAL * .0025;
}

void fragment() {
	vec4 sheet = texture(limbs, UV);
	vec3 shape = texture(relief, UV).rgb;
	vec3 tone = textureLod(colours, vec2(.977, .967), 3.).rgb * tan_ * vec3(.90, .79, .70);
	// Palms stay pale on dark men.
	float dark = smoothstep(.30, .06, tone.r);
	vec3 skin = mix(tone, vec3(.46, .27, .19), .7 * dark * sheet.b) * sheet.r * 2.;
	// Blood shows where the skin is thin: it takes away green and blue and not red.
	skin.gb /= mix(1., sheet.g * 2., .85);
	// Legs see less of the sun than arms, and both have pores and fine hair.
	vec3 fine = texture(grain, UV * 41.).rgb;
	skin *= .95 + .10 * fine.r;
	skin = mix(skin, skin * vec3(1.16, 1.10, 1.08) + .015, sheet.a * .8);
	bool cloth = suited && UV2.x > .25 || sleeved && UV2.x > .25 && UV2.x < .75;
	ALBEDO = cloth ? suit : skin;
	NORMAL_MAP = vec3(cloth ? vec2(.5) : shape.rg, 1.);
	// The sculptor's hands are those of an older man: veins and tendons at two thirds.
	NORMAL_MAP_DEPTH = UV2.x < .25 ? .62 : .85;
	ROUGHNESS = cloth ? .85 : mix(.50 - .14 * dirt - .10 * (fine.g - .5), .30, sheet.a);
	SPECULAR = cloth ? .2 : .42;
	AO = cloth ? 1. : clamp(shape.b / .72, 0., 1.);
	AO_LIGHT_AFFECT = .4;
	SSS_STRENGTH = cloth ? 0. : .22;
}