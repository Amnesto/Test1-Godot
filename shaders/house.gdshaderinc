// 房屋、工事、碎块共用。顶点数据见 src/View/House/Geo.cs：
//   COLOR 开方存的颜色 + 遮蔽   CUSTOM0 层号(+32 会积雪)、粗糙度、编号低位、高位   CUSTOM1 贴图坐标   CUSTOM2 法线、标记
//   层号 0..20 是贴图层；31 没有贴图；22 麻袋布 23 波纹铁 24 编条 25 黑洞（射孔、门洞里面）
//   PIECE 碎块：编号是块号，位置从 pt 里查；不带 PIECE：编号是房子号，st 里存着藏不藏、熏多黑
#ifdef TWO
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#else
render_mode cull_back, diffuse_burley, specular_schlick_ggx;
#endif

uniform sampler2DArray ca : source_color, filter_linear_mipmap_anisotropic, repeat_enable; // 颜色，a 是粗糙度
uniform sampler2DArray na : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 mean[32];                                                                     // 每层平均色的倒数
uniform vec4 env = vec4(0.0);                                                              // 雪、湿、夜、亮灯的窗户占几成
uniform float litw = 0.3;
uniform float dim = 0.47;                                                                  // 屋里的面吃到部分天光；屋顶没了就亮了
#include "res://shaders/shade.gdshaderinc"
#ifdef PIECE
uniform sampler2D pt : filter_nearest, repeat_disable, hint_default_black;                 // 一行 64 块，每块三格：原位+焦黑、现位+状态（0 没了 1 立着 2 动过）、朝向
uniform vec4 hu[24]; uniform vec4 hv[24]; uniform int hc = 0;                              // 炮弹洞：中心+半径；朝外的方位角、墙厚、毛边相位
uniform vec4 wu[24]; uniform vec4 wv[24]; uniform int wc = 0;                              // 着过火的房子的门窗：洞顶中心+半宽；朝外的方位角。火舌从这儿往上熏
uniform float cut = 1000000.0;                                                             // 剖开看屋里：高过它的立着的碎块不画
uniform vec4 bu[16]; uniform int bc = 0; uniform float fire = 0.0;                         // 炸黑的地方：中心+半径；烧到几成
#else
uniform sampler2D st : filter_nearest, repeat_disable, hint_default_black;                 // 一行 64 座：藏起来、熏黑、灯灭
#endif

varying vec4 vc; varying vec3 vo; varying vec2 vu; varying flat vec4 vl; varying flat float vh; varying flat float vs; varying flat float vf;

vec3 qrot(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

void vertex() {
	vec4 k = floor(CUSTOM0 * 255.0 + 0.5); int id = int(k.z) + int(k.w) * 256; float lay = mod(k.x, 32.0);
	vec3 p = VERTEX, n = CUSTOM2.xyz; vh = 0.0; vs = 0.0; vf = CUSTOM2.w > 0.0 ? 1.0 : 0.62; float dark = 0.0;
	#ifdef PIECE
	if (id > 0) {
		ivec2 c = ivec2((id & 63) * 3, id >> 6); vec4 a = texelFetch(pt, c, 0), b = texelFetch(pt, c + ivec2(1, 0), 0), q = texelFetch(pt, c + ivec2(2, 0), 0); vh = a.w;
		vo = p; if (b.w < 0.5) { p = a.xyz; } else { p = b.xyz + qrot(q, p - a.xyz); n = qrot(q, n); } vs = b.w; dark = 1.0;
	} else { vo = p; }
	#else
	vo = (MODEL_MATRIX * vec4(p, 1.0)).xyz;
	if (id < 65535) { vec4 s = texelFetch(st, ivec2(id & 63, id >> 6), 0); if (s.x > 0.5) { p = vec3(0.0); } vh = s.y; dark = s.z; }
	#endif
	VERTEX = p; NORMAL = n; vc = COLOR; vu = CUSTOM1.xy; vl = vec4(lay, k.y / 255.0, k.x > 31.5 ? 1.0 : 0.0, dark > 0.5 ? -1.0 : CUSTOM2.w * 0.5 + 0.5);
}

float h11(float p) { p = fract(p * 0.1031); p *= p + 33.33; p *= p + p; return fract(p); }

// 用屏幕导数求贴图的切线方向，省掉切线数据。s 是凹凸强度
vec3 bump(vec3 N, vec3 p, vec2 uv, vec2 n, float s) {
	vec3 a = dFdx(p), b = dFdy(p); vec2 c = dFdx(uv), d = dFdy(uv); float sg = dot(cross(a, b), N) < 0.0 ? -1.0 : 1.0; vec3 q = cross(b, N), r = cross(N, a), T = q * c.x + r * d.x, B = q * c.y + r * d.y;
	float m = max(dot(T, T), dot(B, B)); if (m < 1e-16) { return N; } m = sg * s * inversesqrt(m); return normalize(N * sqrt(max(0.05, 1.0 - min(0.95, dot(n, n)))) + (T * n.x + B * n.y) * m);
}

void fragment() {
	// MSAA 覆盖很小的沙袋三角形时，像素中心可能在面外。先把插值约束到打包值域，再还原线性颜色。
	vec4 tint = clamp(vc, vec4(0.0), vec4(1.0));
	int l = int(vl.x + 0.5); vec3 a = tint.rgb * tint.rgb; float ao = tint.a, ro = vl.y, D = length(VERTEX); vec3 N = normalize(NORMAL); if (!FRONT_FACING) { N = -N; } float sc = 0.0, sv = vh;
	vec3 wn = (INV_VIEW_MATRIX * vec4(N, 0.0)).xyz; float n = texture(g_noise, vo.xz / 9.0 + vo.y * 0.11).g, wall = step(abs(wn.y), 0.4); float sp = 0.5; vec3 em = vec3(0.0);
	#ifdef PIECE
	if (vo.y > cut && vs < 1.5) { discard; }
	if (vs > 0.5 && vs < 1.5) { for (int i = 0; i < hc; i++) { // 还立着的墙上挖洞，边缘的曲线和 Wreck.Ragged 一样
		vec3 d = vo - hu[i].xyz; float r = hu[i].w; if (dot(d, d) > r * r * 9.0 + 0.4) { continue; } vec3 hn = vec3(sin(hv[i].x), 0.0, cos(hv[i].x)); float e = -dot(d, hn), th = hv[i].y; if (e < -0.35 || e > th + 0.25) { continue; }
		float u = dot(d, vec3(hn.z, 0.0, -hn.x)), w = length(vec2(u, d.y)), g = atan(d.y, u), p = hv[i].z, R = r * (1.0 + 0.15 * sin(3.0 * g + p) + 0.10 * sin(5.0 * g + 2.1 * p) + 0.08 * sin(9.0 * g + 0.7 * p) + 0.05 * sin(16.0 * g + 1.3 * p)); if (w < R * mix(1.08 + 0.3 * min(0.6, 0.5 * th / r), 1.10, clamp(e / th, 0.0, 1.0))) { discard; }
		sc = max(sc, (1.0 - smoothstep(R * 1.2, R * 2.3 + 0.12, w)) * 0.55);
	}
		for (int i = 0; i < bc; i++) { vec3 d = vo - bu[i].xyz; float w = length(d) / bu[i].w; if (w < 1.4) { sc = max(sc, (1.0 - smoothstep(0.35, 1.4, w)) * 0.95); } }
		if (fire > 0.0) { float m = texture(g_noise, vec2(vo.x + vo.z * 0.6, vo.y - vo.z * 0.8) * 0.21).g * 0.7 + 0.3 * n; sv = clamp(fire * 1.6 - m * 1.3, 0.0, 1.0) * (abs(vl.y * 255.0 - 236.0) < 0.5 ? 1.0 : vf);
			for (int i = 0; i < wc; i++) { vec3 d = vo - wu[i].xyz; float w = wu[i].w; vec3 hn = vec3(sin(wv[i].x), 0.0, cos(wv[i].x)); if (d.y < -1.2 || d.y > 3.2 || abs(dot(d, hn)) > 0.4) { continue; } float h = d.y / 3.0, u = abs(dot(d, vec3(hn.z, 0.0, -hn.x))) / (w * (1.0 + 0.8 * max(h, 0.0)) + 0.12); sv = max(sv, (1.0 - smoothstep(0.1, 1.35, u + (n - 0.5) * 0.5)) * (1.0 - smoothstep(-0.1, 1.1, h + (n - 0.5) * 0.4)) * 1.25 * smoothstep(-0.4, 0.0, d.y) * smoothstep(0.1, 0.8, fire)); }
		} else { sv = 0.0; }
	}
	#endif
	if (l < 21) {
		vec4 t = texture(ca, vec3(vu, float(l))); t.rgb *= mean[l].rgb; // 整层均色保留瓦垄和灰泥起伏
		 float u = dot(t.rgb, vec3(0.3333)); a *= mix(vec3(u), t.rgb, 0.55);
		float bs = 1.25 * (1.0 - smoothstep(120.0, 420.0, D)); if (bs > 0.01) { vec2 q = texture(na, vec3(vu, float(l))).xy * 2.0 - 1.0; N = bump(N, VERTEX, vu, q, bs); }
		ro = clamp(t.a * 0.55 + 0.42, 0.4, 1.0); a *= 0.80 + 0.40 * n; float n2 = texture(g_noise, vec2(vo.x + vo.z, vo.y * 1.7) / 31.0).r;
		a *= mix(1.0, (0.76 + 0.34 * n2) * (0.90 + 0.18 * texture(g_noise, vec2((vo.x + vo.z) * 0.55, vo.y * 0.045)).r), wall); // 墙上的大块深浅和雨水淌下来的道子
		if (wn.y > 0.35) { a = mix(a, a * vec3(0.72, 0.86, 0.62), smoothstep(0.55, 0.8, n2) * 0.5); }
	} else if (l == 22) { // 麻袋布：经纬线和一圈缝口
		// 把袋底到袋顶的明暗限制在原有两个端点之间。风车帆布的遮蔽为 1。
		ao = max(ao, .55);
		a *= mix(.70, 1., clamp((ao - .55) / .40, 0., 1.));
		vec2 w = vu * 1300.0; float f = clamp(1.6 - max(length(dFdx(w)), length(dFdy(w))) * 0.5, 0.0, 1.0), k = sin(w.x) * sin(w.y); a *= (1.0 + 0.13 * k * f * (1.0 - smoothstep(.75, 2., D))) * (0.72 + 0.5 * n) * (.88 + .22 * texture(g_noise, vu * .38).r); ro = 0.95; sp = 0.2;
	} else if (l == 23) { // 波纹铁：七厘米半一道
		float x = vu.x * 83.8, f = clamp(1.5 - max(length(dFdx(vu * 83.8)), length(dFdy(vu * 83.8))) * 0.45, 0.0, 1.0), rust = smoothstep(0.34, 0.84, texture(g_noise, vu * vec2(0.22, 0.5)).r * 0.55 + texture(g_noise, vu * vec2(0.9, 0.31)).g * 0.45 + 0.25 * n - 0.1); a = mix(a, vec3(0.15, 0.072, 0.038) * (0.6 + 0.8 * n), rust * 0.85);
		N = bump(N, VERTEX, vu, vec2(cos(x) * 0.62 * f, 0.0), 1.0); a *= 1.0 - 0.28 * f * (0.5 - 0.5 * sin(x)); ro = mix(0.48, 0.9, rust); sp = 0.5;
	} else if (l == 24) { // 编条：横条在竖桩两侧来回穿
		vec2 w = vu * vec2(4.2, 14.0); float r = floor(w.y), z = sin((w.x + r) * 3.14159), y = fract(w.y) - 0.5, f = clamp(1.4 - max(length(dFdx(w)), length(dFdy(w))), 0.0, 1.0); a *= mix(0.75, (0.45 + 0.75 * sqrt(max(0.0, 1.0 - 4.0 * y * y))) * (0.8 + 0.25 * z), f) * (0.7 + 0.6 * h11(r * 7.3 + floor(w.x * 0.5)));
		N = bump(N, VERTEX, vu, vec2(cos((w.x + r) * 3.14159) * 0.3, y * 1.3) * f, 1.0); ro = 0.9; sp = 0.25;
	} else if (l == 26) { // 沙袋垒的护壁：五十六厘米一个，上下压缝
		vec2 dent = (texture(g_noise, vu * .18).rg - vec2(.5)) * .055;
		float r = floor((vu.y+dent.y) / 0.165), q = (vu.x+dent.x) / 0.56 + h11(r * 3.1 + 7.0) * 0.9, s = h11(r * 7.7 + floor(q) * 3.3), f = clamp(1.4 - length(fwidth(vu)) * 7.0, 0.0, 1.0); vec2 e = vec2(fract(q) - 0.5, fract((vu.y+dent.y) / 0.165) - 0.5) * 2.0; float b = 1.0 - sqrt(pow(abs(e.x), 5.0) + pow(abs(e.y), 2.6));
		a *= mix(0.78, 1.12, s) * (0.68 + 0.6 * n) * mix(0.72, 0.22 + 0.78 * smoothstep(-0.02, 0.42, b), f); N = bump(N, VERTEX, vu, vec2(sign(e.x) * pow(abs(e.x), 4.0), sign(e.y) * pow(abs(e.y), 1.6)) * 0.75 * f, 1.0); ro = 0.95; sp = 0.2;
	} else if (l == 27) { // 垫板：十五厘米一条，中间漏出泥水
		float r = vu.x / 0.155, y = fract(r), f = clamp(1.5 - fwidth(r) * 1.3, 0.0, 1.0), sl = smoothstep(0.0, 0.06, y - 0.10) * smoothstep(0.0, 0.06, 0.94 - y); a *= mix(0.72, mix(0.14, 1.0, sl), f) * (0.65 + 0.5 * h11(floor(r))) * (0.6 + 0.8 * texture(g_noise, vec2(vu.x * 6.0, vu.y * 0.7)).g); ro = mix(0.35, 0.9, mix(1.0, sl, f));
	} else if (l == 25) { a = vec3(0.006); ro = 1.0; sp = 0.0; }
	else if (ro > 0.2 && ro < 0.27) { // 玻璃：每块略微歪一点，有的拉着帘子；天黑以后有的亮灯
		float id = vl.w, r = h11(floor(vo.x * 0.31 + vo.z * 0.37) * 7.0 + floor(vo.y * 0.4) * 3.0); N = normalize(N + vec3(h11(id * 91.7) - 0.5, h11(id * 37.1 + 3.0) - 0.5, 0.0) * 0.035 + vec3(texture(g_noise, vo.xy * 0.4).rg - 0.5, 0.0) * 0.03); ro = 0.06; sp = 0.65;
		a = mix(a, vec3(0.16, 0.15, 0.125) * (0.6 + 0.4 * sin(dot(vo.xz, vec2(9.0, 11.0)))), step(0.55, r) * 0.55) * (0.7 + 0.6 * n);
		if (id >= 0.0) { em = vec3(1.0, 0.56, 0.22) * (0.5 + 0.9 * h11(id * 53.0)) * env.z * step(h11(id * 77.7 + 1.0), litw) * (0.75 + 0.25 * sin(dot(vo.xz, vec2(9.0, 11.0)))); }
	}
	a *= mix(0.62, 1.0, smoothstep(0.45, 0.95, ao)); float soot = clamp(sv * 1.5 - 0.35 * n - 0.15 + sc * (0.4 + 1.1 * n), 0.0, 1.0); a = mix(a, vec3(0.020, 0.017, 0.015) * (0.6 + 0.8 * n), soot); ro = mix(ro, 0.95, soot);
	if (env.x > 0.) {
		float material_id = mean[min(l, 31)].w;
		bool tile = l < 21 && material_id >= 12. && material_id <= 16.;
		if (vl.z > .5 || tile) {
			vec2 snow_uv = vo.xz * .018 + vec2(vo.y * .009, -vo.y * .014);
			float flakes = texture(g_noise, snow_uv).r * .68 + texture(g_noise, snow_uv.yx * 3.7).g * .32;
			float cover = smoothstep(.33, .67, flakes + (env.x - .5) * .85);
			// 筒瓦、压顶和四坡脊有竖直的窄立面，让积雪略包过顶边。草顶与苇墙仍只积在上面。
			float slope = tile ? smoothstep(-.34, .20, wn.y) : smoothstep(.36, .68, wn.y);
			float s = min(1.,env.x * 1.55) * cover * slope * (1. - soot * .8);
			a = mix(a, vec3(.70,.73,.79) * (.84 + .24 * flakes), s); ro = mix(ro, .75, s);
			N = normalize(mix(N, mat3(VIEW_MATRIX) * wn, .80 * s));
		}
	}
	if (abs(vl.y * 255.0 - 236.0) < 0.5 && vs < 1.5) { ao *= dim; sp = 0.12; a = mix(a, vec3(dot(a,vec3(.30,.59,.11))), .23); }
	if (env.y > 0.0) { float w = env.y * (l < 31 ? 1.0 : 0.4); a *= 1.0 - 0.30 * w; ro = mix(ro, ro * 0.45, w * (0.45 + 0.55 * smoothstep(0.2, 0.9, wn.y))); }
	IRRADIANCE = vec4(g_amb(mat3(INV_VIEW_MATRIX) * N), 1.);
	ALBEDO = a; ROUGHNESS = ro; SPECULAR = sp; NORMAL = N; AO = ao; EMISSION = em * (1.0 - soot);
	#ifdef GLASS
	float fresnel = pow(max(0., 1. - abs(dot(N, VIEW))), 3.);
	ALPHA = mix(.59, .94, fresnel); ALBEDO = vec3(.025,.031,.038); ROUGHNESS = .08;
	vec3 reflected = mat3(INV_VIEW_MATRIX) * reflect(-VIEW, N);
	EMISSION = mix(g_gnd.rgb, g_hor.rgb, smoothstep(-.25,.3,reflected.y)) * (.055 + .17*fresnel); // 门窗真挖了洞的房子：玻璃透明
	#endif
	SHADE
}
