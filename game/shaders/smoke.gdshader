shader_type spatial;
render_mode blend_mix, depth_draw_never, shadows_disabled, cull_disabled, skip_vertex_transform, specular_disabled;

// Smoke from flares and smoke cans. Each instance is one puff that is born at the source again and again; all of its way is worked out here. Headlights and flares light it.
// COLOR: the smoke. INSTANCE_CUSTOM: a number of its own, where in its life it is, how high it rises, density. First axis of the transform: where the wind takes it.
// The source of a flare glows: second axis = its light.
uniform float now = 0.0;
#include "res://shaders/flarelight.gdshaderinc"
varying vec3 colour;
varying vec3 glow;
varying float dense;
varying float own;

void vertex() {
	own = INSTANCE_CUSTOM.x; float life = 4.5 + 2.0 * own, age = fract(now / life + INSTANCE_CUSTOM.y); colour = COLOR.rgb;
	vec3 at = MODEL_MATRIX[3].xyz + MODEL_MATRIX[0].xyz * age * age + vec3(0.0, INSTANCE_CUSTOM.z * pow(age, 0.75), 0.0);
	at += vec3(sin(now * 0.7 + own * 40.0), 0.0, cos(now * 0.6 + own * 25.0)) * 0.35 * age;
	glow = MODEL_MATRIX[1].xyz * exp(-age * 5.0);
	float size = 0.22 + 1.9 * age, turn = own * 6.28 + now * 0.2, s = sin(turn), c = cos(turn);
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz; float d = -VERTEX.z; dense = INSTANCE_CUSTOM.w * smoothstep(0.0, 0.08, age) * (1.0 - smoothstep(0.35, 1.0, age)) * smoothstep(1.0, 5.0, d) * (1.0 - smoothstep(130.0, 190.0, d));
	VERTEX.xy += mat2(vec2(c, s), vec2(-s, c)) * (vec2(UV.x, 1.0 - UV.y) - 0.5) * size * (dense > 0.004 ? 1.0 : 0.0); NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	vec2 q = (UV - 0.5) * 2.0; float r = length(q), a = atan(q.y, q.x);
	float ragged = 0.13 * sin(a * 3.0 + own * 40.0) + 0.09 * sin(a * 7.0 - own * 23.0), body = clamp((1.0 - r * (1.05 + ragged)) * 1.5, 0.0, 1.0);
	float grain = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))), alpha = body * dense;
	ALPHA = clamp(floor(alpha * 14.0 + grain) / 14.0, 0.0, 0.7); ALBEDO = colour; EMISSION = colour * (0.05 + 0.5 * min(flare_light((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, vec3(0.0)), vec3(1.5))) + glow; ROUGHNESS = 1.0;
}

void light() { DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION * 0.16; } // from any side: smoke has none of its own
