shader_type spatial;
// 水里悬着的小颗粒：绕着镜头循环，跟着水慢慢漂。VERTEX 是方片的角和编号
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sea_deep.gdshaderinc"
varying float vA; varying vec2 vU;
float h(float n) { return fract(sin(n) * 43758.5453); }
void vertex() {
	float i = VERTEX.z, r = h(i * 1.37 + .7), box = r < .4 ? 14. : 46.; vec3 o = vec3(h(i * 3.1 + .1), h(i * 5.7 + .2), h(i * 7.3 + .3)) * box, cam = CAMERA_POSITION_WORLD; o += vec3(g_time * .11 + sin(g_time * .23 + i) * .22, -g_time * .025 + sin(g_time * .31 + i * 2.) * .16, g_time * .06 + cos(g_time * .19 + i) * .22); vec3 p = cam + mod(o - cam, box) - box * .5, v = (VIEW_MATRIX * vec4(p, 1.)).xyz; float d = length(v), s = .003 + .011 * r * r + .007 * h(i * 11.), px = d * .0007, big = max(s, px); vU = VERTEX.xy * 2. - 1.; v.xy += vU * big;
	vA = min(s * s / (big * big), 1.) * smoothstep(box * .5, box * .3, d) * smoothstep(.25, .9, d) * step(p.y, -.3) * (.5 + .5 * r); VERTEX = v; POSITION = PROJECTION_MATRIX * vec4(v, 1.);
}
void fragment() { float a = vA * smoothstep(1., .2, length(vU)) * .75; ALBEDO = (dw.rgb * vec3(5., 2.6, 2.3) + .010) * a; ALPHA = a * .8; }
