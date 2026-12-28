// Vorn River surface. UV.x = signed meters from the centerline, UV.y = meters downstream, COLOR.rg = flow direction.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_normal_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float river_half_width;
uniform float meters_per_pixel = 1.0;
uniform float flow_speed = 1.0; // 0 freezes the surface (Levels A-C carry no animation)

vec3 srgb(float r, float g, float b) {
	return pow(vec3(r, g, b), vec3(2.2));
}

vec2 ripple(sampler2D tex, vec2 uv) {
	return texture(tex, uv).rg - 0.5;
}

void fragment() {
	float t = TIME * flow_speed;
	vec2 flow_uv = vec2(UV.y, UV.x);

	float wobble = (texture(noise_tex, flow_uv / 130.0).r - 0.5) * 7.0;
	float shore = river_half_width + wobble - abs(UV.x);

	vec2 waves = ripple(detail_normal_tex, flow_uv / 41.0 - vec2(t * 0.035, 0.0)) * 0.9
			+ ripple(detail_normal_tex, flow_uv / 15.0 - vec2(t * 0.075, t * 0.010)) * 0.7
			+ ripple(detail_normal_tex, flow_uv.yx / 7.0 + vec2(t * 0.02, -t * 0.11)) * 0.4;
	vec2 dir = normalize(COLOR.rg * 2.0 - 1.0);
	vec2 side = vec2(-dir.y, dir.x);
	vec2 tilt = (dir * waves.x + side * waves.y) * 0.55;
	vec3 world_normal = normalize(vec3(tilt.x, 1.0, tilt.y));

	// Long streaks drawn out along the current
	float streak = texture(noise_tex, vec2(UV.y / 420.0 - t * 0.006, UV.x / 46.0)).r;
	float broken = texture(noise_tex, flow_uv / 23.0 - vec2(t * 0.05, 0.0)).g;

	float depth = smoothstep(0.0, 30.0, shore + (streak - 0.5) * 22.0);
	vec3 color = mix(srgb(0.36, 0.50, 0.46), srgb(0.13, 0.29, 0.37), depth);
	color *= 0.86 + 0.30 * streak;

	vec3 to_camera = (INV_VIEW_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz;
	float fresnel = pow(1.0 - clamp(dot(world_normal, to_camera), 0.0, 1.0), 2.5);
	color = mix(color, srgb(0.62, 0.73, 0.82), clamp(fresnel * 0.75, 0.0, 0.6));

	float glint = smoothstep(0.20, 0.42, waves.x + waves.y * 0.6) * (1.0 - smoothstep(0.5, 2.2, meters_per_pixel));
	color += srgb(0.80, 0.88, 0.92) * glint * 0.22;

	float foam = (1.0 - smoothstep(0.6, 3.4, shore - broken * 2.4)) * smoothstep(0.35, 0.62, broken + 0.12);
	foam *= 1.0 - smoothstep(0.6, 2.0, meters_per_pixel);
	color = mix(color, srgb(0.86, 0.90, 0.89), foam * 0.36);

	NORMAL = normalize((VIEW_MATRIX * vec4(world_normal, 0.0)).xyz);
	ALBEDO = color;
	ROUGHNESS = 0.12;
	SPECULAR = 0.55;
	ALPHA = smoothstep(-0.6, 1.6 + meters_per_pixel, shore) * mix(0.70, 0.97, smoothstep(0.0, 16.0, shore));
}
