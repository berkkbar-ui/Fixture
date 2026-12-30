shader_type spatial;
// Short hair as it stands off the head: the skin of the scalp drawn a few times more, each time further out and with fewer hairs left. Only for heads that are near (AthleteLook.cs).
render_mode diffuse_burley, specular_schlick_ggx, cull_back;
uniform sampler2D colours : source_color, hint_default_white, filter_linear_mipmap_anisotropic;
uniform vec3 dye = vec3(1.);
uniform float grey = 0.;
// 0 at the skin, 1 at the tips, and how long the hair is, in metres.
uniform float layer = .5;
uniform float tall = .0065;

varying float scalp;

void vertex() {
	// Only on the scalp: the picture marks the lips, the nostrils and the ears like hair.
	scalp = clamp(smoothstep(.40, .33, UV.y) + smoothstep(.34, .39, abs(UV.x - .5)) * smoothstep(.62, .50, UV.y), 0., 1.);
	VERTEX += NORMAL * layer * tall * scalp * textureLod(colours, UV, 3.).a;
}

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * .1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

void fragment() {
	vec4 c = texture(colours, UV);
	// One hair to a cell, a millimetre wide, bent a little further to the front with each layer.
	vec2 at = UV * vec2(620., 450.) + vec2(sin(UV.y * 40.) * 1.2, 2.2) * layer, cell = floor(at);
	float high = .35 + .65 * hash(cell), near = length(fract(at) - .5 - .25 * (vec2(hash(cell + 7.), hash(cell + 13.)) - .5));
	if (scalp < .3 || c.a < .45 || high * smoothstep(.45, .8, c.a) < layer || near > .52 * (1. - .75 * layer)) discard;
	vec3 hair = c.rgb * dye * mix(.62, 1.30, layer) * (.75 + .5 * hash(cell + 3.));
	// Where hair thins out the picture shows skin between it, whose red would light up as sparks at the temples.
	hair = mix(vec3(dot(hair, vec3(.35, .5, .15))) * vec3(.72, .60, .48), hair, smoothstep(.55, .95, c.a));
	ALBEDO = mix(hair, vec3(dot(hair, vec3(.5, .8, .5)) + .04), grey);
	ROUGHNESS = .62;
	SPECULAR = .22;
	BACKLIGHT = hair * .08;
}