shader_type spatial;
// 水里的光柱：沿视线走几十步，看每一点头上的水面这会儿是不是正把太阳聚过来。加在画面上
render_mode unshaded, blend_add, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sea_deep.gdshaderinc"
uniform sampler2D dpt : hint_depth_texture, repeat_disable, filter_nearest; uniform float steps = 20.; uniform float amp = 1.;
void vertex() { POSITION = vec4(VERTEX.xy, 1., 1.); }
void fragment() {
	float z = textureLod(dpt, SCREEN_UV, 0.).r; vec4 e = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2. - 1., max(z, 1e-6), 1.); vec3 q = e.xyz / e.w; float far = min(length(q), 72.); vec3 cam = CAMERA_POSITION_WORLD, v = normalize(mat3(INV_VIEW_MATRIX) * q); if (v.y > 0.) far = min(far, dq.w / v.y);
	// 错开的起点按两点见方一组分四份，走完再把四个点匀开，等于多走三倍的步子；不匀的话满屏细网点
	ivec2 px = ivec2(FRAGCOORD.xy) & ivec2(1); vec2 qd = floor(FRAGCOORD.xy * .5); float j = fract(52.9829189 * fract(dot(qd, vec2(.06711056, .00583715)))) * .25 + float(px.x ^ px.y) * .5 + float(px.y) * .25, sum = 0.; for (float i = 0.; i < steps; i++) { float a = (i + j) / steps, t = far * a * a, dt = far * 2. * a / steps; vec3 p = cam + v * t; float y = max(dq.w - v.y * t, 0.); vec2 w = p.xz + dq.xz / dq.y * y; float s = textureLod(g_noise, w / 61. + g_time * vec2(.007, .004), 1.).r * textureLod(g_noise, w / 13. - g_time * vec2(.011, .017), 1.).g; sum += smoothstep(.27, .43, s) * exp(-t * .035 - y * .035) * dt; }
	sum += (.5 - float(px.x)) * dFdxFine(sum); sum += (.5 - float(px.y)) * dFdyFine(sum);
	float ph = .55 + 2.2 * pow(max(dot(v, dq.xyz), 0.), 3.); ALBEDO = dw.rgb * vec3(1.2, 1.05, 1.) * sum * ph * amp * .12; ALPHA = 1.;
}
