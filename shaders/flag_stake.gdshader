shader_type spatial;
render_mode cull_disabled, diffuse_burley;
// 长弓手阵前削尖的木桩。INSTANCE_CUSTOM = 哪一刻砸下去、大小
uniform float now = 0.0; global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable; varying float h; varying vec3 b;
void vertex() { float k = clamp((now - INSTANCE_CUSTOM.x) / 0.7, 0.0, 1.0); h = UV.y; b = VERTEX; VERTEX *= INSTANCE_CUSTOM.y; VERTEX.y -= (1.0 - k) * 1.6; if (k <= 0.0) { VERTEX = vec3(0.0, -3.0, 0.0); } }
void fragment() { float n = texture(g_noise, vec2(b.x * 5.0 + b.z * 0.3, b.y * 0.6)).g; ALBEDO = mix(vec3(0.115, 0.078, 0.046), vec3(0.42, 0.32, 0.19), smoothstep(0.80, 0.86, h)) * (0.7 + 0.6 * n); ROUGHNESS = 0.85; AO = smoothstep(-0.1, 0.35, h); }