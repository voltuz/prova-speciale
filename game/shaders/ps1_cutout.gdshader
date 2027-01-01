shader_type spatial;
render_mode diffuse_lambert, specular_disabled, cull_disabled;

// Grass, ferns and signs: like ps1.gdshader, with holes where the texture is transparent.
global uniform float ps1_wobble;
#include "res://shaders/flarelight.gdshaderinc"
uniform sampler2D tex : source_color, filter_nearest, repeat_disable, hint_default_white;
uniform vec4 tint : source_color = vec4(1.0);

void vertex() {
	vec4 clip = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	if (clip.w > 0.2) {
		vec2 grid = vec2(427.0, 240.0);
		clip.xy = mix(clip.xy, floor(clip.xy / clip.w * grid + 0.5) / grid * clip.w, ps1_wobble);
	}
	POSITION = clip;
}

void fragment() {
	vec4 c = texture(tex, UV);
	if (c.a < 0.5) discard;
	ALBEDO = c.rgb * tint.rgb * COLOR.rgb;
	if (flare_count > 0) EMISSION = ALBEDO * flare_light((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz));
	ROUGHNESS = 1.0;
}

// Lamps meet the road at a very flat angle. Rough ground throws part of that light back all the same, so it counts for more
// than the angle alone would give. Sun and moon are left as they are.
void light() {
	float n = max(dot(NORMAL, LIGHT), 0.0);
	if (!LIGHT_IS_DIRECTIONAL) n = n > 0.0 ? 0.22 + 0.78 * n : 0.0;
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI; // throws back
}
