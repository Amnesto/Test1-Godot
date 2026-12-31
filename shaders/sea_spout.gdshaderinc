// 水柱：炮弹、鱼雷、深水炸弹掀起来的一根水。q 是这片竖直面上的位置（米，x 左右、y 离水面），H 顶高，W 半宽，
// t 以“冲到顶要的时间”为 1，px 屏幕上一个像素合几米。返回浓度；e 是离中线几成（算明暗用），n 是水的疏密
float spout_a(vec2 q, float H, float W, float t, float seed, float px, out float e, out float n) {
	float up = 1. - t, tip = max(t < 1. ? 1. - up * up : 1. - .40 * up * up, .02), y = max(q.y, 0.), u = y / (H * tip), fall = t < 1. ? 0. : (t - 1.) * (t - 1.) * .42, x = q.x / W, z = 1. / max(W * .9, .5);
	// 一根水柱是好多股水：每一股蹿的高矮不一样，顶上参差；跟着水走的坐标在上升时拉长、塌落时往下流
	float f1 = textureLod(g_noise, vec2(x * .060 + seed * 3.71, seed * 7.13 + t * .012), 0.).r, f2 = textureLod(g_noise, vec2(x * .23 + seed * 5.37, seed * 2.91), 0.).g, crown = clamp(.40 + .62 * f1 + .34 * f2, .3, 1.02);
	float aw = H / W, k = .055 * aw; vec2 s = vec2(x * .20 + seed * 3.7, u * k * .8 + fall * 1.1 + seed);
	float n1 = texture(g_noise, s).r, n2 = texture(g_noise, s * vec2(2.9, 2.3) + vec2(.3, seed)).g, n3 = texture(g_noise, q * z * vec2(.33, .15) + vec2(seed * 5., fall * 2. - t * .10)).r; n = n1 * .46 + n2 * .34 + n3 * .20;
	// 底下有一圈翻起来的水裙，中段收着，往上散开；越往后越散
	float w = W * ((.42 + .62 * pow(clamp(u, 0., 1.2), 1.5)) * (.55 + .48 * min(t, 1.8)) + (.95 + .5 * min(t, 1.5)) * exp(-y / (W * .55)) * (1. - .35 * min(t, 1.4))); e = q.x / w;
	float r = abs(e) + (n1 - .5) * (.75 + .5 * u) + (n2 - .5) * .45, body = 1. - smoothstep(.42, 1.02, r), top = 1. - smoothstep(crown - .20, crown + .05, u + (n3 - .5) * .22);
	float age = smoothstep(.55, 2.3, t), th = mix(-.10, .50, age * (.35 + .65 * clamp(u, 0., 1.))) + .10 * u, a = body * top * smoothstep(th, th + .30, n + .06);
	// 甩出来的水雾：比水柱宽一圈，薄薄一层，留得最久
	float m = exp(-e * e * 1.4) * (1. - smoothstep(.55, 1.12, u)) * smoothstep(.35, 1.2, t) * smoothstep(.22, .62, n3 * .6 + n1 * .4) * .42;
	// 近看有一粒粒水点子
	float g = smoothstep(.05, .012, px) * smoothstep(.2, 1.2, r) * (1. - smoothstep(1.1, 1.9, r)) * (1. - smoothstep(crown - .1, crown + .16, u)); if (g > .01) { float d = texture(g_noise, q * vec2(.55, .30) + vec2(seed * 9., fall * 5. - t * .5)).g; a = max(a, g * smoothstep(.70, .76, d) * .8); }
	a = max(a, m * (1. - a)); return clamp(a, 0., 1.) * (1. - smoothstep(1.75, 2.5, t)) * smoothstep(0., .05, t);
}
