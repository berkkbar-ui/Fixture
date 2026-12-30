shader_type canvas_item;
render_mode unshaded;
#include "card.gdshaderinc"

void fragment() {
	COLOR = vec4(ground.rgb, ground.a * covered() * COLOR.a);
}
