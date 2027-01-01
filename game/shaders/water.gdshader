shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

uniform sampler2D tex : source_color, filter_nearest, repeat_enable;
uniform float speed = 0.35;
#include "res://shaders/flarelight.gdshaderinc"

void fragment() {
	vec2 a = UV + vec2(0.0, -TIME * speed);
	vec3 c = mix(texture(tex, a).rgb, texture(tex, UV * 0.6 + vec2(0.3, -TIME * speed * 0.7)).rgb, 0.5);
	ALBEDO = c * (0.8 + 0.5 * step(0.62, c.g));
	if (flare_count > 0) EMISSION = (ALBEDO + 0.1) * flare_light((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, vec3(0.0));
	ROUGHNESS = 1.0;
}
