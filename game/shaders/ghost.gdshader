shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;

// The ghost car, see-through by leaving out pixels in a fixed pattern. Real transparency flickered: its panels are sorted
// anew every frame, and up close they kept changing order.
global uniform vec3 scene_light;
uniform vec4 colour : source_color = vec4(0.45, 0.75, 1.0, 1.0);
uniform float strength : hint_range(0.0, 1.0) = 0.5;

const float bayer[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);

void fragment() {
	ivec2 p = ivec2(FRAGCOORD.xy) % 4;
	if (strength < (bayer[p.y * 4 + p.x] + 0.5) / 16.0) discard;
	ALBEDO = colour.rgb * (0.65 + 0.45 * NORMAL.y + 0.15 * NORMAL.x) * clamp(scene_light.g, 0.16, 1.0); // must not blind anyone at night
}
