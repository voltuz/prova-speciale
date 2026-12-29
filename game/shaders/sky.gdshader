shader_type sky;

// Sun, moon in its phase, stars and the glow of dawn and dusk. SkyLight sets everything.
uniform vec3 zenith : source_color;
uniform vec3 haze : source_color;
uniform vec3 glow : source_color;
uniform float glow_strength;
uniform vec3 sun;
uniform vec3 sun_colour : source_color;
uniform float sun_shows;
uniform vec3 moon;
uniform float moon_shows;
uniform float stars;
uniform vec3 star_x;
uniform vec3 star_y;
uniform vec3 star_z;

float hash(vec3 p) { return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453); }
float noise(vec3 p) {
	vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
	           mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void sky() {
	vec3 d = EYEDIR; float up = max(d.y, 0.0);
	vec3 c = mix(haze, zenith, pow(up, 0.55));
	if (!AT_CUBEMAP_PASS) {
		// Dawn and dusk: a band along the horizon, strongest where the sun is
		float side = 0.5 + 0.5 * dot(normalize(d.xz + vec2(1e-5)), normalize(sun.xz + vec2(1e-5)));
		c = mix(c, glow, glow_strength * pow(side, 5.0) * exp(-up * 7.0) * 0.85);
		c = mix(c, mix(glow, vec3(0.5, 0.3, 0.6), 0.5), glow_strength * exp(-up * 9.0) * 0.18);
		if (stars > 0.0) {
			vec3 e = vec3(dot(d, star_x), dot(d, star_y), dot(d, star_z)); // turns with the Earth
			// One star in some cells of a cube around us
			vec3 a = abs(e); vec2 q; float face;
			if (a.x > a.y && a.x > a.z) { q = e.yz / a.x; face = e.x > 0.0 ? 1.0 : 2.0; } else if (a.y > a.z) { q = e.xz / a.y; face = e.y > 0.0 ? 3.0 : 4.0; } else { q = e.xy / a.z; face = e.z > 0.0 ? 5.0 : 6.0; }
			q = (q * 0.5 + 0.5) * 46.0; vec2 cell = floor(q); vec3 id = vec3(cell, face * 17.0);
			vec2 at = vec2(0.2) + 0.6 * vec2(hash(id), hash(id + 5.0)); float big = hash(id + 9.0);
			float light = big > 0.45 ? 0.10 + 1.3 * pow((big - 0.45) / 0.55, 7.0) : 0.0, size = 0.035 + 0.03 * light;
			float s = light * (1.0 - smoothstep(size * 0.4, size * 1.6, length(fract(q) - at)));
			vec3 tone = mix(vec3(1.0, 0.86, 0.72), vec3(0.78, 0.87, 1.0), hash(id + 13.0));
			float milky = exp(-pow(dot(e, vec3(-0.868, -0.198, 0.456)) * 4.2, 2.0)) * (0.35 + 0.9 * noise(e * 9.0)) * (0.5 + 0.7 * noise(e * 27.0));
			c += (tone * s + vec3(0.020, 0.024, 0.034) * milky) * stars * smoothstep(0.0, 0.22, d.y);
		}
		if (moon_shows > 0.0) {
			float m = dot(d, moon); const float R = 0.0068; // a little larger than life, as it seems to the eye
			vec3 right = normalize(cross(moon, vec3(0.0, 1.0, 0.0))), top = cross(right, moon); vec2 p = vec2(dot(d, right), dot(d, top)) / R; float r = length(p);
			if (m > 0.0 && r < 1.0) {
				vec3 n = normalize(right * p.x + top * p.y - moon * sqrt(1.0 - r * r)); // the side that faces us
				float day = smoothstep(-0.03, 0.12, dot(n, sun)), spots = 0.72 + 0.38 * noise(vec3(p * 2.3, 4.0));
				vec3 disc = mix(vec3(1.0, 0.72, 0.45), vec3(0.98, 0.96, 0.90), smoothstep(0.0, 0.3, moon.y)) * spots;
				c = mix(c, max(c, disc * day), moon_shows * (1.0 - smoothstep(0.88, 1.0, r)));
			}
			c += vec3(0.10, 0.13, 0.19) * pow(max(m, 0.0), 700.0) * moon_shows * 0.5;
		}
		float s = max(dot(d, sun), 0.0);
		c += sun_colour * sun_shows * (0.10 * pow(s, 24.0) + 0.35 * pow(s, 600.0));
		c = mix(c, mix(sun_colour, vec3(1.0), 0.55) * 1.6, sun_shows * smoothstep(0.99994, 0.99997, s));
	}
	COLOR = c;
}
