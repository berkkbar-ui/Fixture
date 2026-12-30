shader_type spatial;
// Where a shot crosses the goal line (see Sight.cs): four short corners around as much room as it may stray, and a dot in the middle, seen through whoever stands in front of it.
render_mode unshaded, depth_test_disabled, cull_disabled, shadows_disabled;

uniform vec3 tint : source_color = vec3(1.);
// Half the size of the square and of the room in metres.
uniform vec2 half_size = vec2(1);
uniform vec2 spread = vec2(.5);
// 1 when the shot goes past the goal: the dot becomes a cross, so that the colour is not the only sign.
uniform float missed = 0;
uniform float strength = 1.;

void fragment() {
	vec2 at = (UV * 2.0 - 1.0) * half_size, q = abs(at), far = q - spread;
	float soft = max(fwidth(at.x), .004);
	// The outline of the room, and of it only what is near a corner.
	float outline = 1.0 - smoothstep(.026, .026 + soft, abs(max(far.x, far.y)));
	float arm = min(.32, .45 * min(spread.x, spread.y));
	float corner = step(-arm, far.x) * step(-arm, far.y);
	float middle = 1.0 - smoothstep(.055, .055 + soft, length(at));
	float across = (1.0 - smoothstep(.022, .022 + soft, abs(q.x - q.y) * .7)) * step(length(at), .16);
	ALBEDO = tint * 1.4;
	ALPHA = strength * max(outline * corner, mix(middle, across, missed));
}
