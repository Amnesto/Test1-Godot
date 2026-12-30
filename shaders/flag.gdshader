shader_type spatial;
render_mode cull_disabled, world_vertex_coords, diffuse_burley;
#define SHADE_BACK
#include "res://shaders/flag.gdshaderinc"
uniform sampler2DArray tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable; uniform vec2 zib[24]; // zib：有字的旗字块的中线和半宽，从背面看时翻回来，不然是反字
varying flat int k; varying vec2 uv;
void vertex() { vec2 u = UV; vec3 o = MODEL_MATRIX[3].xyz, p = cloth(o, INSTANCE_CUSTOM, u), b = cloth(o, INSTANCE_CUSTOM, u + vec2(0.02, 0.0)) - p, c = cloth(o, INSTANCE_CUSTOM, u + vec2(0.0, 0.02)) - p; VERTEX = p; NORMAL = normalize(cross(b, c)); uv = vec2(u.x, 1.0 - u.y); k = int(INSTANCE_CUSTOM.w + 0.5); }
void fragment() {
	vec2 u = uv, z = zib[k], gx = dFdx(uv), gy = dFdy(uv); if (!FRONT_FACING && abs(u.x - z.x) < z.y) { u.x = 2.0 * z.x - u.x; }
	vec4 q = textureGrad(tex, vec3(u, float(k)), gx, gy); /* 翻字的边上坐标跳一下，自动选的那级会挑错，出一条虚线 */ if (q.a < 0.5) { discard; } float n = texture(g_noise, uv * vec2(3.0, 2.6)).g, f = texture(g_noise, uv * 23.0).g; vec3 c = q.rgb * 0.8 * (0.86 + 0.24 * n) * (0.93 + 0.14 * f);
	c *= 1.0 - 0.3 * wet; ALBEDO = c; ROUGHNESS = 0.78; SPECULAR = 0.3; BACKLIGHT = c * 0.45; SHADE
}