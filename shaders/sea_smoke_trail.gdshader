shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
// 导弹、火箭、着火的飞机拖的烟：一节一节朝着镜头的软带子，相邻两节在接头处朝同一个方向，所以接起来是一整条；越老越宽越淡越碎，跟着风飘
// A 这一头+时刻；B 那一头+时刻；C 粗细、寿命、浓度（负的：这是头一节，起头那边淡出）、多黑；D 胀多快（负的：这是最后一节，收尾那边淡出）、这一头是噪声的第几格（离起点越远越大）、前一节的朝向、后一节的朝向
#include "res://shaders/globals.gdshaderinc"
uniform vec3 wind;
varying float vl; varying vec4 vk; varying float vx; varying vec3 vP; varying vec3 vN; varying vec3 vV;
vec3 dir(float f) { vec2 e = vec2(floor(f / 4096.), mod(f, 4096.)) / 4095. * 2. - 1.; vec3 v = vec3(e.x, 1. - abs(e.x) - abs(e.y), e.y); if (v.y < 0.) v.xz = (1. - abs(v.zx)) * (step(vec2(0.), v.xz) * 2. - 1.); return normalize(v); }
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), C = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]), U = INSTANCE_CUSTOM;
	bool hd = VERTEX.y > 0.; vec4 P = hd ? B : A; float t = max(g_time - P.w, 0.), k = clamp(t / C.y, 0., 1.), gr = .5 + (3.4 * sqrt(k) + 2.6 * k) * abs(U.x), L = length(B.xyz - A.xyz); vec3 cam = CAMERA_POSITION_WORLD, d = (B.xyz - A.xyz) / max(L, 1e-4), tg = normalize(d + dir(hd ? U.w : U.z));
	vl = U.y + (hd ? L : 0.) / (C.x * 58. + 20.); float a1 = vl * .5, a2 = vl * 1.4; vec3 wob = vec3(sin(a1 * 6.3 + t * .31) + .5 * sin(a2 * 6.3 - t * .4), .8 * sin(a1 * 5.1 + 2. + t * .23), cos(a1 * 5.7 + t * .27) + .5 * cos(a2 * 5.9 + t * .37)) * min(t * .16, 2.2) * (.4 + C.x);
	vec3 p = P.xyz + wind * max(t - .5, 0.) + vec3(0., t * .12, 0.) + wob, e = cam - p; float D = length(e); vec3 V = e / D, s = cross(tg, V); float l = length(s); s = l > .02 ? s / l : vec3(0.);
	float w0 = C.x * gr, w = max(w0, D * .0009); vec3 q = p + s * VERTEX.x * w * 1.5; vP = q; vx = VERTEX.x; vN = s; vV = V; float a = abs(C.z) * (C.z < 0. && !hd || U.x < 0. && hd ? 0. : 1.) * pow(1. - k, 1.5) * smoothstep(0., .02, k + .004) * min(1., w0 * 2.2 / max(D * .0009, .001)) * smoothstep(w * .5, w * 2.5 + 2., D) * smoothstep(0., .12, l); vk = vec4(a, k, C.w, w); VERTEX = (VIEW_MATRIX * vec4(q, 1.)).xyz;
}
void fragment() {
	// 噪声沿着条带取，不按世界位置，条带转弯、镜头移动都不会花
	float u = vl, x = vx * 1.5, side = x < 0. ? .37 : .81, lobe = texture(g_noise, vec2(u * 1.7, side + vk.y * .06)).r * .6 + texture(g_noise, vec2(u * 4.3, side * 1.7 - vk.y * .08)).g * .4; x /= mix(1., .55 + .95 * lobe, smoothstep(.015, .16, vk.y)); float n0 = texture(g_noise, vec2(u * .37, .31 + vk.y * .05)).g - .5; x += n0 * .55 * smoothstep(0., .5, vk.y); float n = texture(g_noise, vec2(u, x * .17 + vk.y * .09)).r * .55 + texture(g_noise, vec2(u * 2.9 + .3, x * .41 - vk.y * .13)).g * .45;
	float e = max(1. - x * x, 0.), h = sqrt(e), a = vk.x * smoothstep(.05, .5, e) * (1. - smoothstep(.82, 1., abs(vx))) * smoothstep(.10 + .52 * vk.y, .66 + .20 * vk.y, n * (.35 + .65 * h) + .30 - .06 * vk.y); if (a < .004) discard;
	vec3 N = normalize(vN * x + vV * (h + .2) + vec3(0., (n - .5) * .8, 0.)), al = mix(vec3(.82, .83, .85), vec3(.075, .07, .065), vk.z), am = mix(g_hor.rgb, g_zen.rgb, .4); float li = .5 + .5 * dot(N, g_sun.xyz);
	float lit = smoothstep(.02, .30, dot(am + g_suncol.rgb * .25, vec3(.33))); vec3 c = al * mix(.55, 1., lit) * (g_suncol.rgb * (.10 + .42 * li * li) * g_cloud(vP.xz) * (.75 + .5 * n) + am * (.42 + .22 * N.y)), hh, ex; g_fog(vP, CAMERA_POSITION_WORLD, hh, ex); ALBEDO = (c * ex + hh) * a; ALPHA = a;
}
