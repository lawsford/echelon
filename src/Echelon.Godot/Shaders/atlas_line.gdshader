// Strategic map line work (river, roads, borders at Levels A-C) that never gets thinner than a set pixel width.
// NORMAL = sideways direction, UV.x = side (-1..1), UV.y = meters along the line.
shader_type spatial;
render_mode unshaded, blend_mix, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec4 line_color : source_color;
uniform float true_half_width;
uniform float min_half_pixels;
uniform float dash_pixels = 0.0; // 0 = solid
uniform float meters_per_pixel = 1.0;

void vertex() {
	float half_width = max(true_half_width, min_half_pixels * meters_per_pixel);
	VERTEX.xz += NORMAL.xz * UV.x * half_width;
}

void fragment() {
	ALBEDO = line_color.rgb;
	ALPHA = line_color.a;
	if (dash_pixels > 0.0) {
		ALPHA *= step(fract(UV.y / (dash_pixels * meters_per_pixel)), 0.62);
	}
}
