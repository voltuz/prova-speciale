// The light of the flares in the crowd. There are far too many for real lights, so everything that is drawn adds them up by itself: CrowdFlares.cs puts those around
// the car into a small picture, one column each: first row place and reach, second row colour times strength. By day there are none, and this costs nothing.
global uniform sampler2D flare_spots : filter_nearest;
global uniform int flare_count;

// NORMAL as zero: from any side alike, for smoke.
vec3 flare_light(vec3 place, vec3 normal) {
	vec3 sum = vec3(0.0);
	for (int i = 0; i < flare_count; i++) {
		vec4 spot = texelFetch(flare_spots, ivec2(i, 0), 0); vec3 to = spot.xyz - place; float d = length(to) / spot.w;
		if (d >= 1.0) continue;
		float m = d * spot.w / 4.5, edge = 1.0 - d * d, facing = dot(normal, normal) < 0.01 ? 0.7 : 0.40 + 0.60 * dot(normal, to) / max(length(to), 0.01);
		sum += texelFetch(flare_spots, ivec2(i, 1), 0).rgb * max(facing, 0.0) * edge * edge / (1.6 + m * m);
	}
	return sum;
}
