shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

// PS1-inspired surface: vertices snap to a coarse grid and textures warp slightly. Light is worked out per pixel, or
// headlights would be blotches on the large triangles of the road.
global uniform float ps1_wobble; // 0 = off, 1 = strong
global uniform float ps1_warp;   // 0 = off, 1 = fully affine
global uniform float windows_lit; // share of windows with a light behind them
global uniform float lamps_lit;   // street lamps, 0 to 1
global uniform vec3 scene_light;
global uniform vec3 haze_light;
#include "res://shaders/flarelight.gdshaderinc"

uniform sampler2D tex : source_color, filter_nearest, repeat_enable, hint_default_white;
uniform vec4 tint : source_color = vec4(1.0);
uniform sampler2D lit : source_color, filter_nearest, repeat_enable, hint_default_black; // windows at night, 2 x 2 in one picture
uniform float shine = 0.0;        // glows by itself
uniform float shine_until = 99.0; // only in front of this z of the model, so that headlights glow and the lamps at the rear don't
uniform float shine_x = 0.0;      // only this far from the middle: the outer lamps are the dipped ones
uniform float gloss = 0.0;        // polished paint: 0 to 1
uniform float street = 0.0;       // glows with the street lamps

varying vec2 uv_w;
varying float w;
varying float glows;

void vertex() {
	vec4 clip = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	uv_w = UV;
	w = 1.0;
	glows = VERTEX.z < shine_until && abs(VERTEX.x) >= shine_x ? shine : 0.0;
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
	vec3 c = texture(tex, uv).rgb * tint.rgb * COLOR.rgb;
	ALBEDO = c;
	// Each house brings its own number in the alpha of its vertices, so every window decides for itself.
	float room = fract(sin(dot(vec3(floor(UV * 2.0), floor(COLOR.a * 255.0 + 0.5)), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	EMISSION = c * (glows + street * lamps_lit) + (room < windows_lit ? texture(lit, uv).rgb * (0.55 + 0.6 * fract(room * 17.0)) : vec3(0.0));
	if (flare_count > 0) EMISSION += c * flare_light((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz));
	ROUGHNESS = 1.0;
	if (gloss > 0.0) {
		// A made-up world stands in for the real one: bright just above the horizon, bluer and darker overhead, a dark road below.
		vec3 n = normalize(NORMAL), up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
		float high = dot(reflect(-VIEW, n), up), flat_ = 1.0 - clamp(dot(n, VIEW), 0.0, 1.0);
		vec3 sky = haze_light * mix(vec3(1.25), vec3(0.30, 0.42, 0.62), smoothstep(0.0, 0.55, high));
		vec3 seen = mix(scene_light * vec3(0.10, 0.10, 0.11), sky, smoothstep(-0.05, 0.05, high));
		float share = gloss * (0.045 + 0.34 * flat_ * flat_ * flat_ * flat_) * smoothstep(0.01, 0.16, max(c.r, max(c.g, c.b))); // grilles and black trim in the livery stay matt
		ALBEDO = c * (1.0 - share) * mix(1.0, mix(0.34, 0.90, smoothstep(-0.90, 0.85, dot(n, up))), gloss); // a flank sees half road, half sky, and white must not burn out
		EMISSION += seen * share;
	}
}

// Lamps meet the road at a very flat angle. Rough ground throws part of that light back all the same, so it counts for more
// than the angle alone would give. Sun and moon are left as they are.
void light() {
	float n = max(dot(NORMAL, LIGHT), 0.0);
	if (!LIGHT_IS_DIRECTIONAL) n = n > 0.0 ? 0.22 + 0.78 * n : 0.0;
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI; // throws back
	if (gloss > 0.0) SPECULAR_LIGHT += gloss * 0.30 * pow(max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0), 70.0) * ATTENUATION * LIGHT_COLOR;
}
