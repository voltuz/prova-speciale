shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, fog_disabled, shadows_disabled, cull_disabled;

// A hand-held flare: its glare, and the sparks that drop from it. COLOR is the light; INSTANCE_CUSTOM: a number of its own, 0 glare or 1 spark, size.
uniform float now = 0.0;
varying vec3 light;
varying float spark;

void vertex() {
	float own = INSTANCE_CUSTOM.x, size = INSTANCE_CUSTOM.z; spark = INSTANCE_CUSTOM.y; vec3 at = MODEL_MATRIX[3].xyz;
	float flicker = 0.82 + 0.12 * sin(now * 31.0 + own * 50.0) + 0.10 * sin(now * 47.0 + own * 90.0);
	if (spark > 0.5) {
		float t = fract(now * (1.1 + 0.5 * own) + own * 7.0), turn = (own * 13.0 + floor(now * (1.1 + 0.5 * own) + own * 7.0)) * 2.4;
		at += vec3(cos(turn) * 0.35 * t, 0.25 * t - 1.9 * t * t, sin(turn) * 0.35 * t); flicker = 1.0 - t;
	}
	vec3 to = INV_VIEW_MATRIX[3].xyz - at; float d = length(to); to /= max(d, 0.01);
	light = COLOR.rgb * flicker * (1.0 - smoothstep(220.0, 330.0, d)) * smoothstep(0.5, 2.5, d); size *= mix(1.0 + d * 0.014, 1.0 + d * 0.05, spark);
	POSITION = PROJECTION_MATRIX * vec4((VIEW_MATRIX * vec4(at + to * 0.12, 1.0)).xyz + vec3(VERTEX.xy * size, 0.0), 1.0);
}

void fragment() {
	float r = length(UV - 0.5) * 2.0, a = max(0.0, 1.0 - r), core = 1.0 - smoothstep(0.05, 0.17, r);
	ALBEDO = spark > 0.5 ? light * 1.6 * step(r, 0.7) : light * (a * a * a * 0.9) + mix(light, vec3(1.0), 0.75) * core * 1.5;
}
