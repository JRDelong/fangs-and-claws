shader_type canvas_item;

uniform vec4 deep_ink : source_color = vec4(0.025, 0.03, 0.045, 1.0);
uniform vec4 forest_glow : source_color = vec4(0.035, 0.19, 0.13, 1.0);
uniform vec4 arcane_glow : source_color = vec4(0.17, 0.075, 0.20, 1.0);
uniform vec4 brass : source_color = vec4(0.62, 0.43, 0.20, 1.0);
uniform float ornament_opacity : hint_range(0.0, 0.25) = 0.09;

void fragment() {
	vec2 uv = UV;
	float forest = exp(-distance(uv, vec2(0.18, 0.78)) * 3.0);
	float arcane = exp(-distance(uv, vec2(0.88, 0.16)) * 3.2);
	vec3 color = deep_ink.rgb;
	color = mix(color, forest_glow.rgb, forest * 0.62);
	color = mix(color, arcane_glow.rgb, arcane * 0.38);

	float edge = smoothstep(0.0, 0.12, min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y)));
	float vignette = 0.72 + 0.28 * edge;
	color *= vignette;

	float frame_x = step(0.018, uv.x) * (1.0 - step(0.021, uv.x)) + step(0.979, uv.x) * (1.0 - step(0.982, uv.x));
	float frame_y = step(0.012, uv.y) * (1.0 - step(0.015, uv.y)) + step(0.985, uv.y) * (1.0 - step(0.988, uv.y));
	float frame = max(frame_x, frame_y) * ornament_opacity;

	vec2 center = uv - vec2(0.5);
	float radius = length(center);
	float ring = (1.0 - smoothstep(0.002, 0.006, abs(radius - 0.39))) * ornament_opacity * 0.34;
	float ray = (1.0 - smoothstep(0.001, 0.004, abs(center.x * 0.62 + center.y * 0.78))) * ornament_opacity * 0.10;
	float sigil = max(frame, max(ring, ray));
	color = mix(color, brass.rgb, sigil);

	COLOR = vec4(color, 1.0);
}
