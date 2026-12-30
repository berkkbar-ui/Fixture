// The light that the lamps under the roof and the lit pitch throw into the stands. On photographs of floodlit grounds the people have an eighth to a third of the light of the
// pitch, the rows at the front the most. It comes from above the middle of the pitch and throws no shadows.
uniform vec3 spill = vec3(0.);

// world: a place in the stands. facing: which way its surface looks. sky: how much of the open it sees, 0 to 1.
vec3 spilled(vec3 world, vec3 facing, float sky) {
	float back = length(max(abs(world.xz) - vec2(54., 36.), 0.));
	float from = max(dot(facing, normalize(vec3(world.x * .35, 26., world.z * .2) - world)), 0.);
	return spill * from * (.30 + .70 * exp(-back / 26.)) * mix(.55, 1., sky);
}
