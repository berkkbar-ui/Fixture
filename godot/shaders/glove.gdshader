shader_type spatial;
// Goalkeepers' gloves. UV is the sheet of the hands, with the creases of the hand below. UV2 holds the distance from the wrist (.25 is the wrist, a quarter of a metre per unit) and how
// much a point faces out from the back of the hand.
render_mode diffuse_burley, specular_schlick_ggx;
uniform vec3 colour : source_color = vec3(.1, .6, .4);
uniform sampler2D relief : hint_default_white, filter_linear_mipmap_anisotropic;
uniform sampler2D grain : hint_default_white, filter_linear_mipmap, repeat_enable;
instance uniform float dirt : instance_index(0) = 0.;

float edge(float d, float w) { float soft_ = fwidth(d) + .0004; return smoothstep(w - soft_, w + soft_, d); }

void fragment() {
	float along = (UV2.x - .25) * .25, back = 1. - UV2.y;
	vec3 latex = vec3(.74, .75, .72), dark = vec3(.020, .022, .028);
	vec3 fine = texture(grain, UV * 23.).rgb;
	// The back: embossed foam in the keeper's colour with dark channels in it. The palm: pale latex that is rubbed grey. A dark strap at the wrist with a coloured pull tab.
	float outer = edge(back, .56), channel = (1. - edge(abs(fract(along / .021) - .5), .10)) * edge(along, .040);
	vec3 c = mix(latex * (.90 + .16 * fine.r), mix(colour * .92, dark, channel * .85), outer);
	float strap = 1. - edge(along, .008);
	c = mix(c, dark, strap);
	c = mix(c, colour, strap * edge(along, -.032) * (1. - edge(along, -.016)));
	float mud = smoothstep(.60, .95, texture(grain, UV * 2.1).r * .8 + dirt * .6 - outer * .15);
	ALBEDO = mix(c, vec3(.10, .085, .045), mud * .6);
	NORMAL_MAP = vec3(mix(vec2(.5), texture(relief, UV).rg, .35 * (1. - outer)), 1.);
	ROUGHNESS = mix(.62, .82, 1. - outer);
	SPECULAR = .3;
	AO = 1. - .35 * channel * outer;
}
