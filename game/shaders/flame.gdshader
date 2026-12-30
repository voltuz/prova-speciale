shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, fog_disabled, shadows_disabled, cull_disabled;

// One flame from an exhaust: a row of soft puffs that all face the camera, so it looks right from any side. The node stands at the
// end of the pipe and its +Z is the way out. UV2.x is the place of a puff in the row, 0 at the pipe and 1 at the tip.
uniform float age = 1.0;    // 0 to 1 over its life
uniform float reach = 0.5;  // metres
uniform float wide = 0.05;  // radius at the pipe
uniform float swept = 0.0;  // how far the wind carries it away over its life
uniform float power = 1.0;
uniform float seed = 0.0;
uniform vec3 hot : source_color = vec3(1.0, 0.9, 0.6);
uniform vec3 cool : source_color = vec3(1.0, 0.35, 0.05);
uniform vec3 root : source_color = vec3(1.0, 0.5, 0.1);
varying float heat;
varying float along;
varying float puff;

void vertex() {
	float s = UV2.x; along = s; puff = fract(sin(s * 91.7 + seed) * 4375.85) * 6.28; // no two alike
	// It shoots out at once, then lets go of the pipe and burns out from there.
	float front = 1.0 - pow(1.0 - min(age * 3.5, 1.0), 2.0), loose = smoothstep(0.30, 1.0, age);
	float at = mix(loose * 0.7, 1.0, s) * front;
	vec3 p = vec3(sin(seed * 5.1 + s * 3.0 + age * 5.0), cos(seed * 3.7 + s * 2.4 + age * 6.0), 0.0) * wide * 0.8 * s;
	p.z = at * reach + swept * age * (0.3 + 0.7 * s); p.y += reach * 0.10 * at * age;
	// A belly in the first half, and never so small that gaps open between the puffs
	float belly = sin(3.1416 * pow(clamp(at * 0.9 + 0.04, 0.0, 1.0), 0.75));
	float size = max(wide * (0.8 + 2.3 * belly), reach * front * 0.16) * (1.0 - 0.35 * loose) * (1.0 - 0.45 * s * s) * (0.88 + 0.24 * fract(puff * 3.3));
	heat = power * (0.62 - 0.30 * s) * (1.0 - smoothstep(0.45, 1.0, age));
	POSITION = heat > 0.004 ? PROJECTION_MATRIX * vec4((MODELVIEW_MATRIX * vec4(p, 1.0)).xyz + vec3(VERTEX.xy * size * 2.0, 0.0), 1.0) : vec4(2.0, 2.0, 2.0, 1.0);
}

void fragment() {
	vec2 q = (UV - 0.5) * 2.0;
	// Ragged edges that move, never as far as the edge of the square
	float ragged = 0.16 * sin(q.x * 6.0 + puff * 3.1 + age * 19.0) + 0.16 * sin(q.y * 7.0 - puff * 2.3 + age * 23.0);
	float a = clamp(1.0 - length(q) * (1.32 + ragged), 0.0, 1.0), middle = smoothstep(0.35, 0.9, a) * (1.0 - 0.6 * along);
	vec3 colour = mix(mix(cool, root, clamp(1.0 - along * 3.5, 0.0, 1.0) * (1.0 - age)), hot, middle);
	ALBEDO = colour * heat * a * a * (1.0 + 1.2 * middle);
}
