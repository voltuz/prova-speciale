shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled;

// Far mountains: drawn without fog, faded toward the sky colour by hand so they always show.
uniform vec4 haze : source_color = vec4(0.70, 0.82, 0.92, 1.0);
varying float fade;

void vertex() { fade = clamp(0.16 + length((MODEL_MATRIX * vec4(VERTEX, 1.0)).xz) / 9500.0, 0.0, 0.7); }
void fragment() { ALBEDO = mix(COLOR.rgb, haze.rgb, fade); }
