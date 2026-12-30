shader_type spatial;
// The arrow over the head of the player under control: a small rounded triangle with a dark edge, always towards the camera and as large in the picture near
// and far, within limits.
render_mode unshaded, shadows_disabled, depth_draw_never, cull_disabled;

uniform vec3 tint : source_color = vec3(1.);
// Its share of the height of the picture.
uniform float size = .024;
// 1 for the one who is next: only its edge.
uniform float hollow = 0.;

void vertex() {
	vec3 middle = (MODELVIEW_MATRIX * vec4(0., 0., 0., 1.)).xyz;
	float high = clamp(-middle.z / PROJECTION_MATRIX[1][1] * 2. * size, .2, .9) * (1. - .3 * hollow);
	POSITION = PROJECTION_MATRIX * vec4(middle + vec3(VERTEX.xy * high, 0.), 1.);
}

void fragment() {
	vec2 p = (UV * 2. - 1.) * vec2(1.15, 1.);
	// Distance to a triangle that points down, with round corners.
	vec2 q = vec2(abs(p.x), p.y);
	float d = max(-q.y - .42, dot(q, normalize(vec2(1., .72))) - .4) - .16;
	float soft = fwidth(d) + .01;
	float body = smoothstep(soft, -soft, d + .13), edge = smoothstep(soft, -soft, d);
	ALBEDO = mix(vec3(.01, .02, .04), tint * 1.7 * (1. - .18 * smoothstep(-.5, .6, p.y)), body);
	float open = smoothstep(-soft, soft, d + .3);
	ALPHA = edge * mix(.72, 1., body) * mix(1., open * .85, hollow);
}
