shader_type spatial;
render_mode cull_disabled, blend_mix, depth_draw_never, unshaded, shadows_disabled, skip_vertex_transform;
// 索具：一根绳是一条总朝着镜头的带子，至少一个像素宽，细了就变淡；梯绳是一张网
#define SHADE_FOG_ONLY
#include "res://shaders/shade.gdshaderinc"
#include "res://shaders/sea_ship_pool.gdshaderinc"
uniform int o_mast = 4; varying float vA; varying flat float vT; varying float vX; varying vec2 vR;
bool part(int o, int mi, float sy, inout vec3 p) { int q = int(sy + .5), y = q / 8, sg = q - y * 8; vec3 n = vec3(0.); if (mi > 7) return true; return mast(o + o_mast, mi, y > 0, sg > 1, p, n); }
// 系着的那件上层建筑塌了没有：塌了的，栏杆、绳子不留在半空
bool down(int o, float k) { int i = int(k + .5); return i > 0 && pl(int(pl(o).z + .5) + (i >> 2))[i & 3] > 1.5; }
void vertex() {
	int o = int(INSTANCE_CUSTOM.x + .5); vec3 a = VERTEX, b = CUSTOM0.xyz; float ty = CUSTOM2.y; bool ok = part(o, int(CUSTOM1.x + .5), CUSTOM1.y, a); vR = vec2(0.); vA = 1.; vT = ty;
	vec3 e = (MODELVIEW_MATRIX * vec4(a, 1.)).xyz; float px = length(e) * 2. / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y); vX = px;
	if (ty < 8.) { ok = part(o, int(CUSTOM1.z + .5), CUSTOM1.w, b) && ok; vec3 f = (MODELVIEW_MATRIX * vec4(b, 1.)).xyz, s = normalize(cross(f - e, -e) + vec3(1e-6)); float w = max(CUSTOM0.w, px * .95); vA = min(1., CUSTOM0.w / (px * .95)); e += s * CUSTOM2.x * w * .5; } else vR = CUSTOM0.yz;
	if (down(o, CUSTOM2.z) || down(o, CUSTOM2.w)) ok = false;
	vA *= smoothstep(5200., 2600., length(e)); if (!ok || INSTANCE_CUSTOM.z != 0.) e = vec3(0., 0., 1.); POSITION = PROJECTION_MATRIX * vec4(e, 1.); VERTEX = e;
}
void fragment() {
	float a = vA; vec3 c = vT < .5 ? vec3(.020, .018, .016) : vec3(.13, .10, .065);
	if (vT > 8.) { float w = .028 / .42, k = abs(fract(vR.x * vR.y / .42) - .5); float g = vX / .42; a = mix((1. - smoothstep(w * .5, w * .5 + g, .5 - k)) * min(1., w / (g * .75 + .001) + .15), w * 1.1, clamp(vX * 3.4 - .15, 0., 1.)) * .85 * vA; c = vec3(.022, .020, .018); }
	if (a < .02) discard; ALBEDO = c * (g_suncol.rgb * .32 * g_cloud((INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xz) + g_amb(vec3(0., 1., 0.)));
	// 镜头在水里：绳子是画完水雾以后才画的，自己照水的吸收变暗变蓝，远了化进水里
	if (CAMERA_POSITION_WORLD.y < -.5) { float y = max(-(INV_VIEW_MATRIX * vec4(VERTEX, 1.)).y, 0.); ALBEDO *= exp(-y * .016 * vec3(3.4, 1., .75)) * vec3(.35, .95, 1.); a *= exp(-length(VERTEX) * .02); }
	ALPHA = a;
	SHADE
}
