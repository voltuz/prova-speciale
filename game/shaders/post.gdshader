shader_type canvas_item;

// Fewer colours with light ordered dithering, in the pixels of the 3D picture and not those of the monitor.
uniform sampler2D screen : hint_screen_texture, filter_nearest;
uniform vec2 grid = vec2(854.0, 480.0);
uniform float strength : hint_range(0.0, 1.0) = 0.5;

const float bayer[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);

void fragment() {
	ivec2 at = ivec2(SCREEN_UV * grid);
	vec3 c = texture(screen, (vec2(at) + 0.5) / grid).rgb;
	ivec2 p = at % 4;
	float d = bayer[p.y * 4 + p.x] / 16.0 - 0.47;
	vec3 q = floor(c * 31.0 + d + 0.5) / 31.0;
	COLOR = vec4(mix(c, q, strength), 1.0);
}
