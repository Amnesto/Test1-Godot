// 把船留在水面上的东西画进五层方图（显卡直接画，不是 Godot 的着色器语言）。由 src/View/Sea/Water/Wake.cs 编译。
// 出 0：坡度 x z、高、平静；出 1：新白沫、旧白沫、没用、离船壳（取小）。
// MODE 0 尾迹带子 1 船行波 2 水花落下的沫和一圈圈浪 3 船壳四周
layout(push_constant) uniform P { vec4 cen; vec4 tm; };        // cen 这一层的中心（世界）、半边长、每格几米；tm 战场时刻
struct Pt { vec4 a; vec4 b; };                                 // a：x z、朝向 x z；b：走了多远、什么时候、有多强、多宽
struct Sh { vec4 a; vec4 b; vec4 c; vec4 d; };                         // a：走了多远（船中）、船长、船宽、航速；b：波长、船首波高、螺旋桨几成、尾迹留多久；c：胖瘦层、现在有多强、转弯半径、种类（0 船 1 鱼雷）
layout(std430, set = 0, binding = 0) readonly buffer B0 { Pt pt[]; };
layout(std430, set = 0, binding = 1) readonly buffer B1 { Sh sh[]; };
layout(std430, set = 0, binding = 2) readonly buffer B2 { uint seg[]; };
layout(std430, set = 0, binding = 3) readonly buffer B3 { vec4 dec[]; };
layout(std430, set = 0, binding = 4) readonly buffer B4 { vec4 hv[]; };
layout(set = 0, binding = 5) uniform sampler2DArray kel;
const uint Q[6] = uint[6](0u, 1u, 2u, 2u, 1u, 3u);

#ifdef VERT
layout(location = 0) out vec4 v; layout(location = 1) flat out vec4 f; layout(location = 2) flat out vec4 g; layout(location = 3) flat out vec4 dr;
void at(vec2 w) { gl_Position = vec4((w - cen.xy) / cen.z, .5, 1.); }
void main() {
#if MODE < 2
	uint e = seg[gl_InstanceIndex + int(tm.z)], s = e >> 16u, k = Q[gl_VertexIndex]; uint i0 = s * 128u + (e >> 8u & 255u), i1 = s * 128u + (e & 255u); Pt p = pt[(k & 1u) == 0u ? i0 : i1]; Sh h = sh[s]; vec2 a = pt[i0].a.xy, b = pt[i1].a.xy, ax = b - a; float L = max(length(ax), .01); ax /= L;
	float sd = (k & 2u) == 0u ? 1. : -1., back = h.a.x - p.b.x, age = max(tm.x - p.b.y, 0.), wd; vec2 n = vec2(p.a.w, -p.a.z);   // n 左舷方向
#if MODE == 0
	wd = p.b.w * (1. + .55 * (1. - exp(-age / 25.)) + age * .0035) + .1; float px = cen.w * .8; v = vec4(back - h.a.y * .5, sd, age, p.b.z * min(1., wd / px)); wd = max(wd, px) * 1.25; f = h.a; g = vec4(h.b.zw, h.c.w, h.c.y);
#else
	float bow = back + h.a.y * .5; wd = max(bow, 0.) * .42 + h.b.x * .5 + h.a.z; wd = min(wd, max(h.c.z * .85, h.a.z)); v = vec4(bow, sd * wd, age, p.b.z); f = h.a; g = vec4(h.b.xy, h.c.xy);
#endif
	dr = vec4(ax, vec2(ax.y, -ax.x)); at(p.a.xy + n * sd * wd);
#elif MODE == 2
	vec4 a = dec[gl_InstanceIndex * 2], b = dec[gl_InstanceIndex * 2 + 1]; uint k = Q[gl_VertexIndex]; vec2 q = vec2((k & 1u) == 0u ? -1. : 1., (k & 2u) == 0u ? -1. : 1.); float age = tm.y - a.w, R = a.z * (1. + .5 * (1. - exp(-age / 6.))) + (b.z < .5 || b.z > 2.5 ? min(age * sqrt(a.z * 3.), a.z * 9.) : 0.) + cen.w; v = vec4(q * R, age, R); f = a; g = b; dr = vec4(0.); at(a.xy + q * R); if (a.z < .01 || age > b.y * 3.) gl_Position = vec4(-9., -9., .5, 1.); // 空着的、散完了的不画：半径是 0 的会除出坏数，在海图正中留几个坏点
#else
	vec4 a = hv[gl_VertexIndex * 2], b = hv[gl_VertexIndex * 2 + 1]; v = vec4(a.zw, b.xy); f = vec4(0.); g = vec4(b.zw, 0., 0.); dr = vec4(0.); at(a.xy);
#endif
}
#endif

#ifdef FRAG
layout(location = 0) in vec4 v; layout(location = 1) flat in vec4 f; layout(location = 2) flat in vec4 g; layout(location = 3) flat in vec4 dr;
layout(location = 0) out vec4 o0; layout(location = 1) out vec4 o1;
void main() {
	o0 = vec4(0.); o1 = vec4(0., 0., 0., 1.);
#if MODE == 0
	float s = v.x, u = abs(v.y) * 1.25, age = v.z, k = v.w, V = f.w, life = g.y; if (s < -.12 * f.y || u > 1.25) discard; float in_ = smoothstep(-.12 * f.y, .02 * f.y, s), ed = 1. - smoothstep(.62, 1.22, u);
	if (g.z > .5) { float e = (1. - smoothstep(.3, 1.2, u)) * smoothstep(0., 12., s) * k * exp(-age / life); o1.x = e * .75 * exp(-age / 14.); o1.y = e * .8; o0.w = e * .5; return; } // 鱼雷的气泡线
	k *= 1. - smoothstep(life * 1.6, life * 2.5, age); float pr = g.x, wash = exp(-age / (6. + 9. * pr)) * k, core = 1. - smoothstep(.15, 1.05, u), rim = smoothstep(.45, .85, u) * (1. - smoothstep(.95, 1.2, u));
	o1.x = in_ * wash * (core * (.35 + .75 * pr) + rim * .60 * exp(-age / 20.)); o1.y = in_ * ed * k * (.35 + .65 * pr) * (.45 * exp(-age / (life * .40)) + .55 * exp(-age / (life * .10))); o0.w = in_ * ed * clamp(k * 1.5, 0., 1.) * exp(-age / life) * .9;
#elif MODE == 1
	float s = v.x, n = v.y, la = g.x; if (s < 0.) discard; float am = .85 * g.y * g.w * exp(-v.z / 170.) * v.w; vec2 z = vec2(12., 4.6) * la; float sg = n < 0. ? -1. : 1.; float lo = clamp(log2(cen.w * 1024. / z.x), 0., 5.); vec3 a = textureLod(kel, vec3(s / z.x, abs(n) / z.y, g.z), lo).xyz; if (s > z.x * .995 || abs(n) > z.y * .99) a = vec3(0.);
	float s2 = s - f.y * .93; if (s2 > 0. && s2 < z.x * .99 && abs(n) < z.y * .99) a -= textureLod(kel, vec3(s2 / z.x, abs(n) / z.y, g.z), lo).xyz * .72;
	float clip = smoothstep(f.z * .35, f.z * .75, max(abs(n), s2 > 0. ? 1e3 : 0.)); a *= clip * am; // 船身占着的地方不画
	float sa = a.y / la, sb = sg * a.z / la; o0 = vec4(dr.z * sb - dr.x * sa, dr.w * sb - dr.y * sa, a.x, 0.);
	// 首波的浪尖破了：沿着两条臂有一溜沫
	float st = length(a.yz) / la; o1.x = smoothstep(.16, .42, st) * smoothstep(la * 3.5, 0., s) * .75 * step(0., a.x);
#elif MODE == 2
	float d = length(v.xy), age = v.z, r = f.z, li = g.y; if (g.z < .5 || g.z > 2.5) { // 水花落下：一摊沫，外面几圈浪。3 号只要浪，沫由特效那组画
		float c = sqrt(r * 3.), R = age * c, k = 3.4 / r, w = (d - R) * k, a = g.x * r * .10 * exp(-w * w * .10) * exp(-age / (1.6 + r * .35)) * smoothstep(0., .4, age); vec2 e = v.xy / max(d, .01); o0 = vec4(e * a * k * cos(w * 1.6), a * sin(w * 1.6), 0.);
		float R2 = r * (1. + .5 * (1. - exp(-age / 6.))); float in_ = 1. - smoothstep(R2 * .55, R2, d); o1.x = in_ * g.x * exp(-age / (li * .28)) * smoothstep(0., .6, age); o1.y = in_ * g.x * exp(-age / li); if (g.z > 2.5) o1.xy = vec2(0., o1.y * .35); }
	else { float in_ = 1. - smoothstep(r * .5, r * 1.4, d); o0.w = in_ * g.x * exp(-age / li); if (g.z > 1.5) { o1.x = in_ * g.x * .8 * exp(-age / (li * .4)); o1.y = in_ * g.x * exp(-age / li); } } // 浮油：只有一片平静；沉船冒上来的气
#else
	// v.x 离船壳；v.y 沿船长 −1 艉 .. 1 艏；v.z 船首浪高；v.w 白沫几成
	float d = v.x, t = v.y, H = v.z; o1.w = clamp((d + 2.) / 10., 0., 1.); if (d < -.4) return; d = max(d, 0.); float bow = smoothstep(.45, .97, t), tail = smoothstep(-1.20, -.80, t), w = g.x * (.10 + .55 * (1. - t) * .5) + .5, e = exp(-d * d / (w * w)); 
	float y = H * (bow * exp(-d / (w * .8)) - .25 * smoothstep(.55, .1, abs(t)) * exp(-d / (w * 1.6)) + .42 * smoothstep(-.7, -1., t) * exp(-d / (w * 1.4))); o0.z = y; float run = (1. - t) * .5; // 从船首往后几成船长
	float lq = (d - w * (.25 + run * 1.1)) / (w * (.35 + run * .5)), line = exp(-lq * lq); o1.x = clamp(v.w * (bow * 1.1 * e + line * (1.05 - run * .75)) * tail, 0., 1.); o1.y = clamp(v.w * e * .8 * (1. - bow * .5) * tail, 0., 1.); o0.w = .55 * e * clamp(v.w * 2., 0., 1.);
#endif
}
#endif
