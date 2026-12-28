// Theater ground: natural materials up close (Levels D-E), relief-shaded atlas from afar (Levels A-B), blended at C.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// R = visual height (m), G = signed distance to river centerline (m), B = urban cover, A = forest cover
uniform sampler2D field_tex : filter_linear, repeat_disable;
// R = dynamic territorial control in [-1.0 (Valdoria) .. 0.0 (Unclaimed) .. +1.0 (Korsenia)]
uniform sampler2D control_tex : filter_linear, repeat_disable;
uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_normal_tex : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec2 field_texels;
uniform float field_cell;
uniform vec2 theater_size;
uniform vec4 nation_rect; // min x, min z, max x, max z
uniform float river_half_width;
uniform float street_river_clearance;
uniform float block_size;
uniform float street_half_width;
uniform vec3 backdrop_color : source_color;

uniform float meters_per_pixel = 1.0;
uniform float atlas_blend = 0.0;      // 0 = natural ground, 1 = strategic atlas
uniform float footprint_blend = 0.0;  // 1 = paint city blocks because real buildings are not streamed in

instance uniform vec2 tile_origin;
instance uniform float mesh_relief = 0.0; // 1 = also shade by the mesh's own slope (road embankments)

varying vec2 world_xz;
varying vec2 mesh_slope;

vec3 srgb(float r, float g, float b) {
	return pow(vec3(r, g, b), vec3(2.2));
}

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

vec2 hash22(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

vec4 field_at(vec2 world) {
	return texture(field_tex, (world / field_cell + 0.5) / field_texels);
}

vec3 crop_color(float pick) {
	if (pick < 0.36) return srgb(0.41, 0.50, 0.25);
	if (pick < 0.56) return srgb(0.49, 0.56, 0.31);
	if (pick < 0.71) return srgb(0.66, 0.60, 0.38);
	if (pick < 0.82) return srgb(0.47, 0.39, 0.29);
	if (pick < 0.95) return srgb(0.31, 0.42, 0.21);
	return srgb(0.71, 0.67, 0.30);
}

// Central European strip fields: irregular parcels, each split into parallel strips of one crop.
vec3 farmland(vec2 world, out float hedge) {
	const float parcel_size = 330.0;
	vec2 p = world / parcel_size;
	vec2 n = floor(p);
	vec2 f = p - n;
	float d1 = 8.0;
	float d2 = 8.0;
	vec2 id = n;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 r = g + 0.1 + 0.8 * hash22(n + g) - f;
			float d = dot(r, r);
			if (d < d1) {
				d2 = d1;
				d1 = d;
				id = n + g;
			} else if (d < d2) {
				d2 = d;
			}
		}
	}
	float parcel_edge = (sqrt(d2) - sqrt(d1)) * 0.5 * parcel_size;

	vec2 rnd = hash22(id + 17.0);
	float angle = rnd.x * PI;
	vec2 dir = vec2(cos(angle), sin(angle));
	float across = dot(world, dir);
	float strip_width = mix(42.0, 86.0, rnd.y);
	float strip = across / strip_width;
	float strip_edge = min(fract(strip), 1.0 - fract(strip)) * strip_width;

	vec3 strip_color = crop_color(hash12(vec2(floor(strip), id.x * 7.0 + id.y * 131.0)));
	float rows = sin(across * TAU / 2.8) * (1.0 - smoothstep(0.22, 0.65, meters_per_pixel));
	strip_color *= 1.0 + rows * 0.07;

	vec3 parcel_color = mix(srgb(0.45, 0.53, 0.28), crop_color(rnd.y), 0.45);
	vec3 color = mix(strip_color, parcel_color, smoothstep(9.0, 24.0, meters_per_pixel));

	float line = max(meters_per_pixel, 1.0);
	float strip_line = clamp((0.7 - strip_edge) / line + 0.5, 0.0, 1.0) * min(1.0, 1.4 / line);
	hedge = clamp((2.6 - parcel_edge) / line + 0.5, 0.0, 1.0) * min(1.0, 5.0 / line);
	return mix(color, srgb(0.38, 0.42, 0.25), strip_line * 0.7);
}

vec3 urban_ground(vec2 world, float river_dist, float grain) {
	vec2 to_street = abs(mod(world + block_size * 0.5, block_size) - block_size * 0.5);
	float street_dist = min(to_street.x, to_street.y);
	vec2 inner = mod(world, block_size);
	vec2 plot = clamp(floor((inner - 4.0) / 28.0), vec2(0.0), vec2(1.0));
	vec2 plot_id = floor(world / block_size) * 2.0 + plot;
	float pick = hash12(plot_id + 5.0);
	float has_street = step(street_river_clearance, river_dist);

	vec3 lawn = srgb(0.40, 0.49, 0.27) * (0.88 + 0.26 * grain);
	vec3 paving = srgb(0.60, 0.58, 0.54) * (0.93 + 0.14 * grain);
	vec3 gravel = srgb(0.56, 0.52, 0.45) * (0.88 + 0.24 * grain);
	vec3 ground = pick < 0.80 || river_dist < street_river_clearance + 32.0 ? lawn : (pick < 0.91 ? paving : gravel);

	float aa = max(meters_per_pixel, 0.05);
	float sidewalk = clamp((street_half_width + 2.2 - street_dist) / aa + 0.5, 0.0, 1.0) * step(street_river_clearance + 14.0, river_dist);
	vec2 slab = abs(fract(world / 1.5) - 0.5) * 1.5;
	float joint = smoothstep(0.65, 0.75, max(slab.x, slab.y)) * (1.0 - smoothstep(0.06, 0.18, meters_per_pixel));
	ground = mix(ground, paving * (1.0 - 0.16 * joint), sidewalk);

	if (footprint_blend > 0.0) {
		vec2 offset = inner - (plot * 28.0 + 18.0);
		vec2 half_size = pick < 0.5 ? vec2(12.0, 8.0) : vec2(10.5, 10.5);
		vec2 to_wall = half_size - abs(offset);
		vec2 to_shadow = half_size - abs(offset + vec2(3.5, 4.5));
		float built = step(0.12, hash12(plot_id + 71.0));
		float roof = clamp(min(to_wall.x, to_wall.y) / aa + 0.5, 0.0, 1.0) * built;
		float shadow = clamp(min(to_shadow.x, to_shadow.y) / aa + 0.5, 0.0, 1.0) * built;

		float tone = hash12(plot_id + 29.0);
		vec3 roof_color = tone < 0.38 ? srgb(0.63, 0.37, 0.28)
				: (tone < 0.72 ? srgb(0.42, 0.45, 0.49) : srgb(0.76, 0.74, 0.69));
		float street = clamp((street_half_width - street_dist) / aa + 0.5, 0.0, 1.0) * has_street;
		vec3 town = mix(ground, ground * 0.55, shadow * 0.8);
		town = mix(town, roof_color, roof);
		town = mix(town, srgb(0.40, 0.40, 0.41), street);
		// Blocks become sub-pixel when zoomed further out, so settle on their average color
		town = mix(town, srgb(0.54, 0.49, 0.46) * (0.80 + 0.40 * grain), smoothstep(4.5, 9.0, meters_per_pixel));
		ground = mix(ground, town, footprint_blend);
	}
	return ground;
}

void vertex() {
	world_xz = VERTEX.xz + tile_origin;
	mesh_slope = mesh_relief > 0.0 ? NORMAL.xz / max(NORMAL.y, 0.3) * mesh_relief : vec2(0.0);
	NORMAL = vec3(0.0, 1.0, 0.0);
}

void fragment() {
	vec4 field = field_at(world_xz);
	float height = field.r;
	float river_dist = abs(field.g);

	float left = field_at(world_xz - vec2(field_cell, 0.0)).r;
	float right = field_at(world_xz + vec2(field_cell, 0.0)).r;
	float up = field_at(world_xz - vec2(0.0, field_cell)).r;
	float down = field_at(world_xz + vec2(0.0, field_cell)).r;
	vec2 slope = vec2(left - right, up - down) / (2.0 * field_cell);
	float steepness = length(slope);

	vec3 broad = texture(noise_tex, world_xz / 2300.0).rgb;
	vec3 medium = texture(noise_tex, world_xz / 410.0 + 0.37).rgb;
	vec3 fine = texture(noise_tex, world_xz / 61.0 + 0.71).rgb;
	vec3 micro = texture(noise_tex, world_xz / 13.0 + 0.13).rgb;
	float grain = mix(fine.g, micro.g, 0.5);

	// --- Natural ground ---
	vec3 grass = mix(srgb(0.37, 0.46, 0.23), srgb(0.49, 0.54, 0.31), smoothstep(0.30, 0.70, medium.r));
	grass = mix(grass, srgb(0.52, 0.51, 0.33), smoothstep(0.50, 0.90, fine.r) * 0.25);
	grass *= 0.84 + 0.32 * grain;

	float hedge;
	// Low-detail mip so field edges bend gently instead of looking torn
	vec2 bend = textureLod(noise_tex, world_xz / 3400.0, 4.0).rg - 0.5;
	vec3 fields = farmland(world_xz + bend * 110.0, hedge) * (0.90 + 0.20 * grain);
	vec3 hedge_color = srgb(0.24, 0.33, 0.17) * (0.80 + 0.40 * micro.b);
	fields = mix(fields, hedge_color, hedge * 0.85);
	float farm = smoothstep(0.30, 0.42, broad.r + (medium.g - 0.5) * 0.12)
			* (1.0 - smoothstep(78.0, 112.0, height))
			* (1.0 - smoothstep(0.10, 0.19, steepness))
			* smoothstep(river_half_width + 62.0, river_half_width + 82.0, river_dist);
	vec3 ground = mix(grass, fields, farm);

	float forest = smoothstep(0.32, 0.62, field.a + (medium.r - 0.5) * 0.35 + (fine.r - 0.5) * 0.25);
	// Tree crowns: cellular bumps lit from the sun side so woodland still has texture when no trees are streamed in
	float crowns = medium.b - texture(noise_tex, (world_xz + vec2(4.0, 7.0)) / 410.0 + 0.37).b;
	vec3 forest_color = mix(srgb(0.20, 0.28, 0.16), srgb(0.31, 0.38, 0.21), medium.b) * (0.85 + 0.30 * micro.b);
	forest_color *= clamp(1.0 + crowns * 2.2, 0.55, 1.5);
	ground = mix(ground, forest_color, forest);

	float rock = smoothstep(120.0, 165.0, height + (medium.r - 0.5) * 60.0 + steepness * 70.0);
	vec3 rock_color = mix(srgb(0.47, 0.46, 0.43), srgb(0.64, 0.62, 0.58), medium.g) * (0.78 + 0.44 * grain);
	ground = mix(ground, rock_color, rock);
	float snow = smoothstep(182.0, 212.0, height + (medium.r - 0.5) * 50.0 - steepness * 30.0);
	ground = mix(ground, srgb(0.90, 0.92, 0.94), snow);

	// Banks: wet mud under the waterline, pale gravel beach, then lush reeds before the meadows
	float bank = river_dist - river_half_width + (fine.r - 0.5) * 9.0;
	vec3 reeds = mix(srgb(0.30, 0.41, 0.19), srgb(0.44, 0.50, 0.26), micro.g);
	ground = mix(ground, reeds, (1.0 - smoothstep(20.0, 52.0, bank)) * 0.85);
	vec3 gravel_bar = srgb(0.62, 0.58, 0.49) * (0.80 + 0.40 * grain);
	ground = mix(ground, gravel_bar, 1.0 - smoothstep(6.0, 12.0, bank));
	ground = mix(ground, srgb(0.33, 0.32, 0.25), 1.0 - smoothstep(-2.0, 4.0, bank));

	float urban = smoothstep(0.35, 0.65, field.b + (fine.r - 0.5) * 0.30)
			* smoothstep(river_half_width + 16.0, river_half_width + 26.0, river_dist);
	ground = mix(ground, urban_ground(world_xz, river_dist, grain), urban);
	ground *= 0.90 + 0.20 * broad.g;
	// Hold the ground back a little so buildings and units stay the brightest, most colorful things in view
	ground = mix(ground, vec3(dot(ground, vec3(0.30, 0.55, 0.15))), 0.16) * 0.80;

	// --- Strategic atlas ---
	vec3 tint = mix(srgb(0.55, 0.64, 0.42), srgb(0.76, 0.73, 0.52), smoothstep(12.0, 75.0, height));
	tint = mix(tint, srgb(0.69, 0.58, 0.45), smoothstep(70.0, 135.0, height));
	tint = mix(tint, srgb(0.90, 0.89, 0.87), smoothstep(135.0, 205.0, height));
	vec3 atlas = mix(tint, ground, 0.42);
	atlas = mix(atlas, forest_color * 1.15, forest * 0.50);

	const float contour_interval = 13.0;
	float level = height / contour_interval;
	float level_width = fwidth(level);
	float contour = 1.0 - smoothstep(0.0, 1.3, abs(fract(level + 0.5) - 0.5) / max(level_width, 1e-4));
	contour *= 1.0 - smoothstep(0.12, 0.40, level_width);
	atlas *= 1.0 - 0.20 * contour;

	vec2 inset = min(world_xz - nation_rect.xy, nation_rect.zw - world_xz);
	float nation_dist = min(inset.x, inset.y);
	float inside = smoothstep(-20.0, 20.0, nation_dist);

	// Dynamic territorial control & advancing combat line from control_tex (-1 = Valdoria, 0 = Unclaimed, +1 = Korsenia)
	vec2 ctrl_uv = clamp(world_xz / theater_size, vec2(0.0), vec2(1.0));
	float ctrl = texture(control_tex, ctrl_uv).r;
	float vld_claim = smoothstep(-0.14, -0.34, ctrl) * inside;
	float krs_claim = smoothstep(0.14, 0.34, ctrl) * inside;
	vec3 vld_col = srgb(0.24, 0.48, 0.80);
	vec3 krs_col = srgb(0.80, 0.30, 0.25);

	// Crisp dynamic border edge along the front of each advancing zone of control
	float ctrl_fw = max(fwidth(ctrl), mix(0.004, 0.022, atlas_blend));
	float vld_edge = smoothstep(ctrl_fw * 2.2, 0.0, abs(ctrl + 0.22)) * inside;
	float krs_edge = smoothstep(ctrl_fw * 2.2, 0.0, abs(ctrl - 0.22)) * inside;
	// Active combat line where Valdoria & Korsenia directly clash (high gradient across 0)
	float ctrl_grad = length(vec2(dFdx(ctrl), dFdy(ctrl)));
	float combat_clash = smoothstep(0.06, 0.22, ctrl_grad) * smoothstep(0.32, 0.0, abs(ctrl)) * inside;

	atlas = mix(atlas, vld_col, 0.26 * vld_claim);
	atlas = mix(atlas, krs_col, 0.26 * krs_claim);
	atlas = mix(atlas, srgb(0.36, 0.72, 1.0), vld_edge * 0.80);
	atlas = mix(atlas, srgb(1.0, 0.36, 0.30), krs_edge * 0.80);
	atlas = mix(atlas, srgb(1.0, 0.82, 0.22), combat_clash * 0.90);
	atlas = mix(vec3(dot(atlas, vec3(0.30, 0.55, 0.15))) * 0.50, atlas, inside);
	ground = mix(ground, atlas, atlas_blend);

	// Keep a crisp dynamic frontline ribbon at Level D, fading out at street-level Level E so urban ground stays natural
	float tac_line = (1.0 - atlas_blend) * smoothstep(0.45, 1.8, meters_per_pixel) * 0.42;
	ground = mix(ground, srgb(0.32, 0.68, 1.0), vld_edge * tac_line);
	ground = mix(ground, srgb(0.98, 0.34, 0.28), krs_edge * tac_line);
	ground = mix(ground, srgb(1.0, 0.80, 0.22), combat_clash * tac_line * 1.4);

	vec2 rim = min(world_xz, theater_size - world_xz);
	float map_fade = smoothstep(0.0, 700.0, min(rim.x, rim.y));

	vec2 detail = (texture(detail_normal_tex, world_xz / 47.0).rg - 0.5)
			+ (texture(detail_normal_tex, world_xz / 11.0).rg - 0.5) * 0.7;
	detail *= mix(0.55, 0.20, urban) * (1.0 - atlas_blend);
	vec2 relief = slope * mix(1.7, 5.5, atlas_blend) - detail + mesh_slope;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(relief.x, 1.0, relief.y)), 0.0)).xyz);

	ALBEDO = ground * map_fade;
	EMISSION = backdrop_color * (1.0 - map_fade);
	ROUGHNESS = 0.94;
	SPECULAR = 0.18 * map_fade;
}
