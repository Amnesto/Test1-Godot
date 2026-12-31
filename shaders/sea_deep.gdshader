shader_type spatial;
// 镜头在水里：盖满画面的一层，把不透明的东西（船壳、海底）按水的远近染色，照上水面聚出来的光纹。海面在它之后画
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sea_deep.gdshaderinc"
uniform sampler2D scr : hint_screen_texture, repeat_disable, filter_nearest; uniform sampler2D dpt : hint_depth_texture, repeat_disable, filter_nearest;
void vertex() { POSITION = vec4(VERTEX.xy, 1., 1.); }
void fragment() {
	float z = textureLod(dpt, SCREEN_UV, 0.).r; vec4 e = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2. - 1., max(z, 1e-6), 1.); vec3 q = e.xyz / e.w; float d = length(q); vec3 p = (INV_VIEW_MATRIX * vec4(q, 1.)).xyz, v = normalize(mat3(INV_VIEW_MATRIX) * q), bg = deep_in(v), c = bg; vec3 n = normalize(cross(dFdy(p), dFdx(p)) + vec3(0., 1e-9, 0.)); if (dot(n, v) > 0.) n = -n;
	if (z > 1e-6 && d < 3000.) {
		vec3 s = textureLod(scr, SCREEN_UV, 0.).rgb; float y = max(-p.y, 0.); if (p.y < .3) { s *= exp(-y * .016 * vec3(3.4, 1., .75)) * vec3(.62, .95, 1.) * .9; float k = exp(-y * .06) * clamp(1.5 - d * fwidth(SCREEN_UV.y) * 3., 0., 1.); s *= 1. + g_suncol.w * (1. - g_night) * k * max(dot(n, dq.xyz), 0.) * (deep_net(p.xz + dq.xz / dq.y * y, clamp(y * .12 + log2(1. + d * .02), 0., 4.)) * 2.6 - .5); }
		vec3 t = deep_t(d); c = s * t + bg * (1. - t);
	}
	ALBEDO = c; ALPHA = 1.;
}
