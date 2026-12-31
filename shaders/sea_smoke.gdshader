shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
// 海上的烟、火、水柱：全部半透明的东西一趟画完，按远近排好，谁挡谁不会错。运动在这里按时间算，式子和 Smog.cs 的 Where 一致
// 每粒 16 个数：A 出生点+时刻；B 初速+寿命；C 起始大小、最终大小、转角、种类；D 浓度、随机数、被别的烟挡掉多少太阳、颜色
// 种类加 64 的按战场时间走（烟囱烟、大火的烟：船快它也快），不加的按画面时间走
// 0 火药白烟 3 木屑灰 4 灰烟 5 发射药黄褐烟 9 黑烟 6 水沫 17 水雾 7 火苗 12 火球 11 火星 13 余烬 14 碎屑 15 水柱 16 烟团里的一块（每帧由程序摆好位置）
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sea_spout.gdshaderinc"
uniform sampler2D sa : filter_linear_mipmap, repeat_disable;
uniform sampler2D sb : filter_linear_mipmap, repeat_disable;
uniform sampler2D sd : filter_linear_mipmap, repeat_disable;
uniform sampler2D dep : hint_depth_texture, filter_nearest, repeat_disable;
uniform float btime; uniform vec3 wind; uniform vec4 lp[8]; uniform vec4 lc[8]; uniform int ln;
varying vec2 vu; varying vec2 vl; varying flat vec4 vk; varying flat vec3 vp; varying flat vec3 vq; varying flat vec3 cs; varying flat vec3 ca; varying flat vec3 fe; varying flat vec3 fc; varying flat vec4 vs; varying float vy;

vec3 albedo(int k, float seed) {
	if (k == 0 || k == 16) return vec3(.84, .84, .86);
	if (k == 3) return vec3(.47, .43, .37);
	if (k == 4) return vec3(.27, .25, .23);
	if (k == 5) return vec3(.40, .345, .275);
	if (k == 6 || k == 17 || k == 15) return vec3(.86, .92, .95);
	if (k == 9 || k == 12) return vec3(.050, .046, .043);
	if (k == 14) return mix(vec3(.15, .115, .085), vec3(.40, .35, .28), seed);
	return vec3(.5);
}

void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), C = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]), D = INSTANCE_CUSTOM;
	int kd = int(C.w + .5); float now = g_time; if (kd >= 64) { kd -= 64; now = btime; } float t = max(now - A.w, 0.), k = t / B.w, seed = D.y; vec3 cam = CAMERA_POSITION_WORLD, p, vel = B.xyz;
	// 染料化在水里是带颜色的白水，不是颜料
	vec3 alb = albedo(kd, seed); if (D.w > 0.) { vec3 q = floor(mod(vec3(D.w / 65536., D.w / 256., D.w), 256.)) / 255.; alb = q * q; if (kd == 15 || kd == 17 || kd == 6) alb = mix(alb, vec3(.86, .92, .95), kd == 15 ? .14 : .40); }
	vec3 w, am = mix(g_hor.rgb, g_zen.rgb, .30); am = mix(am, vec3(dot(am, vec3(.3, .5, .2))), .45); vec2 q = VERTEX.xy; vl = q; vec3 V = normalize(cam - A.xyz); float s, a;
	if (kd == 15) {
		// 水柱：立在水面上、朝着镜头的一片。从高处往下看时顶端往镜头这边倒一点，不然只剩一条边
		float H = B.y, W = C.x; vec3 f = normalize(vec3(cam.x - A.x, 0., cam.z - A.z) + vec3(1e-4, 0., 0.)), rt = vec3(f.z, 0., -f.x), up = normalize(vec3(0., 1., 0.) - V * V.y * .55); vl = vec2(q.x * (W * 3.1 + H * .06), mix(-W * .25 - .4, H * 1.14, q.y * .5 + .5)); t /= C.z; float hy = max(vl.y, 0.) / H;
		p = A.xyz; w = p + rt * vl.x + up * vl.y + vec3(B.x, 0., B.z) * hy * min(t, 1.6) + wind * max(t - .6, 0.) * C.z * hy * .35; vp = vec3(dot(g_sun.xyz, rt), g_sun.y, dot(g_sun.xyz, f)); vq = vec3(H, W, t); s = W; a = D.x; vs = vec4(W, C.y, length(cam - p) * .0011, 0.);
	} else {
		bool sm = kd == 0 || kd == 3 || kd == 4 || kd == 5 || kd == 9 || kd == 17, big = sm || kd == 16; float dr = sm ? clamp(5. / C.y, .35, 1.6) : 1.6;
		if (kd == 16) p = A.xyz;
		else if (kd == 14 || kd == 6) p = A.xyz + B.xyz * t + vec3(0., -4.9 * t * t, 0.) + wind * (kd == 6 ? t * .25 : 0.);
		else if (kd == 11) { float e = (1. - exp(-t * .9)) / .9; p = A.xyz + B.xyz * e + vec3(0., -4.2 * t * t, 0.); vel = B.xyz * exp(-t * .9) + vec3(0., -8.4 * t, 0.); }
		else if (kd == 13) { p = A.xyz + B.xyz * (1. - exp(-t * .5)) / .5 + wind * t * .8; p += vec3(sin(t * 2.3 + seed * 50.), sin(t * 3.1 + seed * 90.) * .5, cos(t * 2.7 + seed * 70.)) * min(t, 2.) * .35; }
		else {
			p = A.xyz + B.xyz * (1. - exp(-t * dr)) / dr;
			if (sm) { // 跟着风走；热的一直往上走；小涡把整片烟搅得不齐
				p += wind * (t - (1. - exp(-t * .8)) / .8) * (.85 + .3 * seed); if (kd == 4 || kd == 9) p.y += clamp(B.y - 1., 0., 8.) * 9. * (1. - exp(-t / 14.)); if (kd == 17) p.y -= t * .55; float g = min(t * .10, 1.) * (.5 + .09 * C.y);
				p += g * vec3(sin(t * .41 + seed * 61.) + sin(p.z * .11 + t * .2), .45 * sin(t * .33 + seed * 37.) + .35 * sin(p.x * .09 + t * .23), cos(t * .37 + seed * 53.) + sin(p.x * .10 - t * .21));
			} else p += wind * t * .4;
		}
		s = kd == 16 || kd == 14 ? C.x : mix(C.x, C.y, 1. - exp(-k * 3.2)); if (sm) { s *= 1. + k * .55 + .22 * smoothstep(1.5, 9., s); p.y += (s - C.x) * .30; } if (big) p.y = max(p.y, s * .46); // 胀大的烟贴着水面摊开，不会有半截埋在水里
		float r = C.z + (kd == 16 ? btime : t) * (seed - .5) * (big ? .5 / (1. + s * .06) * .22 : .05); V = normalize(cam - p); vec3 rt = normalize(cross(vec3(0., 1., 0.), V)), up = cross(V, rt); float c = cos(r), sn = sin(r);
		if (kd == 14) { float w = r + t * (5. + 16. * seed); c = cos(w); sn = sin(w); q.x *= .09 + .13 * abs(sin(t * 7. + seed * 40.)) + .10 * fract(seed * 17.); s = max(s, length(cam - p) * .0011); }
		if (kd == 7) { c = 1.; sn = (seed - .5) * .5; s *= 1. - .45 * k; q *= vec2(.72, 1.35); } vec2 g = mat2(vec2(c, -sn), vec2(sn, c)) * q; float dist = length(cam - p);
		if (kd == 11) { vec3 ax = normalize(vel + vec3(0., 1e-3, 0.)), sd2 = normalize(cross(ax, V)); w = p + ax * q.y * (s + length(vel) * .012) + sd2 * q.x * (s * .5 + dist * .0006); }
		else if (kd == 6) { vec3 ax = normalize(B.xyz + vec3(0., -9.8 * t, 0.) + vec3(0., 1e-3, 0.)), sd2 = normalize(cross(ax, V)); w = p + ax * q.y * s * 1.7 + sd2 * q.x * s * .75; } // 水沫顺着飞的方向拉长
		else {
			if (kd == 13) s += dist * .0009; vec3 o = (rt * g.x + up * g.y) * s;
			if (sm) { vec3 ve = B.xyz * exp(-t * dr); float sp = length(ve); if (sp > 2.) { ve /= sp; o += ve * dot(o, ve) * min((sp - 2.) * .075 / s, 1.6); } } // 刚从炮口冲出来的烟是一道一道拉长的，慢下来才翻成团
			w = p + o;
		}
		a = kd == 16 ? D.x : D.x * smoothstep(0., .05, k + 1e-4) * pow(max(1. - k, 0.), kd == 12 ? .9 : 1.35); if (kd == 13) a = D.x * smoothstep(0., .1, k) * (1. - smoothstep(.6, 1., k)) * (.55 + .45 * sin(t * 17. + seed * 80.));
		if (kd != 11 && kd != 13) a *= smoothstep(s * .35, s * 1.4 + 1.5, dist); // 贴着镜头的淡掉，免得糊满屏幕
		vs = vec4(s, C.y, dist * .0011, 0.); float id = floor(seed * 15.99); vu = (vec2(mod(id, 4.), floor(id / 4.)) + vec2(VERTEX.x * .5 + .5, .5 - VERTEX.y * .5)) / 4.;
		vec3 L = vec3(dot(g_sun.xyz, rt), dot(g_sun.xyz, up), dot(g_sun.xyz, V)); L.xy = mat2(vec2(c, sn), vec2(-sn, c)) * L.xy; vp = max(L, 0.); vq = max(-L, 0.); vp *= vp; vq *= vq;
	}
	vk = vec4(a, float(kd), kd == 16 ? C.y : k, seed); float sh = 1. - D.z, hg = pow(max(dot(-V, g_sun.xyz), 0.), 5.) * .5; vy = w.y;
	cs = alb * g_suncol.rgb * g_cloud(p.xz) * mix(.10, 1., sh) * (.42 + hg); ca = alb * am * mix(.62, 1., sh); // 多次散射以后蓝味淡了
	float ni = mix(kd == 15 || kd == 6 || kd == 17 ? .28 : .70, 1., smoothstep(.02, .30, dot(am + g_suncol.rgb * .25, vec3(.33)))); cs *= ni; ca *= ni; // 夜里画面是提亮了看的，白水柱不压一压就像自己在发光
	vec3 lm = vec3(0.); for (int i = 0; i < ln; i++) { vec3 e = lp[i].xyz - p; float d2 = dot(e, e), qq = d2 / (lp[i].w * lp[i].w); if (qq < 1.) lm += lc[i].rgb * (1. - qq) * (1. - qq) / (1. + 22. * qq); } ca += alb * lm * (kd == 15 ? .35 : .8) / (1. + 1.6 * dot(g_suncol.rgb, vec3(.4))); // 白天太阳压着，火光只染得上近处的烟
	vec3 xc, xe; g_fog(w, cam, xc, xe); fc = xc; fe = xe; if (kd != 16 && (k >= 1. || now < A.w) || a < .003) w = vec3(0., -1e6, 0.);
	VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz;
}

float gap(vec2 uv, float z0, mat4 ip) { float z = textureLod(dep, uv, 0.).r; return z0 - (ip[2][2] * z + ip[3][2]) / (ip[2][3] * z + ip[3][3]); }

void fragment() {
	int kd = int(vk.y + .5); float k = vk.z, a;
	if (kd == 15) {
		float e, n; a = spout_a(vl, vq.x, vq.y, vq.z, vk.w, vs.z, e, n) * vk.x; if (a < .004) discard; a *= clamp(gap(SCREEN_UV, VERTEX.z, INV_PROJECTION_MATRIX) / clamp(vq.y * .3, .3, 2.) + .15, 0., 1.);
		// 侧面受光的一边亮，背光时边上透光；里头的水厚，稍暗；炸药把底下和中间染黑
		float nx = clamp(e, -1., 1.), nz = sqrt(1. - nx * nx), lit = .5 + .5 * (vp.x * nx * .8 + vp.z * nz * .8 + vp.y * .35), thru = pow(max(-vp.z, 0.), 2.) * (1. - a * .6) * .7, u = clamp(vl.y / vq.x, 0., 1.), dk = vs.y * (1. - u * .55) * smoothstep(1.15, .2, abs(e) + (n - .5) * .8) * (1. - .45 * smoothstep(.8, 2.2, vq.z));
		vec3 c = cs * (lit * 1.9 + thru) * (.62 + .72 * n) + ca * (.62 + .55 * n); c *= mix(vec3(1.), vec3(.20, .18, .165), dk); c = c * fe + fc; ALBEDO = c * a; ALPHA = a;
	} else if (kd == 11 || kd == 13) {
		float r = kd == 11 ? (1. - abs(vl.x)) * (1. - vl.y * vl.y) : clamp(1. - dot(vl, vl), 0., 1.); a = r * vk.x; vec3 e = mix(vec3(9., 2.2, .35), vec3(14., 8., 3.), clamp(1.2 - k * 1.8, 0., 1.)); if (a < .01) discard; ALBEDO = e * a * (1. - .75 * k) * fe; ALPHA = 0.;
	} else if (kd == 14) { // 木片、铁片：一条打着转的硬片
		float z = texture(g_noise, vec2(vl.x * .19 + vk.w * 9., vk.w * 5.)).g - .5; a = min(vk.x * 3., 1.) * smoothstep(1., .82, abs(vl.x) + max(abs(vl.y + z * .9) - .62, 0.) * 2.2); if (a < .05) discard; vec3 c = (cs * (.42 + .30 * sin(g_time * (9. + 14. * vk.w) + vk.w * 30.)) + ca * .8) * fe + fc; ALBEDO = c * a; ALPHA = a;
	} else {
		// 贴图只有 16 种云团，放大了是一个个圆疙瘩：用两层噪声扭一扭、再从边上啃，烟才有絮。大团再加一层更细的
		bool hot = kd == 7 || kd == 12, sm = !hot && kd != 6 && kd != 14; vec2 q = hot ? vl * vec2(.23, .16) + vec2(vk.w * 7.3, g_time * (kd == 7 ? .55 : .12) + vk.w * 3.1) : vl * .17 + vec2(vk.w * 7.3, vk.w * 3.1) + vec2(g_time * .011, -g_time * .017) / (1. + vs.x * .05);
		vec4 n1 = texture(g_noise, q); vec2 cell = floor(vu * 4.), wv = clamp(vu * 4. - cell + (n1.rg - .5) * (hot ? .10 : .26) * (1. - vl * vl), .01, .99), uv = (cell + wv) * .25; float n = n1.g * .62 + texture(g_noise, q * 3.7 + n1.gr * .15).r * .38, raw = texture(sd, uv).r; if (vs.x > 9.) n = mix(n, texture(g_noise, q * 11.3 + n1.rb * .12).g, .30);
		float lo = kd == 16 ? k + (n - .5) * .85 : k * .25 + (n - .5) * (kd == 7 ? .62 : kd == 12 ? .55 : kd == 6 ? 1.3 : .85) * smoothstep(0., .15, k + .05), rl = length(vl); if (sm) { float bg = smoothstep(1.5, 9., vs.x) * (kd == 16 ? 1. : .6), rim = smoothstep(.10, .92, rl); raw *= 1. - .66 * rim * bg; lo += (.25 + .75 * rim) * bg * (.50 - n) * 2.1; } // 贴图上云团的边只有几个像素宽，放大以后像剪出来的：往外慢慢薄下去，再让细噪声啃成一缕一缕
		a = smoothstep(lo, kd == 6 ? lo + .45 : 1., raw) * vk.x * (1. - smoothstep(.70, 1., rl)); if (sm) a = min(a * (1. + .35 * smoothstep(1.5, 9., vs.x) * (1. - rl)), .985);
		if (kd == 6) { float d = texture(g_noise, vl * vec2(1.1, .55) * max(vs.x, .3) + vk.w * 9.).g; float cl = max(1. - rl * rl, 0.), th = .70 - .34 * cl * (1. - .6 * k); a = vk.x * cl * mix(cl * (.25 + .9 * smoothstep(.35, .75, n)), smoothstep(th, th + .10, d * .75 + n * .25) * 1.2, smoothstep(.05, .015, vs.z)); } else if (kd == 17) a *= raw * (.45 + .55 * n); // 水沫近看是一粒粒的，远看是一片丝；水雾边上要软
		if (a < .004) discard; float soft = sm ? clamp(vs.x * .5, .12, 7.) : .1; a *= clamp(gap(SCREEN_UV, VERTEX.z, INV_PROJECTION_MATRIX) / soft, 0., 1.); if (sm) a *= smoothstep(-.6, .25 + vs.x * .12, vy); if (a < .004) discard;
		vec3 c;
		if (kd == 7) { // 火苗：里头亮黄，往外橙红，烧到头发暗
			float h = clamp(a * 1.5 - k * .55, 0., 1.), o = smoothstep(.30, .85, k) * (1. - h); vec3 f = mix(mix(vec3(.62, .09, .012), vec3(1., .27, .03), smoothstep(0., .40, h)), vec3(1., .62, .18), smoothstep(.4, 1., h));
			ALBEDO = (mix(f * (1.3 + 3.4 * h), vec3(.10, .075, .06), o) * fe + fc * .5) * a; ALPHA = a * mix(.62, .88, o);
		} else {
			vec3 X = texture(sa, uv).rgb, Y = texture(sb, uv).rgb; float s = (dot(vp, X) + dot(vq, Y)) * (.72 + .56 * n); c = cs * s + ca * (.45 + .5 * mix(Y.y, X.y, .6));
			if (kd == 12) { // 火球：先白热，边滚边冷成裹着红光的黑烟
				float h = clamp((1.15 - k * 2.1) + (raw - .6) * .8 + (n - .5) * 1.1, 0., 1.); vec3 f = mix(mix(vec3(.45, .05, .01), vec3(1., .24, .03), smoothstep(.12, .55, h)), vec3(1., .68, .26), smoothstep(.55, 1., h)); c = c * (1. - h) + f * h * (.5 + 5.2 * h);
			} else if (kd == 6 || kd == 17) c += g_suncol.rgb * .08;
			c = c * fe + fc; ALBEDO = c * a; ALPHA = a;
		}
	}
}
