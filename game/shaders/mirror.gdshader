shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled;

// The glass of a side mirror with the picture of its own camera, turned round as a mirror does.
uniform sampler2D seen : source_color, filter_linear, hint_default_black;
uniform vec4 glass; // middle and half size, from behind the car
varying vec3 at;

void vertex() { at = VERTEX; }

void fragment() {
	vec2 q = (at.xy - glass.xy) / glass.zw; // what is on the right of the glass is on the left of a picture taken looking back
	ALBEDO = texture(seen, 0.5 - 0.5 * q).rgb * vec3(0.90, 0.93, 0.95) * (1.0 - 0.09 * dot(q, q));
}
