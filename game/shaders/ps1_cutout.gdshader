shader_type spatial;
render_mode diffuse_lambert, specular_disabled, vertex_lighting, cull_disabled;

// Grass, ferns and signs: like ps1.gdshader, with holes where the texture is transparent.
global uniform float ps1_wobble;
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
	ROUGHNESS = 1.0;
}
