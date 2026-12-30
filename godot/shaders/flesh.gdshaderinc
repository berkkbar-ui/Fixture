// What makes skin look like skin and not like wax, for faces (head.gdshader) and limbs (skin.gdshader): pores that break up the shine, blood that is nowhere spread evenly, and the
// sheen of somebody who has been running.

float speck(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * .1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

// Even noise from 0 to 1, without a direction and without a repeat.
float mottle(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(speck(i), speck(i + vec2(1., 0.)), f.x), mix(speck(i + vec2(0., 1.)), speck(i + vec2(1.)), f.x), f.y);
}

// How high the skin stands at a point, 0 to 1: pores, and the coarser weave of lines between them. cells: how many pores lie along the sheet.
float pores(vec2 uv, float cells) { return mottle(uv * cells) * .6 + mottle(uv * mat2(vec2(.8, .6), vec2(-.6, .8)) * cells * .47) * .4; }

// How much of them can still be seen: they fade where one is smaller than a point of the picture.
float discerned(vec2 uv, float cells) { return clamp(1.5 - max(length(dFdx(uv)), length(dFdy(uv))) * cells * 1.6, 0., 1.); }

// The slope of that, for a normal map.
vec2 pored(vec2 uv, float cells, float depth) {
	float near = discerned(uv, cells);
	if (near <= 0.) return vec2(0.);
	vec2 off = vec2(.45 / cells, 0.);
	return (pores(uv, cells) - vec2(pores(uv + off.xy, cells), pores(uv + off.yx, cells))) * depth * near;
}

// Blood and sun: patches of red, and pale ones between them. share: how strongly they show here. patches: how many lie along the sheet.
vec3 blooded(vec3 skin, vec2 uv, float share, float patches) {
	float red = (mottle(uv * patches) - .5) * .5 + (mottle(uv * patches * 4.3) - .5) * .35 + (mottle(uv * patches * 17.) - .5) * .25 + share;
	return skin * mix(vec3(1.), vec3(1.03, .80, .77), clamp(red, -.4, 1.) * .6);
}
