shader_type spatial;
// The head of a man, painted from photographs (tools/blender/heads.py): skin that lets light in, and hair and beard that do not.
render_mode diffuse_burley, specular_schlick_ggx, sss_mode_skin;
// His colours, and in the alpha where hair grows.
uniform sampler2D colours : source_color, hint_default_white, filter_linear_mipmap_anisotropic;
// The shape of pores and creases (red and green) and how much a place shines (blue).
uniform sampler2D relief : hint_default_white, filter_linear_mipmap_anisotropic;
// The hair of the picture times this colour.
uniform vec3 dye = vec3(1.);
uniform float grey = 0.;
// How much lighter or darker than in the picture his skin is.
uniform float tan_ = 1.;
// Sweat, 0 to 1.
instance uniform float dirt : instance_index(0) = 0.;

void fragment() {
	// The grass throws green light up into the hollows of the eyes, which looked like paint. Only there: nose, lips and jaw live by their shadows.
	vec3 up = (VIEW_MATRIX * vec4(0., 1., 0., 0.)).xyz;
	float aside = abs(UV.x - .5), socket = smoothstep(.145, .125, aside) * smoothstep(.315, .345, UV.y) * smoothstep(.435, .405, UV.y);
	// The upper lip and the wings of the nose take a little of it, or they turn black.
	float lips = smoothstep(1.25, .85, length(vec2(aside / .062, (UV.y - .556) / .040))), wings = smoothstep(1.3, .8, length(vec2(aside / .045, (UV.y - .490) / .030)));
	NORMAL = normalize(NORMAL + up * max(-dot(NORMAL, up), 0.) * max(.75 * socket, max(.72 * lips, .30 * wings)));
	vec4 c = texture(colours, UV);
	vec3 r = texture(relief, UV).rgb;
	// The inside of the mouth lies in the lower left corner of the sheet.
	float mouth = step(UV.x, .178) * step(.898, UV.y), hair = c.a * (1. - mouth);
	ALBEDO = c.rgb * mix(tan_ * vec3(.90, .79, .70), vec3(1.), max(hair, mouth)) * mix(vec3(1.), dye, hair) * mix(1., .8, mouth);
	ALBEDO = mix(ALBEDO, vec3(dot(c.rgb, vec3(.5, .8, .5)) + .04), grey * hair);
	// How open the place lies (red of the vertex colours, heads.py): the hollows of the ears are darker, and redder as light goes through them.
	ALBEDO *= mix(vec3(.50, .26, .20), vec3(1.), COLOR.r);
	// Blood shows in the cheeks, on the nose and at the ears, more after a run. Without it a face is of one colour, like a doll's.
	float cheek = smoothstep(.055, .0, length((vec2(aside, UV.y) - vec2(.085, .475)) * vec2(1., .8))), nose = smoothstep(.035, .0, length(vec2(aside, UV.y - .475)));
	ALBEDO *= mix(vec3(1.), vec3(1.05, .90, .87), (1. - max(hair, mouth)) * clamp(.8 * cheek + .6 * nose, 0., 1.) * (.7 + .5 * dirt));
	NORMAL_MAP = vec3(r.rg, 1.);
	NORMAL_MAP_DEPTH = 1.45 - .5 * hair;
	// The forehead, the nose and the lips shine more than the cheeks, and more so when he sweats.
	// A film of sweat lies on it from the first minutes on, thickest on the forehead and the nose.
	ROUGHNESS = mix(mix(.57 - .20 * r.b - .13 * dirt, .72, hair), .85, mouth);
	SPECULAR = mix(mix(.40 + .15 * r.b, .18, hair), .08, mouth);
	SSS_STRENGTH = .36 * (1. - max(hair, mouth));
	AO = (1. - .4 * mouth) * COLOR.r;
	AO_LIGHT_AFFECT = .6;
}
