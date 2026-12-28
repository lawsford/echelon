// Road surface for city streets and highways. UV = meters (across from center, along), UV2 = (half width, kind).
// Kind: 0 = city street, 1 = main road, 2 = highway.
shader_type spatial;
render_mode skip_vertex_transform, diffuse_burley, specular_schlick_ggx;

uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float meters_per_pixel = 1.0;
uniform float block_size;

instance uniform vec2 tile_origin;

varying vec2 world_xz;

vec3 srgb(float r, float g, float b) {
	return pow(vec3(r, g, b), vec3(2.2));
}

// Pixel coverage of a painted line, so thin markings fade out instead of shimmering when zoomed out
float stripe(float dist, float half_width) {
	float px = max(meters_per_pixel, 0.02);
	return clamp((half_width - dist) / px + 0.5, 0.0, 1.0) - clamp((-half_width - dist) / px + 0.5, 0.0, 1.0);
}

void vertex() {
	world_xz = VERTEX.xz + tile_origin;
	VERTEX = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	NORMAL = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	// The camera is orthographic, so pulling the road toward it hides z-fighting without moving it on screen
	VERTEX.z += UV2.y > 0.5 ? 1.0 : 0.6;
}

void fragment() {
	float half_width = UV2.x;
	float across = abs(UV.x);
	float along = UV.y;
	float edge = half_width - across;

	float wear = texture(noise_tex, world_xz / 47.0).r;
	float grain = texture(noise_tex, world_xz / 7.0).g;
	vec3 color = srgb(0.37, 0.37, 0.385) * (0.84 + 0.24 * wear) * (0.92 + 0.16 * grain);
	vec3 paint = srgb(0.86, 0.85, 0.80);

	if (UV2.y < 0.5) {
		vec2 to_cross = abs(mod(world_xz + block_size * 0.5, block_size) - block_size * 0.5);
		float crossing_dist = max(to_cross.x, to_cross.y);
		if (crossing_dist > half_width) {
			const float curb = 1.7;
			vec3 sidewalk = srgb(0.63, 0.61, 0.57) * (0.93 + 0.14 * grain);
			color = mix(color, sidewalk, clamp((curb - edge) / max(meters_per_pixel, 0.02) + 0.5, 0.0, 1.0));
			color = mix(color, srgb(0.74, 0.73, 0.70), stripe(abs(edge - curb), 0.12));

			float roadway = step(curb + 0.2, edge);
			float zebra = step(half_width + 0.8, crossing_dist) * step(crossing_dist, half_width + 3.6);
			zebra *= step(0.5, fract(UV.x / 1.1)) * (1.0 - smoothstep(0.3, 0.9, meters_per_pixel));
			color = mix(color, paint, zebra * roadway * 0.75);
			float dash = step(fract(along / 6.0), 0.5) * step(half_width + 5.0, crossing_dist);
			color = mix(color, paint, stripe(across, 0.08) * dash * 0.8);
		}
	} else {
		color = mix(color, paint, stripe(abs(edge - 0.9), 0.13));
		if (UV2.y > 1.5) {
			color = mix(color, paint, stripe(abs(across - 0.28), 0.10));
			color = mix(color, paint, stripe(abs(across - half_width * 0.48), 0.09) * step(fract(along / 12.0), 0.5));
		} else {
			color = mix(color, paint, stripe(across, 0.10) * step(fract(along / 9.0), 0.5));
		}
		color = mix(color, srgb(0.55, 0.52, 0.45), clamp((0.45 - edge) / max(meters_per_pixel, 0.02) + 0.5, 0.0, 1.0));
	}

	ALBEDO = color;
	ROUGHNESS = 0.90;
	SPECULAR = 0.25;
}
