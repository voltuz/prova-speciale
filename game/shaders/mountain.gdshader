shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled;

// Far mountains: drawn without fog, faded toward the colour of the horizon by hand so they always show.
global uniform vec3 scene_light;
global uniform vec3 haze_light;
varying float fade;

void vertex() { fade = clamp(0.16 + length((MODEL_MATRIX * vec4(VERTEX, 1.0)).xz) / 9500.0, 0.0, 0.7); }
void fragment() { ALBEDO = mix(COLOR.rgb * scene_light, haze_light * mix(vec3(0.75), vec3(1.35, 1.10, 1.02), clamp(scene_light.g * 1.6, 0.0, 1.0)), fade); }
