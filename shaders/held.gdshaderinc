// 拿在手里的枪、背上的油罐：跟着士兵的一根骨头走（BONE 19 武器、2 胸口），实例参数和士兵同一份，转身、后坐也同一套
// CUSTOM0：颜色开了平方，w 是材料号 0 漆面 1 钢铁 3 木头 5 橡胶 7 黄铜 8 皮革 10 黑洞洞的膛口 15 照原色
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform sampler2D bn : filter_nearest, repeat_disable, hint_default_black; uniform float wet = 0.0; uniform float snow = 0.0;
#include "res://shaders/shade.gdshaderinc"
global uniform vec4 g_soil; global uniform vec4 g_dust;
varying vec3 vl; varying vec3 vm; varying vec4 vc; varying flat float vs;

void row(int r, float w, inout vec4 a, inout vec4 b, inout vec4 c) { a += texelFetch(bn, ivec2(BONE * 3, r), 0) * w; b += texelFetch(bn, ivec2(BONE * 3 + 1, r), 0) * w; c += texelFetch(bn, ivec2(BONE * 3 + 2, r), 0) * w; }

void vertex() {
	vec4 A = vec4(0.0), B = vec4(0.0), C = vec4(0.0), v = vec4(VERTEX, 1.0); float mx = INSTANCE_CUSTOM.z, pw = COLOR.y; vec3 n0 = NORMAL;
	row(int(INSTANCE_CUSTOM.x), (1.0 - mx) * (1.0 - pw), A, B, C); if (mx > 0.0) { row(int(INSTANCE_CUSTOM.y), mx * (1.0 - pw), A, B, C); } if (pw > 0.0) {
		float prev = max(-COLOR.z, 0.0), blend = fract(prev);
		row(int(COLOR.x), pw * (1.0 - blend), A, B, C);
		if (blend > 0.0) { row(int(prev), pw * blend, A, B, C); }
	}
	vec3 p = vec3(dot(A, v), dot(B, v), dot(C, v)), n = vec3(dot(A.xyz, n0), dot(B.xyz, n0), dot(C.xyz, n0)); float ft = fract(INSTANCE_CUSTOM.x), fk = fract(COLOR.x);
	p.y += fk * 0.055 * max(p.z - 0.05, 0.0); p.z -= fk * 0.034; if (ft > 0.0) { float t = (ft - 0.5) * 3.4, c = cos(t), s = sin(t); p.xz = vec2(c * p.x + s * p.z, c * p.z - s * p.x); n.xz = vec2(c * n.x + s * n.z, c * n.z - s * n.x); }
	#if BONE == 19
	vl = VERTEX.xzy; vm = n0.xzy; // 枪的坐标 y 朝枪口：换成 z 朝前，木纹才顺着枪身走
	#else
	vl = VERTEX; vm = n0;
	#endif
	VERTEX = p; NORMAL = normalize(n); vc = vec4(CUSTOM0.rgb * CUSTOM0.rgb, CUSTOM0.a * 255.0); vs = fract(INSTANCE_CUSTOM.w);
}

float tri(vec3 q, vec3 n) { n *= n; return texture(g_noise, q.zy).g * n.x + texture(g_noise, q.xz).g * n.y + texture(g_noise, q.xy).g * n.z; }
vec3 grain(vec3 N, vec3 p, float h) { vec3 a = dFdx(p), b = dFdy(p), r = cross(b, N), q = cross(N, a); float d = dot(a, r); vec3 g = sign(d) * (dFdx(h) * r + dFdy(h) * q); return normalize(abs(d) * N - g); }

void fragment() {
	vec3 N = normalize(NORMAL), G = N, P = VERTEX, c = vc.rgb, ml = normalize(vm); int m = int(vc.a + 0.5); float ro = 0.7, me = 0.0, D = length(P), k1 = 1.0 - smoothstep(10.0, 55.0, D), h = 0.0, mud = 0.0, mid = tri(vl * 0.9 + vs * 3.0, ml), fin = tri(vl * 6.1, ml);
	if (m == 0) { ro = 0.58; float wr = smoothstep(0.56, 0.70, fin * 0.6 + mid * 0.4); c = mix(c, vec3(0.10, 0.095, 0.088), wr * 0.6 * k1); me = wr * 0.5 * k1; c *= 0.80 + 0.42 * mid; c = mix(c, vec3(0.13, 0.058, 0.026), smoothstep(0.60, 0.76, mid * 0.45 + fin * 0.55) * 0.40); mud = 1.0; }
	else if (m == 1) { ro = 0.36 + 0.25 * fin; me = 0.85; c *= 0.75 + 0.6 * mid; }
	else if (m == 3) { float g = texture(g_noise, vec2(vl.x * 9.0 + vl.y * 7.0, vl.z * 0.7 + vl.y * 0.3)).g, f = texture(g_noise, vec2(vl.x * 40.0 + vl.y * 31.0, vl.z * 1.9)).g; c *= 0.62 + 0.5 * g + 0.35 * f; c = mix(vec3(dot(c, vec3(0.3, 0.59, 0.11))), c, 0.72) * 0.74; ro = 0.50; h = f * 0.0006; mud = 0.35; }
	else if (m == 5) { ro = 0.92; c *= 0.8 + 0.5 * fin; mud = 1.3; }
	else if (m == 7) { ro = 0.38 + 0.2 * fin; me = 0.8; c *= 0.7 + 0.6 * mid; }
	else if (m == 8) { ro = 0.80; c *= 0.75 + 0.5 * fin; h = fin * 0.0008; }
	else if (m == 10) { ro = 1.0; }
	{ float z = clamp((0.85 + (mid - 0.5) * 0.9 + (fin - 0.5) * 0.6) * mud * 0.25, 0.0, 0.93); c = mix(c, mix(g_soil.rgb * 0.42, g_dust.rgb * 0.42, 0.35) * (0.7 + 0.6 * fin), z); ro = mix(ro, 0.95, z); me *= 1.0 - z; }
	if (k1 > 0.01 && h > 0.0) { N = normalize(mix(N, grain(N, P, h), k1 * 0.9)); }
	ro = max(ro, mix(0.1, 0.45, smoothstep(8.0, 60.0, D))); if (wet > 0.0) { c *= 1.0 - 0.2 * wet * (1.0 - me); ro = mix(ro, ro * 0.6, wet * 0.7); }
	if (snow > 0.0) { float q = smoothstep(0.55, 0.9, (INV_VIEW_MATRIX * vec4(G, 0.0)).y) * snow * 0.5; c = mix(c, vec3(0.70, 0.73, 0.78), q); me *= 1.0 - q; }
	ALBEDO = clamp(c, 0.0, 1.0); METALLIC = me; ROUGHNESS = clamp(ro, 0.08, 1.0); SPECULAR = 0.45; NORMAL = N; SHADE
}
