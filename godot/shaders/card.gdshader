shader_type canvas_item;
render_mode unshaded;
#include "card.gdshaderinc"

void fragment() {
	COLOR = vec4(dithered(lit(ground.rgb), FRAGCOORD.xy), ground.a * covered() * COLOR.a);
}
