shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled;

// Open water to the horizon: two drifting layers, small sparkles nearby, fading into the haze far out.
uniform sampler2D tex : source_color, filter_nearest_mipmap, repeat_enable;
uniform vec4 haze : source_color = vec4(0.61, 0.78, 0.91, 1.0);
varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	float d = length(world - CAMERA_POSITION_WORLD);
	vec2 p = world.xz / 26.0;
	vec3 a = texture(tex, p + vec2(TIME * 0.012, TIME * 0.018)).rgb;
	vec3 b = texture(tex, p * 0.37 - vec2(TIME * 0.009, -TIME * 0.006)).rgb;
	vec3 c = mix(a, b, 0.55);
	float far = smoothstep(150.0, 3800.0, d);
	c = mix(c, vec3(0.045, 0.21, 0.34), smoothstep(60.0, 900.0, d) * 0.75);
	ALBEDO = mix(c, haze.rgb, far * far * 0.9);
}
