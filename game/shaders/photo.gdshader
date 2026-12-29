shader_type canvas_item;

// A coarse picture enlarged and moving slowly: every pixel keeps sharp edges, without crawling as plain enlarging does.
void fragment() {
	vec2 size = vec2(textureSize(TEXTURE, 0)), p = UV * size, seam = floor(p + 0.5);
	p = seam + clamp((p - seam) / max(fwidth(p), vec2(0.0001)), -0.5, 0.5);
	COLOR = textureLod(TEXTURE, p / size, 0.0) * COLOR;
}
