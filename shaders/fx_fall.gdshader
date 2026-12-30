shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
// 雨、雪、落叶、草屑：一箱子跟着镜头走的东西，出了箱子从另一边回来。A 四个随机数。kd：0 雪 1 雨 2 落叶
#include "res://shaders/globals.gdshaderinc"
uniform vec3 wind; uniform int kd; uniform float am; uniform float spd; varying vec2 vl; varying float va; varying flat vec3 vc; varying flat vec3 fe; varying flat vec3 fc;
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]); vec3 cam = CAMERA_POSITION_WORLD, B, v; float t = g_time;
	if (kd == 0) { B = vec3(46., 26., 46.); v = vec3(wind.x * 1.5 + (A.w - .5) * .8, -(1. + A.w * .7), wind.z * 1.5); } else if (kd == 1) { B = vec3(44., 26., 44.); v = vec3(wind.x * 1.6 + (A.w - .5) * .5, -(8.5 + A.w * 2.), wind.z * 1.6); } else { B = vec3(70., 18., 70.); v = vec3(wind.x * 1.1 + (A.w - .5), -(.55 + A.w * .5), wind.z * 1.1); }
	vec3 q = A.xyz * B + v * t; if (kd != 1) q += vec3(sin(t * .9 + A.w * 40.), 0., cos(t * .8 + A.x * 40.)) * (kd == 0 ? .35 : .8); vec3 c = cam + mod(q - cam, B) - B * .5, V = cam - c; float D = length(V); V /= D; vec3 w, rt, up, N; vl = VERTEX.xy;
	if (kd == 1) { vec3 d = normalize(v); rt = normalize(cross(d, V)); float px = max(.00001, -2. * (VIEW_MATRIX * vec4(c, 1.)).z / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y));
		w = c + d * VERTEX.y * min(.34, 32. * px) + rt * VERTEX.x * min(.0035 + D * .00055, .95 * px); va = smoothstep(2., 4., D) * (1. - smoothstep(B.x * .34, B.x * .5, D)) * .34; vc = g_suncol.rgb * .20 + g_amb(vec3(0., 1., 0.)) * .95; }
	else if (kd == 0) { rt = normalize(cross(vec3(0., 1., 0.), V)); up = cross(V, rt); float s = mix(.010, .022, A.w) * (1. + D * .045); w = c + (rt * VERTEX.x + up * VERTEX.y) * s; va = smoothstep(.6, 2.2, D) * (1. - smoothstep(B.x * .36, B.x * .5, D)); vc = vec3(.88, .90, .94) * (g_suncol.rgb * .34 + g_amb(vec3(0., 1., 0.)) * .85); }
	else { float a = t * (1.5 + A.w * 2.) + A.x * 30., b = t * (1.1 + A.z * 2.) + A.y * 30.; rt = normalize(vec3(cos(a), sin(b) * .6, sin(a))); up = normalize(cross(rt, vec3(sin(b), cos(b), .3))); N = cross(rt, up); w = c + (rt * VERTEX.x + up * VERTEX.y * 1.35) * mix(.015, .0275, A.w); va = smoothstep(3., 5., D) * (1. - smoothstep(B.x * .36, B.x * .5, D)); vec3 k = mix(vec3(.30, .15, .035), vec3(.24, .075, .022), A.w); k = mix(k, vec3(.36, .27, .06), step(.72, fract(A.w * 7.3))); vc = k * (g_suncol.rgb * g_cloud(c.xz) * abs(dot(N, g_sun.xyz)) * .55 + g_amb(vec3(0., 1., 0.)) * .9); }
	va *= step(fract(A.y + A.z * .37), am); vec3 xc, xe; g_fog(w, cam, xc, xe); fc = xc; fe = xe; if (va < .01) w = vec3(0., -1e6, 0.); VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz;
}
void fragment() {
	float a; if (kd == 0) a = smoothstep(1., .2, length(vl)) * va * .9; else if (kd == 1) a = (1. - abs(vl.x)) * (1. - vl.y * vl.y) * va; else a = (1. - smoothstep(.8, 1., abs(vl.x) / max(.02, (1. - vl.y * vl.y) * .78))) * va;
	if (a < .01) discard; ALBEDO = (vc * fe + fc) * a; ALPHA = a;
}
