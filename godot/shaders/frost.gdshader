shader_type canvas_item;
// Frosted glass: whatever lies behind, far out of focus, with stronger colours and a veil over it. What is drawn with it gives the shape. Red says
// whether it is glass, 1, or the shadow under it, 0, green how light the veil is, and blue how thick.
render_mode unshaded;

uniform sampler2D picture : hint_screen_texture, repeat_disable, filter_linear_mipmap;
// How far out of focus: this many patches make up the height of the picture.
const float PATCHES = 26.;
// How much stronger the colours are under a dark veil and under a light one, by feel: grass in the evening sun turns to mud when it is dark and strong.
const float UNDER_DARK = 1.15, UNDER_LIGHT = 1.7;

void fragment() {
	vec2 size = 1. / SCREEN_PIXEL_SIZE;
	float level = max(log2(size.y / PATCHES), 0.);
	vec2 patch = vec2(size.y / size.x, 1.) / PATCHES;
	vec3 seen = vec3(0.);
	for (int x = -2; x <= 2; x++)
		for (int y = -2; y <= 2; y++) {
			vec2 at = vec2(float(x), float(y));
			seen += exp(-.4 * dot(at, at)) * textureLod(picture, SCREEN_UV + at * patch, level).rgb;
		}
	// The sum of the weights above.
	seen /= 7.5319;
	seen = clamp(mix(vec3(dot(seen, vec3(.2126, .7152, .0722))), seen, mix(UNDER_DARK, UNDER_LIGHT, COLOR.g)), 0., 1.);
	COLOR.rgb = COLOR.r < .5 ? vec3(0.) : mix(seen, vec3(COLOR.g), COLOR.b);
}
