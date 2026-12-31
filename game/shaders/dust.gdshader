shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled, cull_disabled;

// Clouds of dust behind the wheels: soft squares that face the camera. INSTANCE_CUSTOM: size in metres, density, a number of its own.
global uniform vec3 scene_light;
global uniform vec3 key_dir;
varying vec3 colour;
varying float dense;
varying float own;

void vertex() {
	own = INSTANCE_CUSTOM.z; dense = INSTANCE_CUSTOM.y; colour = COLOR.rgb;
	vec3 at = (MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float s = sin(own * 6.28), c = cos(own * 6.28); vec2 q = mat2(vec2(c, s), vec2(-s, c)) * VERTEX.xy;
	dense *= smoothstep(0.6, 3.5, -at.z); // never a wall right in front of the lens
	VERTEX = at + vec3(q * INSTANCE_CUSTOM.x, 0.0);
	POSITION = dense > 0.004 ? PROJECTION_MATRIX * vec4(VERTEX, 1.0) : vec4(2.0, 2.0, 2.0, 1.0);
}

void fragment() {
	vec2 q = (UV - 0.5) * 2.0; float r = length(q), a = atan(q.y, q.x);
	float ragged = 0.13 * sin(a * 3.0 + own * 40.0) + 0.09 * sin(a * 7.0 - own * 23.0);
	float body = clamp((1.0 - r * (1.05 + ragged)) * 1.6, 0.0, 1.0);
	// A few steps instead of a smooth ramp, with a pattern of dots between them, as on the old consoles.
	float grain = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))), alpha = body * dense;
	ALPHA = clamp(floor(alpha * 14.0 + grain) / 14.0, 0.0, 0.85);
	ALBEDO = colour * scene_light * (0.90 + 0.16 * body);
}
