// 人、马、炮共用。骨骼动画在显卡上算：动作烘在一张半精度贴图里，一行是一帧，三个像素是一根骨头
//   KIND 0 人 1 马（含骑手） 2 炮、前车      NEAR 2 近（有零件信息） 1 中 0 远（只有顶点色）
// 每个实例：MODEL_MATRIX 位置朝向；INSTANCE_CUSTOM = 帧a（小数：上身转多少）、帧b、混合、染色号+随机数；COLOR = 上一动作的帧（小数：后坐）、权重、截断方式、备用
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform sampler2D bn : filter_nearest, repeat_disable, hint_default_black;
uniform sampler2D ta : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D tb : filter_linear_mipmap_anisotropic, repeat_disable, hint_default_black;
uniform vec3 skin = vec3(0.0);
uniform vec4 plate = vec4(0.0);
uniform vec3 dc[7]; uniform vec3 dt[7]; uniform vec4 db = vec4(0.0);
uniform float moust = 0.0; uniform float iron = 0.0; uniform float strap = 0.0;
global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable;
global uniform vec4 g_soil; global uniform vec4 g_dust; // w：身上的土、衣服旧的程度

varying vec3 vb; varying vec3 vnb; varying vec4 vc; varying vec4 vm; varying flat vec2 vi;

void pose(int r, ivec4 j, vec4 w, inout vec4 a, inout vec4 b, inout vec4 c) {
	for (int i = 0; i < 4; i++) {
		if (w[i] <= 0.0) { continue; }
		int x = j[i] * 3; a += texelFetch(bn, ivec2(x, r), 0) * w[i]; b += texelFetch(bn, ivec2(x + 1, r), 0) * w[i]; c += texelFetch(bn, ivec2(x + 2, r), 0) * w[i];
	}
}

#if KIND == 0
float torso(float j) { return j == 1.0 ? 0.42 : ((j > 1.5 && j < 12.5) || (j > 18.5 && j < 19.5)) ? 1.0 : 0.0; }
#endif

void vertex() {
	vec4 jf = floor(CUSTOM0 * 255.0 + 0.5); ivec4 j = ivec4(jf); vec4 w = CUSTOM1; w /= (w.x + w.y + w.z + w.w);
	vec4 A = vec4(0.0), B = vec4(0.0), C = vec4(0.0); float mx = INSTANCE_CUSTOM.z, pw = COLOR.y;
	pose(int(INSTANCE_CUSTOM.x), j, w * (1.0 - mx) * (1.0 - pw), A, B, C);
	#if NEAR > 0
	if (mx > 0.01) { pose(int(INSTANCE_CUSTOM.y), j, w * mx * (1.0 - pw), A, B, C); } else { A /= 1.0 - mx; B /= 1.0 - mx; C /= 1.0 - mx; }
	if (pw > 0.01) { pose(int(COLOR.x), j, w * pw, A, B, C); } else { A /= 1.0 - pw; B /= 1.0 - pw; C /= 1.0 - pw; }
	#else
	{ float q = (1.0 - mx) * (1.0 - pw); if (q > 0.01) { A /= q; B /= q; C /= q; } else { A = vec4(0.0); B = vec4(0.0); C = vec4(0.0); pose(pw > 0.5 ? int(COLOR.x) : int(INSTANCE_CUSTOM.y), j, w, A, B, C); } }
	#endif
	vec4 v = vec4(VERTEX, 1.0); vec3 n0 = NORMAL; vb = VERTEX; vnb = n0;
	vec3 p = vec3(dot(A, v), dot(B, v), dot(C, v)); vec3 n = vec3(dot(A.xyz, n0), dot(B.xyz, n0), dot(C.xyz, n0));
	#if KIND == 0
	float ft = fract(INSTANCE_CUSTOM.x), fk = fract(COLOR.x);
	if (ft + fk > 0.0) { // 行进射击：上身自己转，腿不动
		float tw = torso(jf.x) * w.x + torso(jf.y) * w.y + torso(jf.z) * w.z + torso(jf.w) * w.w;
		if (tw > 0.01) { float k = fk * tw; p.y += k * 0.055 * max(p.z - 0.05, 0.0); p.z -= k * 0.034; if (ft > 0.0) { float t = (ft - 0.5) * 3.4 * tw, c = cos(t), s = sin(t); p.xz = vec2(c * p.x + s * p.z, c * p.z - s * p.x); n.xz = vec2(c * n.x + s * n.z, c * n.z - s * n.x); } }
	}
	if (COLOR.z > 0.5) { // 坐在车里、飞机里的人：藏在壳子里的下半身收起来
		float h = COLOR.z < 1.5 ? 0.47 : 0.94;
		if (COLOR.z < 1.5 && p.y < 1.05) { p.x = clamp(p.x, -0.225, 0.225); p.z = min(p.z, 0.34); }
		if (p.y < h) { p.y = h; p.xz = clamp(p.xz, vec2(-0.17, -0.16), vec2(0.17, 0.14)); }
	}
	#endif
	VERTEX = p; NORMAL = normalize(n); vc = CUSTOM2; vm = CUSTOM3; vi = vec2(floor(INSTANCE_CUSTOM.w), fract(INSTANCE_CUSTOM.w));
}

vec3 grain(vec3 N, vec3 p, float h) { vec3 a = dFdx(p), b = dFdy(p), r = cross(b, N), q = cross(N, a); float d = dot(a, r); vec3 g = sign(d) * (dFdx(h) * r + dFdy(h) * q); return normalize(abs(d) * N - g); }
vec3 bumpy(vec3 N, vec3 p, vec2 uv, vec2 nxy) { vec3 a = dFdx(p), b = dFdy(p); vec2 c = dFdx(uv), d = dFdy(uv); vec3 b2 = cross(b, N), a2 = cross(N, a); vec3 T = b2 * c.x + a2 * d.x, B = b2 * c.y + a2 * d.y; float m = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); vec2 q = nxy * 2.0 - 1.0; return normalize(T * m * q.x - B * m * q.y + N * sqrt(max(1.0 - dot(q, q), 0.05))); }
float tri(vec3 q, vec3 n) { n *= n; return texture(g_noise, q.zy).g * n.x + texture(g_noise, q.xz).g * n.y + texture(g_noise, q.xy).g * n.z; }
float lum(vec3 c) { return dot(c, vec3(0.3, 0.55, 0.15)); }
vec3 tint(vec3 c, vec2 I) {
	float r = smoothstep(0.035, 0.16, c.r - max(c.g, c.b) * 1.75), l = c.r;
	if (I.x == 1.0) { c = mix(c, vec3(0.13, 0.21, 0.10) * l * 1.25, r); } else if (I.x == 2.0) { c = mix(c, vec3(0.12, 0.16, 0.33) * l * 1.05, r); }
	return c * (0.84 + 0.30 * fract(I.y * 13.7));
}
// 没有统一军服的年代：贴图透明通道标出外衣与裤子，按人换颜色
vec3 dye(vec4 q, vec2 I) {
	if (db.z < 0.5) { return q.rgb; }
	float a = (q.a - 0.7843) / 0.2157, wt = clamp(a, 0.0, 1.0), wc = clamp(-a, 0.0, 1.0), l = lum(q.rgb), r = fract(I.y * 29.7); int i = int(r * db.z), k = db.w > 0.0 ? int(fract(I.y * 53.3) * db.w) : i;
	vec3 c = mix(q.rgb, dc[i] * min(l / db.x, 1.9), wc * 0.94); return mix(c, dt[k] * min(l / db.y, 1.9), wt * 0.94);
}
vec3 lin(vec3 c) { return pow(clamp(c, 0.0, 1.0), vec3(2.2)); }

void fragment() {
	vec3 N0 = normalize(NORMAL), N = N0, P = VERTEX, c; float D = length(P), od = 1.0, mk = 1.0, hr = 0.0, ro = 0.8, me = 0.0, ao = 1.0, sk = 0.0; vec3 nb = abs(normalize(vnb));
	#if NEAR > 0 && KIND < 2
	c = dye(texture(ta, UV), vi); vec4 b = texture(tb, UV);
	me = smoothstep(0.49, 0.53, b.z); ro = me > 0.5 ? (b.z - 0.52) / 0.48 : b.z / 0.48; ro = clamp(ro, 0.12, 1.0); ro = max(ro, mix(0.12, 0.5, smoothstep(8.0, 40.0, D)));
	if (iron > 0.5 && me > 0.5) { ro = clamp(ro + 0.17, 0.40, 0.8); c *= 0.86; }
	#if NEAR > 1
	vec3 sk0 = skin.r > 0.0 ? skin : vec3(0.599, 0.354, 0.239); float L0 = max(lum(c), 0.001), Lk = lum(sk0), sn = smoothstep(0.36, 0.18, length(c / L0 - sk0 / Lk)) * smoothstep(min(0.05, Lk * 0.25), min(0.12, Lk * 0.6), L0) * (1.0 - me);
	N = bumpy(N, P, UV, b.xy);
	{
		float k1 = 1.0 - smoothstep(9.0, 24.0, D), k2 = 1.0 - smoothstep(2.5, 7.0, D);
		if (k1 > 0.01) { // 衣料的褶皱和粗细，铁器的磕碰
			vec3 q = vb; float w = tri(q * vec3(1.7, 1.15, 1.7) + vi.y, nb), f = tri(q * vec3(7.3, 5.1, 7.3), nb), cl = 1.0 - me, co = 1.0 - 0.8 * sn; hr = 1.0 - smoothstep(0.3, 0.7, vc.a);
			#if KIND == 1
			if (UV.x > 0.5) { co = 0.16; if (hr < 0.5) { float fu = tri(q * vec3(46.0, 40.0, 7.0) + vi.y * 3.0, nb), mu = tri(q * vec3(3.1, 2.6, 2.3) + vi.y * 5.0, nb); c *= 1.0 + ((fu - 0.5) * 0.26 * k1 + (mu - 0.5) * 0.16) * cl; N = normalize(mix(N, grain(N, P, (mu * 0.0022 + fu * 0.00035 * k1) * cl), 0.8 * k1)); ro = mix(ro, 0.56 + 0.20 * fu, cl * 0.6); } }
			#endif
			c *= 1.0 + (f - 0.5) * mix(0.20, 0.18, me) * co * k1; ro = clamp(ro + (f - 0.5) * 0.30 * me * k1, 0.1, 1.0); N = normalize(mix(N, grain(N, P, w * 0.008 * cl + f * 0.0014 * cl + f * 0.0006 * me), k1 * 0.8 * mix(co, 1.0, me)));
			if (k2 > 0.01) { float t = tri(q * 31.0, nb); c *= 1.0 + (t - 0.5) * 0.22 * cl * co * k2; vec2 wv = vec2(vb.x + vb.z, vb.y) * 1450.0; float px = length(fwidth(wv)), th = sin(wv.x) * sin(wv.y), kw = k2 * cl * step(0.5, co) * (1.0 - smoothstep(1.2, 3.0, px)) * (1.0 - hr); c *= 1.0 + th * 0.10 * kw; ro = mix(ro, max(ro, 0.86), kw); }
			ro = mix(ro, 0.50 + 0.12 * f, sn * k1);
		}
		if (hr > 0.5) { c *= 0.34 + 0.95 * vc.r; ro = 0.68; me = 0.0; }
	}
	#else
	{ vec2 px = vec2(textureSize(ta, 0)), a1 = dFdx(UV) * px, a2 = dFdy(UV) * px; float mp = 0.5 * log2(max(max(dot(a1, a1), dot(a2, a2)), 1.0)); c = mix(c, dye(vec4(lin(vc.rgb), vc.a), vi), smoothstep(4.4, 6.2, mp)); }
	#endif
	#if KIND == 1
	if (UV.x > 0.5) { // 白袜子、毛色深浅、腿上的泥
		float w = 1.0 - smoothstep(0.0, 0.02, UV.y - 0.71); c *= mix(vec3(1.0), mix(vec3(0.72, 0.70, 0.70), vec3(1.35, 1.22, 1.05), fract(vi.y * 5.17)), w); if (me < 0.5) { ro = max(ro, 0.62); }
		float h1 = fract(vi.y * 17.31), lg = smoothstep(0.62 + 0.3 * h1, 0.05, vb.y) * max(0.0, 0.30 + 0.45 * h1 + 0.3 * g_soil.w); c = mix(c, mix(g_soil.rgb * 0.36, g_dust.rgb * 0.42, 0.35) * (0.8 + 0.4 * h1), min(lg * 0.8, 0.85) * (1.0 - me));
	}
	#endif
	#else
	c = dye(vec4(lin(vc.rgb), vc.a), vi);
	#endif
	#if NEAR > 1
	if (vm.w < 0.5) { // 现做的零件：颜色在顶点上，木纹、皮面、布纹、铁锈现算
		float kd = floor(vm.w * 255.0 + 0.5); if (kd > 31.5) { kd -= 32.0; mk = 0.0; }
		od = 0.0; hr = 0.0; N = N0; c = lin(vc.rgb); me = vm.y; ro = vm.z; float k1 = 1.0 - smoothstep(5.0, 18.0, D), k2 = 1.0 - smoothstep(1.5, 6.0, D); vec3 q = vb, n = nb;
		if (kd < 0.5) { float a = tri(q * 9.0 + vi.y, n), b2 = tri(q * vec3(70.0, 11.0, 70.0), n); c *= 1.0 + (a - 0.5) * 0.28 * k1 + (b2 - 0.5) * 0.16 * k2; ro = clamp(ro + (a - 0.5) * 0.22 * k1 + (b2 - 0.5) * 0.16 * k2, 0.14, 1.0); }
		else if (kd < 1.5) { float a = texture(g_noise, vec2(q.x * 31.0 + q.z * 47.0, q.y * 1.9) + vi.y).g, b2 = texture(g_noise, vec2(q.x * 83.0 + q.z * 71.0, q.y * 5.3)).g; c *= 1.0 + (a - 0.5) * 0.75 * k1 + (b2 - 0.5) * 0.40 * k2; ro += (a - 0.5) * 0.18; N = normalize(mix(N, grain(N, P, (b2 - 0.5) * 0.0005), k2 * 0.7)); }
		else if (kd < 2.5) { float a = tri(q * 7.0 + vi.y, n), b2 = tri(q * 53.0, n); c *= 1.0 + (a - 0.5) * 0.42 * k1 + (b2 - 0.5) * 0.26 * k2; ro = clamp(ro + (a - 0.5) * 0.25, 0.2, 1.0); N = normalize(mix(N, grain(N, P, b2 * 0.0005), k2 * 0.6)); }
		else if (kd < 3.5) { float a = tri(q * 6.0 + vi.y, n), b2 = tri(q * 37.0, n); c *= 1.0 + (a - 0.5) * 0.24 * k1 + (b2 - 0.5) * 0.24 * k2; vec2 wv = vec2(q.x + q.z, q.y) * 1450.0; float px = length(fwidth(wv)); c *= 1.0 + sin(wv.x) * sin(wv.y) * 0.10 * k2 * (1.0 - smoothstep(1.2, 3.0, px)); }
		else if (kd < 4.5) { float b2 = tri(q * 61.0, n); c *= 1.0 + (b2 - 0.5) * 0.10 * k2; }
		else if (kd < 5.5) { c *= 1.0 + sin((q.y * 2.2 + q.x + q.z) * 900.0) * 0.18 * k2; }
		else if (kd < 7.5) { float b2 = tri(q * vec3(90.0, 14.0, 90.0), n); c *= 1.0 + (b2 - 0.5) * 0.45 * k1; }
	}
	ao *= 1.0 - 0.80 * vm.x; c *= 1.0 - 0.45 * vm.x;
	#endif
	c = tint(c, vi);
	if (!FRONT_FACING) { ro = max(ro, 0.72); ao *= 0.86;
		#if KIND < 2
		float sx = KIND == 1 ? UV.x * 2.0 : UV.x; if (sx > 0.5 && sx < 0.7 && UV.y > 0.6 && UV.y < 0.8) { c *= 0.55; ao = min(ao, 0.7); }
		#endif
	}
	#if KIND == 0
	#if NEAR > 0
	if (plate.z > 0.0 && od > 0.5 && vc.a > 0.95 && vb.z > 0.02 && vb.y > plate.y - plate.w * 1.25 && vb.y < plate.y + plate.w * 1.25 && abs(vb.x - plate.x) < plate.z * 1.2 && c.r > c.b * 6.0 && c.g > c.r * 0.28 && c.r > 0.05) { me = 0.92; ro = 0.30; c = vec3(0.74, 0.47, 0.16); }
	if (strap > 0.5 && vc.a > 0.795 && vc.a < 0.815 && vb.y > 1.40 && vb.y < 1.475) { vec3 s0 = skin.r > 0.0 ? skin : vec3(0.599, 0.354, 0.239); float l = lum(c), jw = smoothstep(-0.003, 0.003, vb.y - 1.465 + 0.33 * max(vb.z, 0.0)), lw = smoothstep(1.474, 1.468, vb.y); c = mix(c, s0 * mix(0.80, 0.96, smoothstep(1.43, 1.465, vb.y)), max(smoothstep(0.15, 0.06, l), lw) * jw); N = normalize(mix(N, N0, lw * jw)); me *= 1.0 - lw * jw; ro = mix(ro, 0.55, lw * jw); }
	#endif
	if (skin.r > 0.0) { float L = max(lum(c), 0.001), Ls = lum(skin), q = L / Ls; sk = smoothstep(0.34, 0.16, length(c / L - skin / Ls)) * smoothstep(0.40, 0.60, q) * smoothstep(2.1, 1.7, q) * (1.0 - me); float nf = sk * (1.0 - smoothstep(1.41, 1.44, vb.y) * smoothstep(0.0, 0.03, vb.z)); c = mix(c, skin * q, 0.45 * nf) * mix(1.0, pow(max(q, 1.0), -0.75), nf); }
	{
		float h1 = fract(vi.y * 17.31), h2 = fract(vi.y * 41.7), h3 = fract(vi.y * 71.9), mxc = max(c.r, max(c.g, c.b)), mnc = min(c.r, min(c.g, c.b));
		float wh = (1.0 - smoothstep(0.22, 0.42, (mxc - mnc) / max(mxc, 0.001))) * smoothstep(0.05, 0.12, mxc) * smoothstep(0.02, 0.10, vb.y) * smoothstep(1.02, 0.92, vb.y) * od;
		vec3 tr = h1 < 0.46 ? vec3(1.0, 0.97, 0.90) : h1 < 0.70 ? vec3(0.66, 0.61, 0.52) : h1 < 0.86 ? vec3(0.46, 0.38, 0.29) : vec3(0.52, 0.56, 0.64); tr = mix(vec3(1.0), tr, 0.45);
		c = mix(c, c * tr, wh); float lu = lum(c); c = mix(c, vec3(lu) * vec3(1.05, 1.0, 0.95), 0.05 + 0.16 * h2);
		float md = smoothstep(0.34 + 0.36 * h3 + 0.25 * max(g_soil.w, 0.0), 0.03, vb.y) * max(0.0, 0.35 + 0.6 * h2 + 0.25 * g_soil.w) * mk; c = mix(c, mix(g_soil.rgb * 0.36, g_dust.rgb * 0.42, 0.35) * (0.8 + 0.5 * h1), min(md * 0.8, 0.9));
		c = mix(c, g_dust.rgb * 0.40, max(g_soil.w, 0.0) * (0.06 + 0.16 * h1) * smoothstep(1.35, 0.3, vb.y));
		float fc = smoothstep(1.40, 1.43, vb.y) * smoothstep(0.10, 0.08, abs(vb.x)) * smoothstep(0.02, 0.05, vb.z);
		if (h2 < moust) { float ax = abs(vb.x), t = ax / mix(0.026, 0.033, h3), yc = 1.4967 - 0.08 * ax - (h1 < 0.35 ? -2.2 : 3.4) * ax * ax, hw = mix(0.0042, 0.0008, t * t) * (0.72 + 0.28 * smoothstep(0.0, 0.004, ax)) * mix(0.8, 1.2, h1), mo = smoothstep(hw + 0.0011, hw - 0.0011, abs(vb.y - yc)) * smoothstep(1.03, 0.90, t) * step(0.09, vb.z) * (0.86 + 0.14 * sin(vb.x * 5200.0 + vb.y * 1900.0)); c = mix(c, mix(vec3(0.030, 0.018, 0.011), vec3(0.13, 0.075, 0.035), h3 * h3), mo * 0.86); }
		c *= mix(vec3(1.0), mix(vec3(0.80, 0.74, 0.69), vec3(1.14, 1.10, 1.07), h3), max(fc * smoothstep(1.60, 1.58, vb.y), sk));
		#if NEAR > 1
		float fs = max(smoothstep(1.40, 1.43, vb.y) * smoothstep(1.64, 1.60, vb.y) * smoothstep(0.10, 0.08, abs(vb.x)) * smoothstep(0.0, 0.04, vb.z) * (1.0 - me), sk * 0.8); BACKLIGHT = c * vec3(0.55, 0.20, 0.11) * fs;
		#endif
	}
	#endif
	c = mix(vec3(lum(c)), c, 0.92);
	ALBEDO = clamp(c, 0.0, 1.0); METALLIC = me; ROUGHNESS = clamp(ro, 0.08, 1.0); SPECULAR = 0.45; AO = ao; AO_LIGHT_AFFECT = 0.35; NORMAL = N;
}
