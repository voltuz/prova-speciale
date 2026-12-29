shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, fog_disabled, shadows_disabled, cull_disabled;

// The glare around a lamp, always turned to the camera. Its size is the scale of the node or instance.
global uniform float lamps_lit;
uniform vec3 colour : source_color = vec3(1.0, 0.85, 0.6);
uniform float strength = 1.0;
uniform float street = 0.0; // 1: goes on and off with the street lamps
uniform float beam = 0.0;   // 0 shines all round, higher only toward -Z
varying float power;

void vertex() {
	vec3 at = MODEL_MATRIX[3].xyz, to = INV_VIEW_MATRIX[3].xyz - at; float d = length(to), size = length(MODEL_MATRIX[0].xyz); to /= max(d, 0.01);
	power = strength * mix(1.0, lamps_lit, street) * (beam > 0.0 ? pow(max(dot(to, -normalize(MODEL_MATRIX[2].xyz)), 0.0), beam) : 1.0) * (1.0 - smoothstep(200.0, 420.0, d));
	size *= 1.0 + d * 0.012;
	vec3 here = (VIEW_MATRIX * vec4(at + to * 0.25, 1.0)).xyz + vec3(VERTEX.xy * size, 0.0);
	POSITION = power > 0.004 ? PROJECTION_MATRIX * vec4(here, 1.0) : vec4(2.0, 2.0, 2.0, 1.0);
}

void fragment() {
	float r = length(UV - 0.5) * 2.0, a = max(0.0, 1.0 - r);
	ALBEDO = colour * power * (a * a * a * 0.55 + 1.0 - smoothstep(0.08, 0.22, r));
}
