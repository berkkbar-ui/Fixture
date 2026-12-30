shader_type spatial;
// The head of a man, painted from photographs (tools/blender/heads.py): skin that lets light in, and hair and beard that do not.
render_mode diffuse_burley, specular_schlick_ggx, sss_mode_skin;
#include "flesh.gdshaderinc"
// His colours, and in the alpha where hair grows.
uniform sampler2D colours : source_color, hint_default_white, filter_linear_mipmap_anisotropic;
// The shape of pores and creases (red and green) and how much a place shines (blue).
uniform sampler2D relief : hint_default_white, filter_linear_mipmap_anisotropic;
// The hair of the picture times this colour.
uniform vec3 dye = vec3(1.);
uniform float grey = 0.;
// How much lighter or darker than in the picture his skin is.
uniform float tan_ = 1.;
// How ruddy he is, and how dark the shadow of a beard that he has shaved off, 0 to 1. Both his own.
uniform float ruddy = .4;
uniform float shaven = .3;
// Sweat, 0 to 1.
instance uniform float dirt : instance_index(0) = 0.;

// A soft patch of the face around a place on the sheet.
float patch_(vec2 uv, vec2 at, vec2 size) { return smoothstep(1.4, .3, length((uv - at) / size)); }

void fragment() {
	// The grass throws green light up into the hollows of the eyes, which looked like paint. Only there: nose, lips and jaw live by their shadows.
	vec3 up = (VIEW_MATRIX * vec4(0., 1., 0., 0.)).xyz;
	float aside = abs(UV.x - .5), socket = smoothstep(.145, .125, aside) * smoothstep(.315, .345, UV.y) * smoothstep(.435, .405, UV.y);
	// The upper lip and the wings of the nose take a little of it, or they turn black.
	float lips = smoothstep(1.25, .85, length(vec2(aside / .062, (UV.y - .556) / .040))), wings = smoothstep(1.3, .8, length(vec2(aside / .045, (UV.y - .490) / .030)));
	NORMAL = normalize(NORMAL + up * max(-dot(NORMAL, up), 0.) * max(.45 * socket, max(.60 * lips, .30 * wings)));
	vec4 c = texture(colours, UV);
	vec3 r = texture(relief, UV).rgb;
	// The inside of the mouth lies in the lower left corner of the sheet.
	float mouth = step(UV.x, .178) * step(.898, UV.y), hair = c.a * (1. - mouth), bare = 1. - max(hair, mouth);
	vec2 mirrored = vec2(aside, UV.y);
	// Cheeks, the tip of the nose and the ears are redder than the forehead and the chin, and more so after a run.
	float flush = .55 * patch_(mirrored, vec2(.105, .475), vec2(.075, .060)) + .60 * patch_(mirrored, vec2(0., .468), vec2(.034, .034)) + .35 * smoothstep(.27, .33, aside) * patch_(mirrored, vec2(.32, .42), vec2(.09, .12));
	vec3 skin = blooded(c.rgb * tan_, UV, flush * (.30 + .75 * ruddy + .5 * dirt) - .06, 9.);
	// A shaved beard: cool and a little darker along the jaw, the chin and the upper lip.
	float jaw = smoothstep(.505, .60, UV.y) * smoothstep(.80, .70, UV.y) * smoothstep(.235, .17, aside) * (1. - .85 * lips);
	jaw = max(jaw, .8 * patch_(mirrored, vec2(.02, .522), vec2(.075, .018)));
	skin *= mix(vec3(1.), vec3(.76, .81, .86) * (.86 + .28 * mix(.5, mottle(UV * 900.), discerned(UV, 900.))), jaw * shaven);
	ALBEDO = mix(skin, c.rgb * mix(vec3(1.), dye, hair) * mix(1., .55, mouth), max(hair, mouth));
	ALBEDO = mix(ALBEDO, vec3(dot(c.rgb, vec3(.5, .8, .5)) + .04), grey * hair);
	// The painted relief carries the creases, and on top of it come pores.
	vec2 fine = pored(UV, 560., .10);
	NORMAL_MAP = vec3(clamp(r.rg + fine * bare, 0., 1.), 1.);
	NORMAL_MAP_DEPTH = 1.55 - .5 * hair;
	// The forehead, the nose and the lips shine more than the cheeks. Between the pores skin is glossy and in them it is not, which is what tells it from wax.
	float pore = mix(.5, pores(UV, 560.), discerned(UV, 560.)), oily = clamp(r.b + .25 * patch_(mirrored, vec2(0., .30), vec2(.12, .08)) + .3 * patch_(mirrored, vec2(0., .44), vec2(.03, .07)), 0., 1.);
	float shine = .62 - .22 * oily + .30 * (pore - .5) + .10 * (mottle(UV * 23.) - .5);
	ROUGHNESS = mix(mix(clamp(shine - .14 * dirt, .28, .9), .62, hair), .85, mouth);
	SPECULAR = mix(mix(.42 + .10 * oily, .22, hair), .08, mouth);
	// Sweat lies on it as a film of its own, in beads.
	CLEARCOAT = bare * dirt * .55 * smoothstep(.40, .75, mottle(UV * 60.) * .6 + mottle(UV * 170.) * .4 + .25 * oily);
	CLEARCOAT_ROUGHNESS = .22;
	SSS_STRENGTH = .42 * bare;
	// Ears and nostrils glow against the sun.
	SSS_TRANSMITTANCE_COLOR = vec4(.75, .13, .06, .35 * bare);
	SSS_TRANSMITTANCE_DEPTH = .035;
	AO = (1. - .75 * mouth) * mix(1., .80, socket);
	AO_LIGHT_AFFECT = .55;
}
