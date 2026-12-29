shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled;

// Open water to the horizon: two drifting layers, small sparkles nearby, fading into the haze far out, and the path of
// light toward the sun or moon.
global uniform vec3 scene_light;
global uniform vec3 haze_light;
global uniform vec3 key_dir;
global uniform vec3 key_light;
uniform sampler2D tex : source_color, filter_nearest_mipmap, repeat_enable;
varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	float d = length(world - CAMERA_POSITION_WORLD);
	vec2 p = world.xz / 26.0;
	vec3 a = texture(tex, p + vec2(TIME * 0.012, TIME * 0.018)).rgb;
	vec3 b = texture(tex, p * 0.37 - vec2(TIME * 0.009, -TIME * 0.006)).rgb;
	vec3 c = mix(a, b, 0.55);
	float far = smoothstep(150.0, 3800.0, d);
	c = mix(c, vec3(0.045, 0.21, 0.34), smoothstep(60.0, 900.0, d) * 0.75) * scene_light * clamp(0.4 + scene_light.g * 1.5, 0.0, 1.0); // at night water is darker than the land
	c = mix(c, haze_light, far * far * 0.9);
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	vec3 wave = normalize(vec3((a.g - 0.28) * 0.7, 1.0, (b.g - 0.28) * 0.7));
	float path = pow(max(dot(wave, normalize(view + key_dir)), 0.0), 90.0) * (0.35 + 1.3 * smoothstep(0.25, 0.6, a.g));
	ALBEDO = c + key_light * path * 0.9 * (1.0 - 0.5 * far);
}
