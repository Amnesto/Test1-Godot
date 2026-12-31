shader_type spatial;
// 海面。大浪和模拟同一条式子（sea_wave），短浪、细纹来自每帧算的三层水波（Fft.cs），尾迹、白沫、船壳占的水面来自 sea_foam。
// 看不清的细浪都折成粗糙度：远处反光自然糊开，不闪、不露方格。在不透明的东西之后画，读得到水下的船壳、海底和要映的船
render_mode blend_mix, depth_draw_always, cull_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sky.gdshaderinc"
#include "res://shaders/sea_wave.gdshaderinc"
#include "res://shaders/sea_foam.gdshaderinc"
#include "res://shaders/sea_deep.gdshaderinc"
uniform sampler2DArray fs : filter_linear_mipmap_anisotropic, repeat_enable;  // 坡度 x z、平方和、白沫
uniform sampler2DArray fd : filter_linear_mipmap, repeat_enable;              // 位移
uniform sampler2D foam : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D bed : filter_linear, repeat_disable;                        // 海底高（米，陆地是正的），模拟的粗格子：浪在浅处矮多少按它算
uniform sampler2D fine : filter_linear, repeat_disable; uniform vec4 finew;   // 画用的细格子：水的颜色、拍岸浪
uniform sampler2D scr : hint_screen_texture, repeat_disable, filter_linear_mipmap; uniform sampler2D dpt : hint_depth_texture, repeat_disable, filter_nearest;
uniform vec4 fz;            // 三层的边长（米）；w 画第 1 层起伏的成数
uniform vec4 bedw;          // 海底图：左边、边长、格数+1、有没有陆地
uniform vec4 ring;          // w 画质
uniform vec4 rr[170];       // 每一圈多远
uniform vec4 sect[64];      // 镜头四周 128 个方向，每个方向上要映的东西最近、最远多少米
uniform vec4 sup[32];         // 同样 128 个方向，那里的东西最高多少米：反射的光线高过它就不用再找
uniform vec4 crest;         // 白浪：平均坡度差、门槛、宽度、浪高的一半
uniform vec4 lag[48];       // 每道浪四行：这一处过去 0、.7、1.5、2.5、3.7、5.2、7、9.5 秒的相位差的 cos、sin，乘好了权重
uniform float cov;          // 白浪平均盖住几成
uniform vec4 wom[2];        // 这几层、阵风的漂移（米，已经折回）：阵风 xz；条纹 xz
uniform vec4 wdir;          // 风吹去的方向 x z；风速；雨
uniform vec3 deep; uniform vec3 shoal; uniform float clar = 9.;               // 深水、浅水的颜色，清不清（米）
uniform vec4 near[16];      // 近旁的船：x z（相对 mid）、半径：船边三十米内只留模拟算的浪，免得水面和船对不上
uniform float veil = 0.;     // 太阳前面的云多厚：0 露着，1 全遮。隔着云没有一粒一粒的闪光，只剩一片淡淡的亮
uniform vec3 uw;            // 水下：镜头在不在水里（y）、折射窗亮度（z）
varying vec2 vQ; varying vec3 vP; varying float vK; varying vec3 lb; varying float lg; varying float cs; varying float sg; varying vec3 lf;
varying vec4 vL0; varying vec4 vL1; varying float vLs; // 这一处过去几秒里浪有多陡，按顶点算：浪比网格大得多，不用每个像素算一遍

const mat2 R0 = mat2(vec2(.9171, -.3986), vec2(.3986, .9171)); const mat2 R1 = mat2(vec2(.3342, -.9425), vec2(.9425, .3342)); const mat2 R2 = mat2(vec2(-.6437, -.7653), vec2(.7653, -.6437)); // 和 Fft.cs 的 Turn 一致
float hbed(vec2 w) { return bedw.w < .5 ? -80. : textureLod(bed, ((w - bedw.x) / bedw.y * (bedw.z - 1.) + .5) / bedw.z, 0.).r; }
float hfine(vec2 w) { return bedw.w < .5 ? -80. : textureLod(fine, ((w - finew.x) / finew.y * (finew.z - 1.) + .5) / finew.z, 0.).r; }

varying vec4 vS; varying vec3 vE; // 大浪的坡度里网格画得准的那部分：前四个是横移和坡的几个和，vE.x 第五个，y 坡度平方和，z 这里的格子多大（米）

// 远处把浪峰弯一弯、一群一群地时大时小：十二道正弦从高处看是一条条直楞子，真的海不是。只改远处的明暗，不改水面的高
vec4 bend(inout vec2 q, float fk) { if (fk <= 0.) return vec4(1.); vec2 w = q + mid; vec4 m1 = textureLod(g_noise, w / 1900., 3.), m2 = textureLod(g_noise, vec2(w.x * .6 - w.y * .8, w.x * .8 + w.y * .6) / 730., 3.4); q += ((m1.rg - .5) * 90. + (m2.rg - .5) * 20.) * fk; return mix(vec4(1.), clamp(.15 + 1.7 * vec4(m1.b, m2.b, m1.a, m2.a), .2, 1.9), fk); }
// 一道浪比十来个格子长，按顶点算坡度就够准，不用每个点重算十二道正弦
float meshy(float len, float cm) { return smoothstep(9., 16., len / cm); }

void vertex() {
	int ri = int(UV.x + .5); float r = rr[ri >> 2][ri & 3], cell = max(rr[(ri + 1) >> 2][(ri + 1) & 3] - r, r * .006); vec2 q = (MODEL_MATRIX * vec4(VERTEX.x, 0., VERTEX.z, 0.)).xz * r; vec3 n; vec2 w = q + mid;
	float k = smoothstep(0., 6., -hbed(w)); vec3 o = sea_wave(q, cell, n) * k; vQ = q; vK = k;
	// 比大浪短的起伏。船边收掉
	float far = 1.; for (int i = 0; i < 16; i++) { if (near[i].z <= 0.) break; far = min(far, smoothstep(near[i].z + 32., near[i].z + 75., distance(q, near[i].xy))); }
	float lod = max(log2(cell / fz.y * 512.) + .5, 0.), a = fz.w * far * k * smoothstep(6., 3., lod); if (a > 0.) { vec3 d = textureLod(fd, vec3(R1 * w / fz.y, 1.), lod).xyz; o += vec3(d.xz * R1, d.y).xzy * a; }
	vec4 wk, wf; wake_at(q, wk, wf); o.y += wk.z * smoothstep(3., .5, cell / 6.);
	vL0 = vec4(0.); vL1 = vec4(0.); vLs = 0.; if (crest.y < 6.) for (int i = 0; i < NW; i++) { float g = smoothstep(1.6, 3.2, wa[i].w / max(cell, r * .013)); if (g <= 0.) continue; float t = dot(wa[i].yz, q) - wp[i], s = sin(t) * g, c = cos(t) * g; int j = i * 4; vLs += .5 * lag[j].x * lag[j].x * g * g; vL0 += s * lag[j] + c * lag[j + 1]; vL1 += s * lag[j + 2] + c * lag[j + 3]; }
	vP = vec3(q.x + mid.x, 0., q.y + mid.y) + o; { float cm = max(cell, r * .0123); vec2 u = q; vec4 g4 = bend(u, smoothstep(250., 900., distance(vP, CAMERA_POSITION_WORLD))); vS = vec4(0.); vE = vec3(0., 0., cm); for (int i = 0; i < NW; i++) { float g = meshy(wa[i].w, cm); if (g <= 0.) continue; vec2 d = wd[i].xy; float ak = wa[i].x * wd[i].z * k * g4[i & 3], t = dot(wa[i].yz, u) - wp[i], s = sin(t) * ak * g, c = cos(t) * ak * g; vS += vec4(-ws * s * d.x * d.x, -ws * s * d.x * d.y, -ws * s * d.y * d.y, c * d.x); vE.x += c * d.y; vE.y += ak * ak * .5 * g; } }
	VERTEX = (VIEW_MATRIX * vec4(vP, 1.)).xyz; vec4 c = PROJECTION_MATRIX * vec4(VERTEX, 1.); c.z = max(c.z, c.w * 1e-7); POSITION = c;
}

// 大浪的坡度：长的那几道顶点算好了（vS），剩下的在这里算。每道浪按一个像素在它走的方向上盖住几弧度来收，收掉的记进粗糙度
vec2 swell(vec2 q, vec2 dx, vec2 dy, float k, float low, float fk, out float lost) {
	vec4 S = vS * low; float sz = vE.x * low, cm = vE.z; lost = vE.y * (1. - low * low); vec4 g4 = bend(q, fk); for (int i = 0; i < NW; i++) {
		float u = 1. - meshy(wa[i].w, cm); if (u <= 0.) continue; vec2 K = wa[i].yz, d = wd[i].xy; float f = abs(dot(K, dx)) + abs(dot(K, dy)), g = smoothstep(2.4, .8, f) * low, ak = wa[i].x * wd[i].z * k * g4[i & 3]; lost += ak * ak * .5 * (1. - g * g) * u; if (g <= 0.) continue;
		float t = dot(K, q) - wp[i], s = sin(t), c = cos(t); s *= ak * g * u; c *= ak * g * u; S += vec4(-ws * s * d.x * d.x, -ws * s * d.x * d.y, -ws * s * d.y * d.y, c * d.x); sz += c * d.y;
	}
	vec3 a = vec3(1. + S.x, S.w, S.y), b = vec3(S.y, sz, 1. + S.z), n = cross(b, a); return n.xz / max(n.y, .15);
}

// 屏幕里的倒影：从水面沿反射方向往前找第一个挡着的东西
vec4 mirror(vec3 o, vec3 ray, mat4 P, mat4 I, mat4 W, float t0, float t1, float jit, float smear) {
	float lr = log(t1 / t0); int n = clamp(int(lr * (ring.w > 2.5 ? 4. : 2.6) + 2.5), 3, ring.w > 2.5 ? 14 : ring.w > 1.5 ? 9 : 7); float gr = exp(lr / float(n)), len = t0 * pow(gr, jit), lp = t0 * .5;
	for (int i = 0; i <= n; i++) {
		vec4 c = P * vec4(o + ray * len, 1.); if (c.w <= .05) break; vec2 u = c.xy / c.w * .5 + .5; if (u.x < 0. || u.x > 1. || u.y < 0. || u.y > 1.) break;
		float z = textureLod(dpt, u, 0.).r; if (z > 0.) {
			vec4 e = I * vec4(u * 2. - 1., z, 1.); float dz = e.z / e.w - (o + ray * len).z; if (dz > 0. && dz < (len - lp) * 1.6 + len * .06 + 2.) {
				float a = lp, b = len; vec3 h3 = e.xyz / e.w; for (int j = 0; j < 4; j++) { float m = (a + b) * .5; vec4 q = P * vec4(o + ray * m, 1.); vec2 x = q.xy / q.w * .5 + .5; vec4 h = I * vec4(x * 2. - 1., textureLod(dpt, x, 0.).r, 1.); if (h.z / h.w > (o + ray * m).z) { b = m; u = x; h3 = h.xyz / h.w; } else a = m; }
				float off = h3.z - (o + ray * b).z, ok = smoothstep(1.2 + b * .10, .4 + b * .04, off) ; if (ok > 0.) { vec3 hw = (W * vec4(h3, 1.)).xyz, nn; ok *= smoothstep(-.5, .3, hw.y - sea_wave(hw.xz - mid, 8., nn).y); } if (ok <= 0.) { lp = len; len *= gr; continue; } // 只是从它背后穿过去，或者打到的是船壳在水里的那截：不算映到
				vec2 bd = smoothstep(vec2(0.), vec2(.06), min(u, 1. - u)); vec4 m = vec4(0.); float sm = smear * len / max(-h3.z, 1.) * P[1][1] * .5, lo = clamp(log2(1. + len * .04), 0., 3.); for (int j = 0; j < 4; j++) { vec2 x = u + vec2(0., (float(j) - 1.5) * sm); vec4 h = I * vec4(x * 2. - 1., textureLod(dpt, x, 0.).r, 1.); m += vec4(min(textureLod(scr, x, lo).rgb, vec3(3.)), 1.) * step(h3.z * 1.25 - 8., h.z / h.w); } return m * (.25 * bd.x * bd.y * ok * smoothstep(3200., 2300., -h3.z)); // 水不平，影子上下拖开，边是虚的；三公里多以外的岸不再找，之前先淡掉，不留一条直边
			}
		}
		lp = len; len *= gr;
	}
	return vec4(0.);
}
// 云影：陆战那条式子的花纹两公里多就重一遍，从高处看是一格一格的。远处把它弯一弯，再让另一张大得多的图把一部分抹掉
float cloud(vec2 w, float D) { float k = smoothstep(1500., 5000., D); if (k <= 0.) return g_cloud(w); vec4 m = textureLod(g_noise, vec2(w.x * .8 - w.y * .6, w.x * .6 + w.y * .8) / 31000. + g_time * .0002, 4.); return mix(g_cloud(w + (m.rg - .5) * 7000. * k), 1., k * smoothstep(.44, .58, m.b)); }
float nzz(vec2 u, float g) { return textureLod(g_noise, u, max(log2(g * 256.), 0.)).g; }
// 贴着水面看时一个像素盖住长长一条：贴图最多沿长边取 k 次，再长就把短边放粗，糊掉的那部分另外算进粗糙度
void lim(vec2 dx, vec2 dy, float k, out vec2 ex, out vec2 ey) { float a = length(dx), b = length(dy), m = max(a, b) / k; ex = a < m ? dx * (m / max(a, 1e-6)) : dx; ey = b < m ? dy * (m / max(b, 1e-6)) : dy; }
// 导数从外面给：有的调用在分支里，隔壁像素没走这一支时现算的导数是坏数，会闪白点
float foamy(vec2 w, float s, float ph, vec4 d, float c, float soft, out float hi) { vec2 ex, ey; lim(d.xy, d.zw, 4., ex, ey); vec4 t = textureGrad(foam, w / s + ph, ex / s, ey / s); hi = t.a; float f = min(length(vec2(length(d.xy), length(d.zw))) / s * 14., .4) + soft; float e = clamp((t.r + (t.g - .5) * .12 - 1. + c + f * .5) / (f * 2.6), 0., 1.); return e * (2. - e) * smoothstep(0., .06, c); }
// 一层短浪的坡度。一块花纹在屏幕上缩到百来个像素时，看得出一格一格在重复：换成大两倍多的同一张（只偏一点点，浪还是顺着风走），越换越淡，淡掉的进粗糙度
vec4 ripple1(vec2 w, vec2 ex, vec2 ey, mat2 R, float s, float l, float i) { float a = .23 * i, c = cos(a), n = sin(a); mat2 rt = mat2(vec2(c, n), vec2(-n, c)), Q = rt * R; s *= pow(2.37, i); vec4 t = textureGrad(fs, vec3(Q * w / s + i * .31, l), Q * ex / s, Q * ey / s); t.xy = t.xy * rt; return t; }
vec4 ripple(vec2 w, vec2 ex, vec2 ey, float ls, mat2 R, float s, float l) {
	float q = ls / s, keep = smoothstep(.34, .10, q); if (keep <= 0.) return vec4(0., 0., textureLod(fs, vec3(.5, .5, l), 9.).zw);
	float n = max(log2(q / .0085) * .803, 0.), i = floor(n), g = smoothstep(.38, .62, n - i); vec4 t = vec4(0.); if (g < 1.) t = ripple1(w, ex, ey, R, s, l, i) * (1. - g); if (g > 0.) t += ripple1(w, ex, ey, R, s, l, i + 1.) * g; t.xy *= keep * pow(.58, n); return t;
}
// 两张转开了的沫叠在一起，看不出一格一格地重复；离远了换成更大的花纹
// 白浪的沫：两层都顺着风，一层是镜像的，看不出重复
float foamw(vec2 w, float s, vec4 d, float c, float soft, float ls, out float hi) { const vec2 fl = vec2(-1., 1.); float g = smoothstep(.006, .026, ls / s), a = 0., b = 0., h; hi = .5; if (g < 1.) a = max(foamy(w, s, 0., d, c * .7, soft, hi), foamy(w * fl, s * 1.73, .37, d * fl.xyxy, c * .7, soft, h)); if (g > 0.) b = max(foamy(w, s * 2.6, .2, d, c * .7, soft + .02, h), foamy(w * fl, s * 4.3, .61, d * fl.xyxy, c * .7, soft + .02, h)); return mix(a, b, g); }
float foam2(vec2 w, float s, float ph, vec4 d, float c, float soft, float ls, out float hi) { const mat2 rt = mat2(vec2(.62, .785), vec2(-.785, .62)); vec4 e = vec4(rt * d.xy, rt * d.zw); vec2 r = rt * w; float g = smoothstep(.006, .026, ls / s), a = 0., b = 0., h; hi = .5; if (g < 1.) a = max(foamy(w, s, ph, d, c * .66, soft, hi), foamy(r, s * 1.61, ph + .37, e, c * .66, soft, h)); if (g > 0.) b = max(foamy(w, s * 2.3, ph + .2, d, c * .66, soft + .03, h), foamy(r, s * 3.7, ph, e, c * .66, soft + .03, h)); return mix(a, b, g); }

void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD, v = cam - vP; float D = length(v); v /= D; vec2 w = vP.xz, dx = dFdx(vQ), dy = dFdy(vQ); float lp = max(length(dx), length(dy)), ls = min(length(dx), length(dy)), k = vK;
	vec4 wk, wf; wake_at(vQ, wk, wf); bool hole = wf.w < -.10;                                                    // 船舱里没有水：最后才扔掉，早扔了旁边像素的导数会出坏数
	vec2 gu = (w - wom[0].xy); float gust = textureLod(g_noise, gu / 2300., 0.).r * .55 + textureLod(g_noise, gu / 610. + .37, max(log2(lp / 610. * 256.), 0.)).g * .45; gust = clamp(.42 + 1.18 * gust, .45, 1.35); float calm = 1. - .82 * clamp(wk.w, 0., 1.);
	// 坡度：大浪 + 三层
	float lost; vec4 f0, f1; bool brk = crest.y < 6. && ls < 40.; vec2 ex, ey; lim(dx, dy, 5., ex, ey); vec4 n1 = vec4(0.), n2 = vec4(0.); if (brk) { float lq = log2(max(sqrt(lp * ls) * 1024., 1e-3)); n1 = textureLod(foam, w / 71., max(lq - 6.15, 0.)); n2 = textureLod(foam, w / 21. + .41, max(lq - 4.4, 0.)); } float late = (n1.b * .7 + n2.a * .6) * .75; vec2 s = swell(vQ, dx, dy, k, mix(.25, 1., smoothstep(.015, .10, v.y)), smoothstep(250., 900., D), lost); vec4 a0 = textureGrad(fs, vec3(R0 * w / fz.x, 0.), R0 * ex / fz.x, R0 * ey / fz.x), a1 = ripple(w, ex, ey, ls, R1, fz.y, 1.), a2 = ripple(w, ex, ey, ls, R2, fz.z, 2.);
	// 白浪：浪尖太陡的地方破掉，沫留在原处慢慢散。浪是算得出的，往回看几秒就知道这一处什么时候破过
	float vF = 0.; if (brk) { float nz = n1.a * .5 + n2.r * .5 - .5, up = min(crest.x / sqrt(max(vLs, 1e-9)), 2.6); f0 = mix(vL0, vec4(vL0.yzw, vL1.x), late) * up; f1 = mix(vL1, vec4(vL1.yzw, vL1.w * .8), late) * up; vec4 h0 = vec4(crest.y) + crest.z * (.35 - .55 * gust - nz * 1.7 + .25 * smoothstep(.35, 2.5, ls)), t0 = smoothstep(h0, h0 + crest.z, f0) * vec4(.93, .80, .66, .53), t1 = smoothstep(h0, h0 + crest.z * 1.15, f1) * vec4(.45, .34, .24, .15); t0.xy = max(t0.xy, t0.zw); t1.xy = max(t1.xy, t1.zw); vF = max(max(t0.x, t0.y), max(t1.x, t1.y)) * k; }
	float g1 = gust * calm * mix(.35, 1., k), g2 = gust * gust * calm * mix(.5, 1., k); s -= (a0.xy * R0) * mix(.5, 1., calm) * k + (a1.xy * R1) * g1; vec2 sb = s - wk.xy; float rf2 = max(a2.z, 0.) * g2 * g2; s -= (a2.xy * R2) * g2; // sb 不带细纹的坡：倒影照它找，细纹只把影子拖虚，不然一个点一个样，全是麻点
	float var = lost + max(a0.z - dot(a0.xy, a0.xy), 0.) * k + max(a1.z - dot(a1.xy, a1.xy), 0.) * g1 * g1 + max(a2.z - dot(a2.xy, a2.xy), 0.) * g2 * g2 + .0011 + .00012 * wdir.z * g2;
	s -= wk.xy * mix(1., 1.7, smoothstep(250., 1200., D)); if (wdir.w > .02) { // 雨点打出的圈
		var += .010 * wdir.w; if (D < 60.) for (int i = 0; i < 3; i++) { vec2 u = w * 3.6 + float(i) * vec2(3.7, 9.1), c = floor(u), f = fract(u) - .5; float r = fract(sin(dot(c, vec2(127.1, 311.7))) * 43758.5453), a = fract(g_time * 1.2 + r * 7.), d = length(f - (fract(r * vec2(17.3, 41.7)) - .5) * .4); s += f / max(d, .01) * sin(clamp((d - a * .45) * 50., -3.14, 3.14)) * (1. - a) * .34 * wdir.w * (1. - smoothstep(22., 60., D)); } }
	vec3 N = normalize(vec3(s.x, 1., s.y));
	if (!FRONT_FACING || uw.y > .5) { // 从水里往上看：头顶一圈天，圈外映着水底的暗
		vec3 M = -N; float c = dot(M, v); if (c < .02) { M = normalize(M + v * (.02 - c)); c = .02; } float k2 = 1. - 1.7769 * (1. - c * c); vec3 uwc = deep_in(-v), rf = reflect(-v, -M), col = deep_in(rf) * .92;
		if (k2 > 0.) { vec3 T = normalize(-v * 1.333 + M * (1.333 * c - sqrt(k2))); float f = pow(1. - sqrt(k2), 5.) * .98 + .02, cl; T.y = max(T.y, .02); vec3 sk = sky_col(T, 2.5, cl) + g_suncol.rgb * (pow(max(dot(T, g_sun.xyz), 0.), 180.) * 8. + pow(max(dot(T, g_sun.xyz), 0.), 14.) * .6); col = mix(sk * uw.z * vec3(.70, .95, 1.), col, f); }
		float fo = clamp(vF * .5 + wf.x + wf.y * .6 + a1.w * .3, 0., 1.), hi; fo = foamy(w, 9., 0., vec4(dx, dy), fo, .12, hi); col = mix(col, uwc * 1.5 + vec3(.02), fo * .7); vec3 t = deep_t(D); EMISSION = col * t + uwc * (1. - t); ALBEDO = vec3(0.); lb = vec3(0.); lf = vec3(0.); lg = 0.; sg = .1; cs = 1.; NORMAL = vec3(0., 0., 1.); ROUGHNESS = 1.; SPECULAR = 0.;
	} else {
	float nv = dot(N, v); if (nv < .04) { N = normalize(N + v * (.04 - nv) * 1.02); nv = max(dot(N, v), .04); }
	float sig = sqrt(var * .5), F = .02 + .98 * pow(1. - nv, 5. * exp(-2.69 * sig)) / (1. + 22.7 * pow(sig, 1.5));                         // 粗糙海面的平均反射率（Bruneton 2010）
	// 贴着水面看时，看得见的都是朝着镜头斜的那些小面：映的是高一点的天
	float lowv = pow(1. - max(v.y, 0.), 6.); vec3 M = normalize(N + vec3(v.x, 0., v.z) * sig * .62 * lowv), R = reflect(-v, M); float dn = smoothstep(.02, -.25, R.y); R.y = abs(R.y) + .012 + sig * .20 * lowv; R = normalize(R); float cl, lod = clamp(log2(max(sig * 1.5, .004) * 652.), 1., 7.5);
	vec3 am = g_amb(vec3(0., 1., 0.)), sk = sky_col(R, lod, cl); cs = cloud(w, D); float dep = -hfine(w), sh = bedw.w < .5 ? 0. : exp(-max(dep, 0.) / (clar * .9)); vec3 body = mix(deep, shoal, sh);
	sk = mix(sk, sk * .45 + body * am * .8, dn * .8);
	vec4 mr = vec4(0.); float ma = 0.; if (ring.w > .5 && D < 3200. && F > .03) {
		float rP = length(vQ); int si = int(fract(atan(vQ.x, vQ.y) / 6.2831853) * 128.) & 127; vec4 s4 = sect[si >> 1]; vec2 sc = (si & 1) == 0 ? s4.xy : s4.zw; if (sc.y > rP) { vec3 G = normalize(vec3(sb.x, 1., sb.y) * vec3(.45 * smoothstep(1800., 60., D) + .12, 1., .45 * smoothstep(1800., 60., D) + .12)), ry = reflect(-v, G); ry.y = max(ry.y, .004); float hr = max(length(ry.xz), .05), t0 = max((sc.x - rP - 6.) / hr, .3 + D * .006), t1 = min(max((sc.y - rP + 8.) / hr, t0 * 1.5), (sup[si >> 2][si & 3] - vP.y) / ry.y);
			if (t1 > t0 * 1.02) { ivec2 qd = ivec2(FRAGCOORD.xy) & ivec2(1); mr = mirror(VERTEX, (VIEW_MATRIX * vec4(ry, 0.)).xyz, PROJECTION_MATRIX, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, t0, t1, (float(qd.x ^ qd.y) * 2. + float(qd.y)) * .25, .012 + sqrt(var + rf2) * .28); ma = smoothstep(3200., 2000., D) * mix(1., .72, smoothstep(.05, .3, sig)); } } }
		{ vec2 hq = .5 - vec2(ivec2(FRAGCOORD.xy) & ivec2(1)); mr += dFdxFine(mr) * hq.x; mr += dFdyFine(mr) * hq.y; mr = clamp(mr, vec4(0.), vec4(3., 3., 3., 1.)); sk = sk * (1. - mr.a * ma) + mr.rgb * ma; } // 四个点各错开四分之一步，取平均：等于多找了四倍的步数，也没有麻点
	// 浪尖透光：太阳在浪背后时，薄的那一层发绿
	float top = clamp((vP.y / max(crest.w, .35) - .25) * .8, 0., 1.6) * k, back = pow(max(dot(-v, normalize(g_sun.xyz + vec3(0., .001, 0.))) * .5 + .5, 0.), 3.), cr = top * (.25 + clamp(length(s) * 1.6, 0., .9)) * (1. - smoothstep(900., 5000., D)); vec3 tr = vec3(.008, .062, .056) * mix(1., .55, smoothstep(.03, .0, deep.b)) * cr;
	// 气泡水：螺旋桨、破浪搅进去的气，水发青发亮
	float aer = clamp(wf.y * .9 + vF * .10 + wf.x * .3, 0., 1.); body = mix(body, vec3(.060, .175, .170), aer * .55);
	// 水下看得见的：船壳、海底
	vec3 T = vec3(0.), be = vec3(0.); { vec2 of = (VIEW_MATRIX * vec4(N.x, 0., N.z, 0.)).xy * .035 * clamp(12. / D, 0., 1.); float vz = -VERTEX.z, z = textureLod(dpt, SCREEN_UV + of, 0.).r; vec4 e = INV_PROJECTION_MATRIX * vec4((SCREEN_UV + of) * 2. - 1., z, 1.); float ez = -e.z / e.w; vec2 su = SCREEN_UV + of; if (z > 0. && ez < vz) { su = SCREEN_UV; z = textureLod(dpt, su, 0.).r; e = INV_PROJECTION_MATRIX * vec4(su * 2. - 1., z, 1.); ez = -e.z / e.w; }
		if (z > 0.) { float path = max(ez - vz, 0.) * D / max(vz, .01), dv = path * max(v.y, .06); vec3 ex = vec3(1.9, .92, .80) * 2.1 / clar; T = exp(-ex * (path * .75 + dv * .9)); if (T.g > .004) be = textureLod(scr, su, 0.).rgb * T; else T = vec3(0.); } }
	// 白沫
	float fr = 0., ol = 0.; if (wf.x + wf.y > .003) { vec2 r1 = vec2(w.x * .62 - w.y * .785, w.x * .785 + w.y * .62); float lq = log2(max(sqrt(lp * ls) * 1024., 1e-3)), wn = textureLod(foam, w / 53. + .7, max(lq - 5.7, 0.)).b * .55 + textureLod(foam, r1 / 167., max(lq - 7.4, 0.)).b * .55, wm = mix(textureLod(foam, w / 19. + .2, max(lq - 4.2, 0.)).b, .5, smoothstep(.06, .3, ls)); fr = clamp(wf.x * (.35 + .75 * wn + .45 * wm) * (wf.w < 7.5 ? 1.25 : 1.), 0., 1.); ol = clamp(wf.y * (.3 + 1.1 * wn + .2 * wm), 0., 1.); }
	float cap = clamp(vF + (a0.w * .5 + a1.w * .5) * smoothstep(6., 13., wdir.z) * smoothstep(.80, 1.15, gust), 0., 1.), hi, h2, h3; float far = smoothstep(.25, 2.2, ls);
	vec2 sw = w - wom[1].xy; vec2 al = vec2(dot(sw, wdir.xy), dot(sw, vec2(-wdir.y, wdir.x))); vec2 ax = vec2(dot(dx, wdir.xy), dot(dx, vec2(-wdir.y, wdir.x))), ay = vec2(dot(dy, wdir.xy), dot(dy, vec2(-wdir.y, wdir.x))), str = vec2(1. / (1. + clamp((wdir.z - 9.) / 9., 0., 1.6)), 1.); // 风大了沫被吹成顺风的一缕一缕
		float stk = smoothstep(11., 24., wdir.z) * k * (1. - smoothstep(.8, 3.2, ls)); if (stk > 0.) { vec2 bx, by, a2 = al + vec2(0., gust * 46. + (n1.b - .5) * 3.); lim(ax, ay, 6., bx, by); float r = textureGrad(foam, a2 / vec2(970., 131.), bx / vec2(970., 131.), by / vec2(970., 131.)).r * .5 + textureGrad(foam, a2 / vec2(-410., 53.) + .3, bx / vec2(410., 53.), by / vec2(410., 53.)).r * .5; cap = max(cap, stk * .50 * smoothstep(.62, .92, r) * (.5 + n1.r) * gust); }
	cap = mix(cap, cov * gust * gust, smoothstep(9., 40., ls));
	float c1 = 0., c2 = 0., c3 = 0.; hi = h2 = h3 = .5; if (cap > .004) c1 = mix(foamw(al * str, 13.7, vec4(ax * str, ay * str), cap, .06, ls, hi), cap * (.30 + .75 * n2.r), smoothstep(.2, 1.3, ls)); if (fr > .004) c2 = mix(foam2(w, 7.3, .31, vec4(dx, dy), fr, .07, ls, h2), fr * mix(fr, 1., .3) * .85, far); if (ol > .004) c3 = mix(foam2(w, 13.1, .13, vec4(dx, dy), ol * .62, .05, ls, h3), ol * ol * .30, far);
	if (sh > .05 && dep < 5.) { // 拍岸浪：一道道往岸上推。水深和浪高差不多的地方才破，风平浪静的湖里、河里只有岸边一条细边
		float db = clamp(crest.w * 2.1, .5, 4.4), ph = dep / db * 2.9 + g_time * .42 + textureLod(g_noise, w / 190., 0.).r * 1.5, b = fract(ph), br = smoothstep(db, db * .22, dep) * (smoothstep(.34, .0, b) * smoothstep(.0, .05, b) * .95 + .10) + smoothstep(.55, .05, dep) * clamp(crest.w, .3, .55); float hh; float bz = nzz(w / 41., lp / 41.) * .6 + nzz(w.yx / 97. + .3, lp / 97.) * .7; br = clamp(br * (.55 + .10 * wdir.z) * (.25 + 1.2 * bz), 0., 1.); mat2 rt = mat2(vec2(.8, .6), vec2(-.6, .8)); float h4; br = mix(max(foamy(w, 9.7, 0., vec4(dx, dy), br, .08, hh), foamy(rt * w, 23.3, .4, vec4(rt * dx, rt * dy), br * .9, .08, h4)), br * (.35 + .5 * bz), smoothstep(.4, 1.8, ls)); c2 = max(c2, br); }
	float line = smoothstep(.75, .05, wf.w) * (.55 + .30 * smoothstep(3., 12., wdir.z)); if (line > 0.) { float hh; c2 = max(c2, mix(foamy(w, 3.1, 0., vec4(dx, dy), line, .10, hh), line * .6, far)); }
	float fo = clamp(1. - (1. - c1) * (1. - c2) * (1. - c3 * .62), 0., 1.); vec3 fc = vec3(.66, .70, .72) * mix(.78, 1.05, clamp(hi * .5 + h2 * .5, 0., 1.)); F *= 1. - fo * .92;
	vec3 hz, ex; g_fog(vP, cam, hz, ex); vec3 wt = (body + tr * (.35 + .9 * back)) * (1. - T) * (1. - F) * (1. - fo);
	EMISSION = (wt * am * .80 + be * (1. - F) * (1. - fo) + sk * F + fc * fo * am * .95) * ex + hz; lb = (wt * .30 * 2.) * ex; lf = fc * fo * .923 * ex; lg = ex.g * (1. - fo); sg = var;
		// 最远那一截海雾得只剩雾色，和天边的颜色对不上，夜里和高空看会横着一条亮带子：越远越换成那个方向天边的颜色
		{ float hi = smoothstep(120., 900., cam.y), hk = smoothstep(mix(.78, .66, hi), mix(.935, .92, hi), 1. - ex.g); if (hk > 0.) { vec3 sd = normalize(vec3(-v.x, 0., -v.z)); float c5, ss = max(dot(sd, sun), 0.); vec3 sc = sky_col(sd, 3., c5); sc = mix(vec3(dot(sc, vec3(.3, .5, .2))), sc, 1.25) * 1.32 + disc * pow(ss, 40.) * .12 * fg.w; sc = mix(sc, mix(fgc, glo, pow(ss, 6.) * .55 * fg.w), .976 * mix(.72, 1., fg.z)); EMISSION = mix(EMISSION, sc, hk); lb *= 1. - hk; lf *= 1. - hk; lg *= 1. - hk; } }
	NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ALBEDO = vec3(1.); ROUGHNESS = 1.; SPECULAR = 0.;
	}
	if (hole) discard;
}

void light() {
	vec3 S = LIGHT_COLOR / 2.9 * ATTENUATION; if (LIGHT_IS_DIRECTIONAL) S *= cs; vec3 L = (INV_VIEW_MATRIX * vec4(LIGHT, 0.)).xyz, H = normalize(LIGHT + VIEW); float up = max(L.y, 0.);
	vec3 S1 = S; if (LIGHT_IS_DIRECTIONAL) S1 = LIGHT_COLOR / 2.9 * mix(.48, 1., ATTENUATION) * cs; // 太阳的影子落在水上是淡的：水里的光是从四周漫过来的。灯不行：照不到的地方会亮出一块块方格
	DIFFUSE_LIGHT += lb * up * S1 + (lf * (.25 + .75 * max(dot(NORMAL, LIGHT), 0.)) * smoothstep(0., .08, up)) * S;
	if (lg > 0.) { float h = max(dot(NORMAL, H), .01), h2 = h * h, v2 = max(sg, .0015) + (LIGHT_IS_DIRECTIONAL ? veil * .05 : 0.), t = (1. - h2) / h2, d = exp(-t / v2) / (PI * v2 * h2 * h2), f = .02 + .98 * pow(1. - max(dot(VIEW, H), 0.), 5.), nv = max(dot(NORMAL, VIEW), .05 + .45 * sqrt(v2)); SPECULAR_LIGHT += S * min(d * f / (4. * nv) * 2.9 * smoothstep(-.02, .06, L.y) * .8 * (LIGHT_IS_DIRECTIONAL ? 1. - veil * .7 : 1.), 7.) * lg; }
}
