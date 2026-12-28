shader_type spatial;
render_mode diffuse_lambert, specular_disabled, vertex_lighting;

// PS1-inspired surface: vertices snap to a coarse grid and textures warp slightly.
global uniform float ps1_wobble; // 0 = off, 1 = strong
global uniform float ps1_warp;   // 0 = off, 1 = fully affine

uniform sampler2D tex : source_color, filter_nearest, repeat_enable, hint_default_white;
uniform vec4 tint : source_color = vec4(1.0);

varying vec2 uv_w;
varying float w;

void vertex() {
	vec4 clip = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	uv_w = UV;
	w = 1.0;
	if (clip.w > 0.2) {
		vec2 grid = vec2(427.0, 240.0);
		vec2 snapped = floor(clip.xy / clip.w * grid + 0.5) / grid * clip.w;
		clip.xy = mix(clip.xy, snapped, ps1_wobble);
	}
	w = max(clip.w, 1.0);
	uv_w = UV * w;
	POSITION = clip;
}

void fragment() {
	vec2 uv = mix(UV, uv_w / w, ps1_warp);
	ALBEDO = texture(tex, uv).rgb * tint.rgb * COLOR.rgb;
	ROUGHNESS = 1.0;
}
