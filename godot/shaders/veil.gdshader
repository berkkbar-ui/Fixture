shader_type canvas_item;
// The same as card.gdshader over what lies behind it, far out of focus: for the bar at the top, menus and what opens over a page.
render_mode unshaded;
#include "card.gdshaderinc"
uniform sampler2D picture : hint_screen_texture, repeat_disable, filter_linear_mipmap;
// This many patches make up the height of the picture.
const float PATCHES = 26.;

void fragment() {
	vec2 size = 1. / SCREEN_PIXEL_SIZE;
	float level = max(log2(size.y / PATCHES), 0.);
	vec2 patch = vec2(size.y / size.x, 1.) / PATCHES;
	vec3 seen = vec3(0.);
	for (int x = -2; x <= 2; x++)
		for (int y = -2; y <= 2; y++)
			seen += exp(-.4 * float(x * x + y * y)) * textureLod(picture, SCREEN_UV + vec2(float(x), float(y)) * patch, level).rgb;
	// The sum of the weights above.
	seen /= 7.5319;
	COLOR = vec4(dithered(lit(mix(seen, ground.rgb, ground.a)), FRAGCOORD.xy), covered() * COLOR.a);
}
