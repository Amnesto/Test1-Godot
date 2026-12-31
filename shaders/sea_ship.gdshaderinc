// 船壳。材质的画法照网页版 nv_view.js 的 HV、HF 搬过来，光、雾、云影用全场共用的那一套（shade.gdshaderinc）。
// HURT：有破洞、断成两截的船用；SHADOW：只投影子
#include "res://shaders/shade.gdshaderinc"
#include "res://shaders/sea_ship_pool.gdshaderinc"
varying vec3 vL; varying vec3 vC; varying vec2 vS; varying flat vec4 vK; varying flat vec4 vI; varying float vX;
// vK：材质、烧黑几成、是不是舱里、种类；vI：漆、船艉图第几层、潮湿、灯
#ifdef HURT
varying vec3 vRay;
varying flat vec4 vH; // 破洞从第几格起、这一截从哪到哪（两个数一样就是没断）、桅断在多高（没断就很大）
#endif

void vertex() {
	int o = int(INSTANCE_CUSTOM.x + .5), k = int(CUSTOM0.x * 255. + .5), w = int(CUSTOM0.y * 255. + .5) + 256 * int(CUSTOM0.z * 255. + .5), fl = int(CUSTOM0.w * 255. + .5), part = int(CUSTOM1.x * 255. + .5) + 256 * int(CUSTOM1.y * 255. + .5), mt = int(CUSTOM1.z * 255. + .5);
	vec4 h0 = pl(o), h1 = pl(o + 1), h2 = pl(o + 2); vec3 p = VERTEX, n = NORMAL; bool off = (fl & 8) != 0; float burn = 0., az = 1e6; vS = UV; // az：活动部件装在船长的哪一处
	if (part > 0 && part < 4095) {
		float state = pl(int(h0.z) + (part >> 2))[part & 3];
		if (state >= 4096.) {
			// 整组零件绕同一支座折倒。原始船坐标 vL 仍然用于弹孔和断面，命中痕迹跟着移动。
			int i = o + int(state - 4096.);
			vec4 x = pl(i), y = pl(i + 1);
			mat3 basis = mat3(x.xyz, y.xyz, pl(i + 2).xyz);
			p = basis * p + pl(i + 3).xyz;
			p.y = max(x.w, p.y);
			n = normalize(transpose(inverse(basis)) * n);
			burn = y.w;
		} else {
			off = off || state > 1.5;
			burn = min(state, 1.);
		}
	}
	if (k == 4 || k == 6) {
		int q = int(h0.x) + w * 2; vec4 a = pl(q), b = pl(q + 1); vec3 r = p - a.xyz; az = a.z; off = off || b.w > 1.5; burn = max(burn, b.w);
		if (mt == 6) b.xyz = vec3(0.); // 炮门盖装在船壳上，不跟着炮后坐、转
		if (b.z < 0.) r.z += b.z; if ((fl & 1) != 0) { r.z -= a.w + max(b.z, 0.); float c = cos(b.y), s = sin(b.y); r.yz = vec2(r.y * c + r.z * s, r.z * c - r.y * s); n.yz = vec2(n.y * c + n.z * s, n.z * c - n.y * s); r.z += a.w; }
		turn2(r.xz, b.x); turn2(n.xz, b.x); p = a.xyz + r;
	} else if (k == 1) { az = pl(int(h0.y) + w * 3).y; off = !mast(int(h0.y), w, (fl & 2) != 0, (fl & 4) != 0, p, n) || off; }
	else if (k == 2) {
		vec4 a = pl(int(h0.w) + w); az = a.z; off = off || a.w < -100.; float sd = sign(a.x), u = max(0., sd * (p.x - a.x)), am = a.x > 0. ? h2.y : h2.z, f = h2.x * sign(am) + a.w * 6.2832; am = abs(am);
		float brk = a.x > 0. ? floor(h2.w / 64.) : mod(h2.w, 64.); if (ph1(float(w) * .37 + 1.7) * 63. < brk) { float at = .3 + 1.2 * ph1(float(w) + 5.); if (u > at) p = a.xyz + (p - a.xyz) * at / u; }
		float inb = pl(o + 3).z; inb = (a.x > 0. ? floor(inb / 64.) : mod(inb, 64.)) / 63.; vec3 r = p - a.xyz; r *= 1. - .96 * inb * smoothstep(0., .02, u); am *= 1. - inb; float sw = .42 * am * sin(f) * sd, up = (.05 + .13 * am * cos(f)) * sd; turn2(r.xz, -sw); float c = cos(up), s = sin(up); r.xy = vec2(c * r.x - s * r.y, s * r.x + c * r.y); turn2(n.xz, -sw); n.xy = vec2(c * n.x - s * n.y, s * n.x + c * n.y); p = a.xyz + r; vS = vec2(0.);
	} else if (k == 3) { vec4 a = pl(int(h1.x) + w); az = a.z; vec2 r = p.xy - a.xy; float c = cos(a.w), s = sin(a.w); p.xy = a.xy + vec2(c * r.x - s * r.y, s * r.x + c * r.y); n.xy = vec2(c * n.x - s * n.y, s * n.x + c * n.y); vS = vec2(0.); }
	else if (k == 7) { vec4 a = pl(int(h1.y) + w); az = a.z; vec2 r = p.xz - a.xz; turn2(r, a.w); p.xz = a.xz + r; turn2(n.xz, a.w); }
	else if (k == 5) { vec4 a = pl(int(h1.z) + w * 2), b = pl(int(h1.z) + w * 2 + 1); az = a.z; vec2 r = p.xz - a.xz; turn2(r, a.w); p.xz = a.xz + r; turn2(n.xz, a.w); off = off || b.y > 1.5; burn = max(burn, b.y); if (b.x >= 0.) off = !mast(int(h0.y), int(b.x), false, true, p, n) || off; }
	else if (k == 8) { p.y -= pl(int(h1.w) - 1 - w).x; k = 0; } // 升降机随船身一起断，弹孔跟着台面
#if defined(HURT) || defined(SHADOW)
	if (INSTANCE_CUSTOM.y != INSTANCE_CUSTOM.z && az < 1e5 && (az < INSTANCE_CUSTOM.y || az > INSTANCE_CUSTOM.z)) off = true; // 断开以后，炮、桨、桅各跟各的那一截
#endif
	vL = VERTEX; vC = COLOR.rgb; vK = vec4(float(mt), burn, part == 4095 ? 1. : (part == 0 ? 0. : -1.), float(k)); vI = INSTANCE_CUSTOM.wwww; vI.x = COLOR.a; vI = vec4(floor(INSTANCE_CUSTOM.w / 256.), mod(INSTANCE_CUSTOM.w, 256.), pl(o + 3).w, pl(o + 3).y);
#ifdef HURT
	vH = vec4(h1.w, INSTANCE_CUSTOM.y, INSTANCE_CUSTOM.z, 1e6); if (k == 1 && (fl & 6) == 0) { int q = int(h0.y) + w * 3; if (pl(q + 1).x != 0. && pl(q + 1).w < .5) vH.w = pl(q).z; }
#endif
#ifdef SHADOW
	vI.xy = INSTANCE_CUSTOM.yz; // 影子用不上漆，借来放这一截从哪到哪
	p -= transpose(mat3(MODEL_MATRIX)) * INV_VIEW_MATRIX[2].xyz * .08; // 投影子用的是粗一档的网格，往背光那边让八厘米，免得炮塔顶上一圈圈的假影子
#endif
	VERTEX = p; NORMAL = n; vec3 e = (MODELVIEW_MATRIX * vec4(p, 1.)).xyz; vX = length(e) * 2. / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y); if (off) VERTEX = vec3(0.);
#ifdef HURT
	vRay = transpose(mat3(MODELVIEW_MATRIX)) * e;
	// 甲板、尾廊这些薄板正反两面叠在同一处，两面都画就抢：背着镜头的那面往后让一点点，位置不变
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.); if (!off && dot((MODELVIEW_MATRIX * vec4(n, 0.)).xyz, e) > 0.) POSITION = PROJECTION_MATRIX * vec4(e * (1. + max(.02, vX * .8) / length(e)), 1.);
#endif
}

#ifndef SHADOW
uniform sampler2D paints : filter_nearest, repeat_disable; // 一行一种漆：底色、五条炮门带、细白线（w 有没有）、桅箍（w 带子半宽）、桅、舷墙里面、门盖
uniform sampler2DArray art : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 pr[6];                                        // 六排炮门：头一个的 z、间隔、几个（小数 .5 是圆的）、离水多高
uniform vec4 row = vec4(1., 2., 0., -1.);                  // 下层炮门离水、层高、几层、船壳做法（−1 木 0 铆接 1 焊接）
uniform float thick = .1;                                  // 船壳多厚（米）
vec3 pt(int i) { return texelFetch(paints, ivec2(i, int(vI.x + .5)), 0).rgb; }
float pw(int i) { return texelFetch(paints, ivec2(i, int(vI.x + .5)), 0).a; }
vec4 nz(vec2 u) { return texture(g_noise, u); }
float h1(float n) { return fract(sin(n * 91.7) * 43758.5); }
// 顺着船舷淌下来的水痕、锈痕
float strk(vec2 p) { return smoothstep(.52, .78, nz(vec2(p.x * .62, p.y * .021)).r) * (.4 + .9 * nz(vec2(p.x * .09, p.y * .05 + .3)).g); }
vec3 grain(vec3 N, vec3 p, float h) { vec3 a = dFdx(p), b = dFdy(p), r = cross(b, N), q = cross(N, a); float d = dot(a, r); return normalize(abs(d) * N - sign(d) * (dFdx(h) * r + dFdy(h) * q)); }

#ifdef HURT
// 同一条板有共同的断头位置，靠近断口才细分成木茬。距离用米，避免大洞也长出整米宽的白边。
// 用船体坐标算形状，左右两头分别取样，曲面三角形分界和镜头移动都不会挪动裂纹。
float torn_edge(vec2 d, vec2 span, float seed, float boards) {
	float strip = floor(boards), t = fract(boards);
	float key = strip * 5.13 + seed + step(0., d.x) * 56.3;
	float split = h1(key), tilt = h1(key + 1.7);
	float chips = fract(t * 4. + tilt) - .5;
	float tooth = h1(floor(t * 4. + tilt) + key * 1.47);
	float end = (split - .5) * .67 + (tilt - .5) * .84 * (t - .5)
		+ (tooth - .5) * .18 + chips * (tilt - tooth) * .33;
	// 弧形的主缺口，端部阶梯状撕裂，上下缘偶有顺板缝脱落的一节。
	vec2 a = d / span;
	float shoulder = smoothstep(.05, .65, abs(a.x));
	a.x -= sign(d.x) * shoulder * end * min(1., .92 / span.x);
	a.y += (h1(seed + floor(d.x * 7.) * .43) - .5) * min(.16, .07 / span.y)
		+ (d.x / span.x) * .13 * (h1(seed * .33) - .5);
	a.y -= (t - .5) * min(.39, .22 / span.y) * (1. - .65 * shoulder);
	// 让整排翘板和碎缺有不同尺度，避免上下两道对称圆弧。
	a.y += .14 * sin(a.x * 5.2 + seed) + .065 * sin(a.x * 12.1 + seed * 3.);
	a.x += .14 * sin(a.y * 4.6 + seed * 2.);
	float dist = length(a);
	return (dist - 1.) * dist / max(.001, length(a / span)) - .02 * (1. - step(.001, dist));
}

// 木船只在这一舷开口，保留里层梁板、相邻舱壁和甲板。斜视时，沿视线检查板的背面，
// 两面都穿透才看得见船舱，否则见到的是有厚度的断面。舱内的肋材是独立网格。
void torn_plank(vec3 p, vec3 fn, vec4 c, vec4 e, inout vec4 r, inout float raw) {
	vec3 d = p - c.xyz;
	vec2 span = vec2(c.w * e.x, c.w);
	float wall = clamp(e.y, .018, .55);
	if (abs(vK.z) > .5 || p.x * c.x < 0. || vK.x == 2. || (p.y > .0 && abs(fn.y) > .86)) return;
	if (abs(d.z) > 1.55 * span.x + .28 || abs(d.y) > 1.58 * span.y + .31 ||
		abs(d.x) > max(.48, .42 + .8 * abs(d.y) + .8 * abs(d.z) + wall + .35 * span.y)) return;
	float seed = floor(c.z * 11.) * 1.3 + floor(c.y * 19.) * 3.79 + sign(c.x);
	float boards = (vK.x == 1. || vK.x >= 14. ? vS.y : p.y) * 3.4;
	float edge = torn_edge(d.zy, span, seed, boards);
	float soot = e.w - 2.;
	if (edge < 0.) {
		vec3 ray = normalize(vRay);
		float run = wall / max(.19, abs(dot(fn, ray)));
		vec2 diff = ray.zy * run;
		if (edge < -length(diff) - .36 || torn_edge(d.zy + diff, span, seed, boards + diff.y * 3.4) < 0.) {
			r.x = 1.;
			return;
		}
		// 断面向内逐渐变暗，内侧不再保留船壳漆色。
		float shade = clamp(-edge / max(.015, length(diff)), .0, 1.);
		r.z = 1.; r.w = min(r.w, edge);
		r.y = max(r.y, .21 + .56 * shade + soot * .14);
		raw = max(raw, .52 - shade * .35);
		return;
	}
	float fiber = h1(floor(boards * 8.) * .8 + seed + step(0., d.z) * 4.);
	float strip = h1(floor(boards) * 1.7 + seed);
	float grain = textureLod(g_noise, vec2(p.z * .7, boards * 1.6), 0.).r;
	float fleck = textureLod(g_noise, p.zy * 1.21 + seed, 0.).g;
	float end = smoothstep(.24, .83, abs(d.z) / span.x);
	float lip = min(.12, .041 + .105 * span.y);
	float scuff = lip * (.42 + .85 * fiber + .55 * grain + end * .60 * strip);
	float bare = 1. - smoothstep(.0, scuff + min(vX, .02), edge);
	float chip = smoothstep(.42, .72, .52 * grain + .48 * fiber) * (1. - smoothstep(.0, scuff * 1.65, edge));
	float halo = (.14 + min(.72, span.y * .63)) * (.5 + .69 * fleck + .25 * strip);
	float smoke = 1. - smoothstep(.0, halo, edge);
	// 长裂只压暗板缝，不挖空；裂缝延伸长度受实际受损范围限制。
	float t = fract(boards + .021 * sin(p.z * 12. + seed));
	float seam = min(t, 1. - t);
	float crack = (1. - smoothstep(.01, .064 + min(.13, vX * 2.), seam)) *
		(1. - smoothstep(.0, .12 + min(e.z, .50 * span.x), edge)) * end;
	float rim = max(bare, chip);
	raw = max(raw, rim * (.31 + .4 * fiber + .47 * grain));
	r.w = min(r.w, edge);
	r.z = max(r.z, rim);
	r.y = max(r.y, max(crack * .85, smoke * (soot * (.76 + .38 * fleck) + .26) * (1. - .67 * rim)));
}

// 破洞按船长分了 32 段，每段一格索引（偏移、数量），之后一个洞两格：中心、半径；弹来的方向、熏黑多少。
// 第二格 w ≥ 2 为木舷，x 是长高比、y 是板厚、z 是剩余裂缝半长、w 减二是熏黑程度。
// 返回 x 在洞里 y 熏黑 z 露出茬口 w 离洞边多远
vec4 holes(vec3 p, vec3 fn, float jr, out float raw) { // fn 这块板朝哪边；raw 新撕开的白茬有多重
	raw = 0.;
	vec4 r = vec4(0., 0., 0., 9.); int o = int(vH.x + .5); vec4 h = pl(o); if (h.x < .5) return r; int b = clamp(int((p.z / h.y * .5 + .5) * 32.), 0, 31);
	vec2 list = pl(o + 1 + b).xy;
	o += int(list.x + .5);
	int n = int(list.y + .5);
	for (int i = 0; i < n; i++) {
		vec4 c = pl(o + i * 2), e = pl(o + i * 2 + 1); vec3 d = p - c.xyz;
		// 飞行甲板：只裁这一层，保留下面的机库和舱壁。e.w 的绝对值是熏黑半径，e.y 表示已修补。
		if (e.w < 0.) {
			float burn = -e.w;
			if (abs(d.y) > .82 || dot(d.xz, d.xz) > burn * burn * 1.44) continue;
			vec2 u = d.xz / max(.25, c.w);
			float grain = nz(p.xz * .39).r - .5;
			float rag = (nz(u * .54 + c.xz).g - .5) * .37 + grain * .15 + (nz(p.xz * 1.75).r - .5) * .05;
			float dist = length(d.xz);
			float shade = 1. - smoothstep(burn * .35, burn, dist * (1. + rag));
			if (shade > .0) raw = -1.;
			if (e.y > .5) {
				vec2 a = abs(d.xz);
				float seam = max(a.x, a.y) - c.w * 1.12 - .14;
				if (c.w > .12 && seam < 0.) {
					float join = 1. - smoothstep(.01, .05, min(-seam, abs(fract(d.z / 1.8) - .5)));
					r.z = max(r.z, .52 + .32 * join);
					r.y = max(r.y, .22 + .35 * join);
					r.w = min(r.w, -seam);
				} else r.y = max(r.y, .42 * shade);
			} else if (c.w > .0) {
				float edge = dist - c.w * (1. + rag);
				if (edge < 0.) r.x = 1.;
				float lip = 1. - smoothstep(.0, .05 + min(c.w * .2, .68), edge);
				r.w = min(r.w, edge);
				r.z = max(r.z, lip);
				r.y = max(r.y, clamp(shade * (1.12 + .32 * grain) * (1. - .60 * lip), 0., 1.));
			} else {
				r.y = max(r.y, shade * (.96 + .16 * grain));
				r.z = max(r.z, .65 * (1. - smoothstep(0., burn * .37, dist)));
				r.w = min(r.w, dist / burn);
			}
			continue;
		}
		if (e.w >= 2.) {
			torn_plank(p, fn, c, e, r, raw);
			if (r.x > .5) return r;
			continue;
		}
		float R = c.w, so = e.w, far = R * 3.2 + .3;
		if (dot(d, d) > far * far || far < vX) continue;
		float al = dot(d, e.xyz);
		if (abs(al) > max(R * 1.2, .7)) continue;
		float l = length(d - al * e.xyz);
		float rag = (nz(vec2(p.z + p.x, p.y) * .9 / max(R, .12) * .35 + c.xy).r - .5) * .75 * R + (h1(jr + float(i) * 7.) - .5) * .45 * R;
		float s = l - R - rag;
		r.w = min(r.w, s); if (s < 0.) r.x = 1.; r.z = max(r.z, 1. - smoothstep(0., .10 + R * .22, s)); r.y = max(r.y, so * (1. - smoothstep(R * .2, R * 2.1 + .1, s)));
	}
	return r;
}
#endif

void fragment() {
	float D = length(VERTEX), px = vX, m = vK.w > 3.5 && vK.w < 4.5 && vK.x > 11.5 && vK.x < 12.5 ? 13. : vK.x; vec3 w = (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz, N = NORMAL, c = vC; float ro = .72, me = 0., ao = 1., rl = 0., em = 0.; bool wood = m > .5 && m < 2.5 || m > 13.5;
#ifdef HURT
	float jr = m > 1.5 && m < 2.5 ? floor(vS.x / .24) : floor(vS.y * 3.4); bool cutv = vH.y != vH.z && vK.w < .5; float raw = 0.; vec3 nL = normalize(cross(dFdx(vL), dFdy(vL)) + vec3(1e-9));
	// 断口：钢板撕得参差不齐；木船是一条条长短不一的断板
	float jag = row.w > -.5 ? (nz(vec2(vL.x, vL.y) * .11).r - .5) * 5. + (nz(vec2(vL.x, vL.y) * .63).g - .5) * 1.6 : (h1(jr * 3.7 + 11. * step(0., vL.x)) - .5) * 1.7 + (nz(vec2(vL.y * 3.1, vL.x * 2.3)).r - .5) * .7; if (cutv && (vL.z < vH.y + jag || vL.z > vH.z + jag)) discard;
	vec4 hl = vec4(0., 0., 0., 9.); if (vK.w < .5) { hl = holes(vL, nL, wood ? jr : 0., raw); if (hl.x > .5) discard; } if (cutv) { float e = min(abs(vL.z - vH.y - jag), abs(vL.z - vH.z - jag)); hl.z = max(hl.z, 1. - smoothstep(.0, row.w > -.5 ? .9 : .17, e)); if (row.w > -.5) hl.y = max(hl.y, .7 * (1. - smoothstep(.2, 7., e))); else raw = max(raw, 1. - smoothstep(.02, .16, e)); }
	bool back = !FRONT_FACING; if (back) N = -N; float spl = 9.; if (vH.w < 1e5) { spl = abs(vL.y - vH.w) - .06 - .55 * pow(nz(vec2((vL.x + vL.z) * 1.7, vL.x - vL.z)).r, 2.); if (spl < 0.) discard; } // 断桅：断口两头都是长长短短的木茬
#endif
	if (m < .5) c *= .85 + .3 * nz(vL.zy * .31).r;
	else if (m < 1.5) {
		// 木船舷侧：各层炮门的色带、板缝、水痕、水线下发绿的铜皮
		float z = vS.x, q = vS.y, r = (q - row.x) / row.y, i = clamp(floor(r + .5), 0., max(row.z - 1., 0.)), dd = abs(r - i) * row.y, aa = max(px, .02), bw = pw(7); vec3 base = pt(0); c = base;
		c = mix(c, pt(1 + int(min(i, 4.))), (1. - smoothstep(bw - aa, bw + aa, dd)) * (1. - step(row.z - .4, r) * step(row.x + row.y * (row.z - 1.) + bw + .1, q)));
		if (pw(6) > .5) c = mix(c, pt(6), (1. - smoothstep(.045, .045 + aa, abs(dd - bw - .05))) * clamp(.05 / aa, 0., 1.) * step(q, row.x + row.y * (row.z - .4)));
		float st = fract(q * 3.4), sl = smoothstep(.0, .10, st) * smoothstep(1., .90, st), det = clamp(1. - px * 9., 0., 1.), bt = step(.985, fract(z / 7.3 + floor(q * 3.4) * .37)); c *= mix(1., mix(.62, 1., sl) * (1. - .35 * bt), det * .75);
		float n = nz(vec2(z * .07, q * .35)).r, n2 = nz(vec2(z * .45, q * .11)).g; c *= .80 + .42 * n; float dk = smoothstep(.02, .22, c.r + c.g); c = mix(c, vec3(.22, .21, .19), smoothstep(.55, .85, n2) * .13 * dk); rl = (sl * .014 - .008 * bt) * det + n2 * .006;
		float k = strk(vec2(z, q)) * smoothstep(.3, 1.2, q); c = mix(c, c * vec3(.50, .46, .42), k * .55); c = mix(c, vec3(.36, .36, .34), smoothstep(2.6, .9, w.y) * smoothstep(.45, .75, n2) * .12 * mix(.10, 1., dk));
		c = mix(c, vec3(.045, .075, .062) * (.6 + .9 * n), 1. - smoothstep(.36, .42, q)); if (q < .42) ro = .5; float wl = smoothstep(1.7, .2, w.y); c *= 1. - .42 * wl; ro = mix(ro, .32, wl * .8);
	} else if (m < 2.5) {
		float u = vS.x / .24, k = fract(u), det = clamp(1. - px * 14., 0., 1.), id = floor(u), n = nz(vec2(vS.y * .05 + id * .13, id * .31)).r; c *= 1.15 * (.72 + .55 * n); c *= mix(1., smoothstep(0., .10, k) * smoothstep(1., .90, k) * .55 + .45, det);
		float j = abs(fract(vS.y / 6.1 + h1(id + 3.)) - .5) * 6.1; c *= 1. - .45 * (1. - smoothstep(.012, .02 + px, 3.05 - j)) * clamp(1. - px * 34., 0., 1.); c *= mix(1., .86 + .28 * h1(id * 1.7 + floor(vS.y / 6.1 + h1(id + 3.)) * 13.), clamp(1. - px * 7., 0., 1.));
		float a = nz(vS * .043).r, b = nz(vS * .21 + .4).g; c *= 1. - .24 * smoothstep(.55, .8, a); c = mix(c, c * 1.18, smoothstep(.55, .75, b) * .5); ro = mix(.82, .60, smoothstep(.55, .8, a)); rl = smoothstep(0., .12, k) * smoothstep(1., .88, k) * .008 * det + n * .004;
	} else if (m < 3.5) { float h = fract(vL.y / 1.45); c = pt(8) * (.75 + .45 * nz(vec2(vS.x * 2., vL.y * .06)).r); c = mix(c, pt(7), (1. - smoothstep(.055, .055 + px, abs(h - .5) * 1.45)) * clamp(.06 / max(px, .03), 0., 1.)); }
	else if (m < 4.5) { if (vI.y > .5) { vec4 t = texture(art, vec3(vS.x, 1. - vS.y, vI.y - 1.)); c = t.rgb; float gl = 1. - smoothstep(.55, .7, t.a); ro = mix(.6, .10, gl); em = gl; } }
	else if (m < 5.5) { ro = .45; me = .55; }
	else if (m < 6.5) c = pt(10) * (.85 + .3 * nz(vL.zy * .4).r);
	else if (m < 7.5) { float a = abs(vS.x), q = vS.y, y1 = row.x + row.y * (row.z - 1.); c = pt(9) * .9; float d = (1. - step(.42, abs(a - 1.7))) * step(y1 - .9, q) * (1. - step(y1 + .7, q)); c = mix(c, vec3(.02), d * .85); c *= .8 + .3 * nz(vS * .3).r; }
	else if (m < 8.5) c = pt(9) * (.75 + .4 * nz(vL.zy * .25).r);
	else if (m < 9.5) { c *= .7 + .6 * nz(vec2(vS.x * 1.1, vS.y * .6)).g; c *= mix(1., .82 + .18 * sin(vS.x * 17.), clamp(1. - px * 10., 0., 1.)); ro = .95; }
	else if (m < 10.5) { ro = .10; em = step(.35, h1(floor(vL.z * .8) + floor(vL.y * .7) * 13.)); }
	else if (m < 11.5) { vec2 e = abs(fract(vS * 3.2) - .5); float g = max(smoothstep(.30, .36, e.x), smoothstep(.30, .36, e.y)); c = mix(vec3(.01), c, mix(g, .55, clamp(px * 20., 0., 1.))); }
	else {
		c = mix(vec3(dot(c, vec3(.3, .55, .15))), c, .80) * .80; float z = vS.x, q = vS.y, aa = max(px, .02), det = clamp(1. - px * 9., 0., 1.), n = nz(vec2(z * .07, q * .35)).r, n2 = nz(vec2(z * .45, q * .11)).g;
		if (m < 12.5 && row.w > .5) {
			// 焊接的钢板：没有铆钉，只有浅浅的焊缝；蒙皮绷在肋骨上，一格一格微微凹下去
			float fx = fract(z / 9.1 + floor(q / 2.3) * .5), fy = fract(q / 2.3), e = min(min(fx, 1. - fx) * 9.1, min(fy, 1. - fy) * 2.3); c *= 1. - .07 * (1. - smoothstep(.014, .024 + aa, e)) * det; c *= .93 + .13 * n; float rb = cos(z * 6.2832 / 1.55), lg = cos(q * 6.2832 / 1.15); rl += (rb * .0026 + lg * .0014) * clamp(1. - px * 4., 0., 1.) * (.4 + .9 * n2);
			c = mix(c, vec3(.16, .085, .045), strk(vec2(z, q)) * .10 * smoothstep(4., .5, q) * smoothstep(.45, .85, nz(vec2(z * .021, .4)).g)); ro = .50;
		} else if (m < 12.5) {
			float r = floor(q / 1.5), fx = fract(z / 4.4 + r * .5), fy = fract(q / 1.5), e = min(min(fx, 1. - fx) * 4.4, min(fy, 1. - fy) * 1.5); c *= 1. - .24 * (1. - smoothstep(.012, .02 + aa, e)) * det; c *= .86 + .26 * n; c *= mix(1., .93 + .14 * h1(floor(z / 4.4 + r * .5) * 3.1 + r * 17.), clamp(1. - px * 3., 0., 1.)); c = mix(c, vec3(.17, .075, .03), smoothstep(.66, .95, n2) * .16);
			c = mix(c, vec3(.15, .066, .028), strk(vec2(z, q)) * .34 * smoothstep(4.6, .5, q) * smoothstep(.35, .75, nz(vec2(z * .021, .4)).g)); float rv = min(fx, 1. - fx) * 4.4, rh = min(fy, 1. - fy) * 1.5, d2 = clamp(1. - px * 26., 0., 1.);
			if (d2 > 0.) { vec2 g = vec2(fract(z / .22) - .5, fract(q / .22) - .5) * .22; float a = min(abs(rv - .11) < .11 ? length(vec2(rv - .11, g.y)) : 9., abs(rh - .11) < .11 ? length(vec2(g.x, rh - .11)) : 9.), b = smoothstep(.034, .016, a); rl += b * .010 * d2; c *= 1. + .10 * b * d2; } rl += smoothstep(.0, .03, e) * .010 * det + n2 * .004; ro = .46;
		} else if (m < 13.5) {
			// 漆面：按朝向取坐标，免得正面、顶上的纹路被拉成条
			vec3 g = abs(cross(dFdx(vL), dFdy(vL))); vec2 u = g.y > max(g.x, g.z) ? vL.xz : g.x > g.z ? vL.zy : vL.xy; float wa = 1. - smoothstep(.55, .8, g.y / (length(g) + 1e-9)), n1 = nz(u * .31).r, n3 = nz(u * vec2(.83, .12) + .3).g; c *= row.w > -.5 ? .91 + .17 * n1 : .84 + .30 * n1; ro = .52 + .16 * n3;
			if (row.w > -.5) {
				float hi = max(c.r, max(c.g, c.b)), sa = 1. - smoothstep(.10, .32, (hi - min(c.r, min(c.g, c.b))) / (hi + .01)), lt = smoothstep(.01, .05, hi) * sa, a2 = max(px, .004), dt = clamp(1. - px * 16., 0., 1.), wm = smoothstep(.42, .72, nz(u * vec2(.047, .09) + .13).r); c *= 1. - (.07 + .20 * wm) * strk(vec2(u.x * 1.25 + n1 * .5, u.y)) * wa * lt;
				c = mix(c, vec3(.17, .078, .034), smoothstep(.62, .86, nz(vec2(u.x * .37 + n1 * .05, u.y * .045 + .71)).r) * smoothstep(.55, .8, nz(u * vec2(.083, .19) + .37).g) * .34 * lt * wa * step(.03, hi));
				vec2 S = vec2(2.4, row.w > .5 ? 2.6 : 1.6), f = fract(vec2(u.x / S.x + floor(u.y / S.y) * .5, u.y / S.y)), e2 = min(f, 1. - f) * S; float e = min(e2.x, e2.y); c *= 1. - (row.w > .5 ? .08 : .17) * (1. - smoothstep(.007, .012 + a2, e)) * dt * lt; rl += smoothstep(0., .020, e) * .006 * dt * lt + n3 * .0015;
				float d2 = clamp(1. - px * 30., 0., 1.) * lt; if (d2 > 0. && row.w < .5) { vec2 v = (fract(u / .11) - .5) * .11; float a = min(abs(e2.x - .055) < .055 ? length(vec2(e2.x - .055, v.y)) : 9., abs(e2.y - .055) < .055 ? length(vec2(v.x, e2.y - .055)) : 9.), b = smoothstep(.019, .009, a); rl += b * .006 * d2; c *= 1. + .10 * b * d2; }
			}
		} else { float st = fract(q * 3.4), sl = smoothstep(.0, .10, st) * smoothstep(1., .90, st), bt = step(.985, fract(z / 7.3 + floor(q * 3.4) * .37)); c *= mix(1., mix(.60, 1., sl) * (1. - .35 * bt), det * .8); c *= .76 + .46 * n; c = mix(c, vec3(.22, .21, .19), smoothstep(.55, .85, n2) * .14 * smoothstep(.01, .12, c.r + c.g)); rl = (sl * .014 - .008 * bt) * det + n2 * .006; c = mix(c, c * vec3(.50, .46, .42), strk(vec2(z, q)) * .5 * smoothstep(.2, 1., q)); }
		float wl = smoothstep(1.5, .15, w.y); if (m > 13.5 || m < 12.5) c *= 1. - .38 * wl; ro = mix(ro, .32, wl * .7);
	}
	// 炮门：远处没有几何的那几档、合着的门，画在船壳上
	if (m > .5 && m < 1.5 || m > 11.5 && m < 12.5 || m > 13.5) for (int k = 0; k < 6; k++) {
		vec4 R = pr[k]; if (R.z < .5) continue; float n0 = floor(R.z + .01), u = (vS.x - R.x) / R.y, i = floor(u + .5), aa = max(px, .02); if (i < 0. || i > n0 - 1.) continue; vec2 e = vec2(abs(u - i) * R.y, abs(vS.y - R.w)); float a;
		if (fract(R.z + .01) > .25) { a = 1. - smoothstep(.17 - aa * .5, .17 + aa * .5, length(e)); c = mix(c, vec3(.35, .27, .13), (1. - smoothstep(.22, .24 + aa, length(e))) * (1. - a) * .6 * clamp(1. - px * 9., 0., 1.)); }
		else { vec2 h = m < 1.5 ? vec2(.50, .44) : vec2(.44, .40); a = (1. - smoothstep(h.x - aa * .5, h.x + aa * .5, e.x)) * (1. - smoothstep(h.y - aa * .5, h.y + aa * .5, e.y)); float fr = (1. - smoothstep(h.x + .08, h.x + .10 + aa, e.x)) * (1. - smoothstep(h.y + .08, h.y + .10 + aa, e.y)); c = mix(c, c * .5, fr * (1. - a)); }
		c = mix(c, vec3(.006, .005, .005), a); ro = mix(ro, .95, a); ao = min(ao, 1. - .6 * a); rl *= 1. - a;
	}
	if (vK.z > .5) { float rb = row.w < -.5 ? .66 : smoothstep(.12, .16, abs(fract(vL.z / .85) - .5)); c = vC * .6 * (.45 + .7 * nz(vS * .21).r) * mix(1.4, .6, rb); ao = .3; ro = .9; em = wood ? .16 + .10 * smoothstep(-.4, .9, sin(vL.z * .9)) : .05; }
	// 烧过的：发黑、漆起泡露锈
	float bn = clamp(vK.y, 0., 1.); if (bn > 0.) { float n = nz(vL.zy * .045 + vL.x * .03).r * .6 + nz(vL.zy * vec2(.31, .07) + vL.x * .11).g * .4, k = bn * smoothstep(.68 - .60 * bn, 1.04 - .36 * bn, n); /* 熏得一块深一块浅，烟往上走，拉成竖道 */ c = mix(c, mix(vec3(.016, .014, .013), vec3(.10, .045, .022), smoothstep(.55, .8, nz(vL.zy * .7).g) * step(-.5, row.w)), k * .92); ro = mix(ro, .95, k); me *= 1. - k; em *= 1. - bn; }
#ifdef HURT
	bool snap = spl < 8. && (back || spl < .5); if (snap && back) { c = (m > 2.5 && m < 3.5 ? vec3(.42, .31, .18) : vec3(.05, .045, .04)) * (.6 + .7 * nz(vec2(vL.x * 3. + vL.z * 2., vL.y * .2)).r); ao = .5; ro = .95; me = 0.; em = 0.; }
	else if (back) { float rb = row.w < -.5 ? .66 : smoothstep(.12, .16, abs(fract(vL.z / .85) - .5)); c = mix(vec3(.085, .06, .045), vec3(.10, .068, .04), wood ? 1. : 0.) * (.45 + .7 * nz(vL.zy * .21).r) * mix(1.4, .6, rb); ao = .28; ro = .92; me = 0.; em = 0.; }
	if (!back && snap) c = mix((m > 2.5 && m < 3.5 ? vec3(.42, .31, .18) : vec3(.05, .045, .04)) * (.6 + .7 * nz(vec2(vL.x * 3. + vL.z * 2., vL.y * .2)).r), c, smoothstep(.05, .5, spl));
	if (hl.z + hl.y > .001) {
		bool wd = raw >= 0. && (wood || row.w < -.5);
		vec3 sp = mix(vec3(.05, .04, .035), vec3(.30, .27, .25), step(.62, nz(vL.zy * 2.3).r));
		if (wd) {
			float grain_y = nz(vec2(vL.z * .76, vL.y * 11. + vL.x * 3.)).r;
			sp = mix(vec3(.105, .046, .021), vec3(.49, .296, .127), clamp(raw * (.46 + grain_y), 0., 1.));
			rl -= .016 * hl.z * (.7 + .55 * grain_y);
			me *= 1. - hl.z;
		}
		c = mix(c, sp, hl.z);
		c = mix(c, vec3(.013, .010, .009), clamp(hl.y * .93, 0., .94));
		ro = mix(ro, .95, max(hl.z, hl.y));
		if (raw < 0.) {
			float dent = 1. - smoothstep(.0, .26, hl.w);
			rl += hl.z * (.095 * (1. - dent) - .16 * dent);
		} else if (!wd) rl += .05 * smoothstep(.0, .25, hl.w) * hl.z; else ao *= 1. - .28 * hl.z;
		em *= 1. - hl.y;
	}
#endif
	if (rl != 0. && D < 160.) N = normalize(mix(N, grain(N, VERTEX, rl), 1. - smoothstep(60., 160., D)));
	float sn = g_snow * smoothstep(.55, .85, (INV_VIEW_MATRIX * vec4(N, 0.)).y) * step(1.2, w.y); c = mix(c, vec3(.75, .78, .82), sn * .8); ro = mix(ro, .85, sn);
	float wt = max(g_wet, vI.z); c *= 1. - .30 * wt; ro = mix(ro, ro * .45, wt * .8);
	ALBEDO = c; ROUGHNESS = clamp(ro, .08, 1.); METALLIC = me; SPECULAR = .5; AO = ao; NORMAL = N; EMISSION = vec3(1., .62, .28) * em * vI.w * 1.6;
	SHADE
}
#endif
