// 人、马、炮共用。骨骼动画在显卡上算：动作烘在一张半精度贴图里，一行是一帧，三个像素是一根骨头
//   KIND 0 人 1 马（含骑手） 2 炮、前车      NEAR 2 近（有零件信息） 1 中 0 远（只有顶点色）
// 每个实例：MODEL_MATRIX 位置朝向；INSTANCE_CUSTOM = 帧a（小数：上身转多少）、帧b、混合、染色号+随机数；COLOR = 上一动作的帧（小数：后坐）、权重、截断方式（负值为上段次帧及权重）、个人记号（预留、泥、倒下、臂章，见 Inst.Mark）
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform sampler2D bn : filter_nearest, repeat_disable, hint_default_black;
uniform sampler2D ta : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D tb : filter_linear_mipmap_anisotropic, repeat_disable, hint_default_black;
uniform vec3 skin = vec3(0.0);
uniform bool drill = false; uniform bool horse = false;
uniform vec4 plate = vec4(0.0);
uniform float field = 0.0;
uniform bool tailored = false;
uniform vec3 fabric[4];
uniform vec3 dc[7]; uniform vec3 dt[7]; uniform vec4 db = vec4(0.0);
uniform float moust = 0.0; uniform float iron = 0.0; uniform float strap = 0.0; uniform float trou = 0.45; uniform float bones = 99.0; // trou 白裤子按人变旧变色的程度；bones 动作里有几根骨头，多出来的（通条）归到武器那根
uniform float wet = 0.0; uniform float snow = 0.0; uniform vec3 fac[8];
#include "res://shaders/shade.gdshaderinc"
global uniform vec4 g_soil; global uniform vec4 g_dust; // w：身上的土、衣服旧的程度

varying vec3 vb; varying vec3 vnb; varying vec4 vc; varying vec4 vm; varying flat vec2 vi; varying flat vec4 vk; // vk：预留、泥 0..1，倒下，臂章号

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
	vec4 jf = floor(CUSTOM0 * 255.0 + 0.5);
	#if KIND == 0
	jf = mix(jf, vec4(19.0), step(vec4(bones), jf));
	#endif
	ivec4 j = ivec4(jf); vec4 w = CUSTOM1; w /= (w.x + w.y + w.z + w.w);
	vec4 A = vec4(0.0), B = vec4(0.0), C = vec4(0.0); float mx = INSTANCE_CUSTOM.z, pw = COLOR.y;
	pose(int(INSTANCE_CUSTOM.x), j, w * (1.0 - mx) * (1.0 - pw), A, B, C);
	#if NEAR > 0
	if (mx > 0.01) { pose(int(INSTANCE_CUSTOM.y), j, w * mx * (1.0 - pw), A, B, C); } else { A /= 1.0 - mx; B /= 1.0 - mx; C /= 1.0 - mx; }
	if (pw > 0.0) {
		float prev = max(-COLOR.z, 0.0), blend = fract(prev);
		pose(int(COLOR.x), j, w * pw * (1.0 - blend), A, B, C);
		if (blend > 0.0) { pose(int(prev), j, w * pw * blend, A, B, C); }
	}
	#else
	{ float q = (1.0 - mx) * (1.0 - pw); if (q > 0.01) { A /= q; B /= q; C /= q; } else { A = vec4(0.0); B = vec4(0.0); C = vec4(0.0); pose(pw > 0.5 ? int(COLOR.x) : int(INSTANCE_CUSTOM.y), j, w, A, B, C); } }
	#endif
	vec4 v = vec4(VERTEX, 1.0); vec3 n0 = NORMAL; vb = VERTEX; vnb = n0;
	#if KIND == 0 && NEAR > 0
	if (drill && CUSTOM3.w > 0.9) { // 短袖卡其衫留出肩、腋下和袖筒的余量，腰带、手和吊带不动
		float sleeve = smoothstep(.15, .24, abs(v.x)) * (1. - smoothstep(.34, .38, abs(v.x)));
		float torso_k = smoothstep(1.06, 1.20, v.y) * (1. - smoothstep(1.31, 1.40, v.y));
		float loose = max(torso_k * (1. - smoothstep(.14, .19, abs(v.x))), sleeve * smoothstep(1.03, 1.15, v.y));
		if (jf.x < 12.5 && jf.x != 8.0) { v.xyz += n0 * loose * mix(.005, .012, sleeve); }
		// 裤腿收去鼓起的外缘，在腰带和膝盖前渐隐。
		float shorts = smoothstep(.51, .61, vb.y) * (1. - smoothstep(.80, .95, vb.y));
		if (jf.x == 0. || jf.x == 13. || jf.x == 16.) { v.xz -= vec2(v.x - .096 * sign(v.x), v.z) * (.10 * shorts); }
	}
	// 嘴角的唇片很窄，收边时法线几乎翻转。顺着脸的曲面过渡，保留唇缝。
	if (abs(CUSTOM3.w * 255. - 36.) < .5 && abs(vb.y - 1.482) < .014 && vb.z > .10 && abs(vb.x) < .04) {
		n0 = normalize(mix(n0, normalize(vec3(vb.x * 7., -.06, 1.)), .88 * smoothstep(.010, .023, abs(vb.x))));
	}
	#endif
	vec3 p = vec3(dot(A, v), dot(B, v), dot(C, v)); vec3 n = vec3(dot(A.xyz, n0), dot(B.xyz, n0), dot(C.xyz, n0));
	#if KIND == 0
	// 披风后幅（15，远档 79）下摆随髋骨摆动。人体倒平时垂向地面，避免像硬板一样悬空。
	if ((abs(CUSTOM3.w*255.-15.) < .5 || abs(CUSTOM3.w*255.-79.) < .5) && vb.y < 1.) {
		float fall = (1.-smoothstep(.14,.72,abs(B.y))) * (1.-smoothstep(.21,.98,vb.y));
		p.y = mix(p.y, min(p.y, .042+.024*sin(vb.x*53.)), fall);
	}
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
	VERTEX = p; NORMAL = normalize(n); vc = CUSTOM2; vm = CUSTOM3; vi = vec2(mod(floor(INSTANCE_CUSTOM.w), 4.0), fract(INSTANCE_CUSTOM.w)); { int k = int(COLOR.w + 0.5); vk = vec4(0.0, float(k >> 3 & 7) / 7.0, float(k >> 6 & 1) + (INSTANCE_CUSTOM.w >= 4.0 ? 1.0 : 0.0), float(k >> 7)); }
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

#if KIND == 1 && NEAR > 0
// 灰马：贴图上的斑是硬边的大块，像迷彩。先抹匀，再画成菊花青：深色的网里一个个浅色小圆斑，肩、肚子、臀上多，头和腿上没有
vec3 dapple(vec3 c, vec2 uv, vec3 b, float r, float D) {
	vec3 t0 = texture(ta, uv).rgb; float mx = max(t0.r, max(t0.g, t0.b)), gy = smoothstep(0.20, 0.08, (mx - min(t0.r, min(t0.g, t0.b))) / max(mx, 0.001)) * smoothstep(0.02, 0.05, mx); if (gy < 0.01) { return c; }
	vec2 o = vec2(18.0 / 2048.0, 18.0 / 1024.0); float L5 = dot(textureLod(ta, uv + o, 5.0).rgb + textureLod(ta, uv - o, 5.0).rgb + textureLod(ta, uv + vec2(o.x, -o.y), 5.0).rgb + textureLod(ta, uv + vec2(-o.x, o.y), 5.0).rgb, vec3(0.0833)); c *= mix(1.0, clamp(L5 * 1.08 / max(dot(t0, vec3(0.3333)), 0.01), 0.6, 2.0), gy);
	#if NEAR > 1
	float am = gy * (0.35 + 0.65 * fract(r * 7.77)) * smoothstep(0.85, 1.05, b.y) * (1.0 - smoothstep(1.45, 1.75, b.y)) * (1.0 - smoothstep(12.0, 45.0, D));
	if (am > 0.01) { vec3 p = b * 17.0 + (texture(g_noise, b.zy * 1.7).rgb - 0.5) * 1.2, ip = floor(p - 0.5); float f1 = 9.0; for (int e = 0; e < 8; e++) { vec3 g = ip + vec3(float(e & 1), float(e >> 1 & 1), float(e >> 2)), h = fract(sin(vec3(dot(g, vec3(127.1, 311.7, 74.7)), dot(g, vec3(269.5, 183.3, 246.1)), dot(g, vec3(113.5, 271.9, 124.6)))) * 43758.5453); f1 = min(f1, length(g + 0.5 + (h - 0.5) * 0.7 - p)); } c *= mix(1.0, 0.74 + 0.42 * smoothstep(0.62, 0.22, f1), am); }
	#endif
	return c;
}
#endif

#if KIND == 0 && NEAR > 0
// 在绑定姿势的坐标上取样。图案跟着肢体活动，远处退到原贴图的织纹。
float fabric_hash(vec3 g) {
	vec3 a = fract(g * vec3(.1031, .1030, .0973));
	a += dot(a, a.yxz + 33.33);
	return fract((a.x + a.y) * a.z);
}
float fabric_layer(vec3 p) {
	vec3 g = floor(p), t = fract(p);
	t = t * t * (3.0 - 2.0 * t);
	float a = mix(fabric_hash(g), fabric_hash(g + vec3(1,0,0)), t.x);
	float b = mix(fabric_hash(g + vec3(0,1,0)), fabric_hash(g + vec3(1,1,0)), t.x);
	float c = mix(fabric_hash(g + vec3(0,0,1)), fabric_hash(g + vec3(1,0,1)), t.x);
	float d = mix(fabric_hash(g + vec3(0,1,1)), fabric_hash(g + vec3(1,1,1)), t.x);
	return mix(mix(a,b,t.y),mix(c,d,t.y),t.z);
}
vec3 field_cloth(vec3 c, vec3 p, float r, float D) {
	vec3 q = p + r * vec3(7.0,5.5,3.0);
	if (field == 0.) { return fabric[1] * clamp(.66 + lum(c) * 3.6, .6, 1.26); }
	if (field < -.001) { q.y = q.y * 2.5 + q.x * .32; q.xz *= .54; }
	if (field > 0.001) { q = floor(q / field) * field; }
	float h = fabric_layer(q * vec3(12.0, 16.0, 13.0)) * .70;
	h += .23 * fabric_layer(q * 46.0) + .07 * fabric_hash(floor(q * 105.0));
	vec3 k = mix(fabric[0], fabric[1], smoothstep(.34, .36, h));
	k = mix(k, fabric[2], smoothstep(.48, .51, h));
	k = mix(k, fabric[3], smoothstep(.65, .67, h));
	float light = clamp(.66 + lum(c) * 3.8, .58, 1.29);
	vec3 mid = (fabric[0]+fabric[3])*.14+(fabric[1]+fabric[2])*.36;
	return mix(k, mid, smoothstep(5.0, 18.0, D)) * light;
}
// 熊皮帽正面的铜牌：冲压出来的鹰，四周一道凸边。返回 高度、凸起、底色
vec3 eagle(vec2 p) {
	float ax = abs(p.x); vec2 q = vec2(ax, p.y); float w = max(max(dot(q - vec2(0.10, -0.10), vec2(-0.417, -0.909)), dot(q - vec2(0.58, -0.32), vec2(0.995, -0.10))), max(dot(q - vec2(0.64, 0.28), vec2(0.49, 0.872)), max(dot(q - vec2(0.32, 0.46), vec2(-0.763, 0.646)), -q.x + 0.08))), f = 0.5 + 0.5 * sin((q.x * 0.95 - q.y * 0.35) * 46.0);
	float b = length((p - vec2(0.0, -0.04)) / vec2(0.17, 0.36)) * 0.2 - 0.2, hd = length((p - vec2(0.05, 0.44)) * vec2(1.0, 0.9)) - 0.105, bk = max(abs(p.y - 0.44) - 0.045 + 0.35 * (p.x - 0.13), max(0.10 - p.x, p.x - 0.25)), tl = max(max(ax - 0.05 - (-0.30 - p.y) * 0.45, p.y + 0.25), -0.72 - p.y), cr = max(abs(p.y - 0.74) - 0.09, ax - 0.15 - 0.25 * (p.y - 0.74));
	float e = min(min(min(b, hd), min(bk, tl)), min(w, cr)), em = smoothstep(0.035, -0.05, e), l = length(p * vec2(1.0, 0.94)), rm = smoothstep(0.80, 0.88, l) * smoothstep(1.02, 0.95, l); return vec3(em * 0.0028 + rm * 0.0022 + (w < 0.0 && b > 0.0 ? f * 0.0009 : 0.0), em, em * 0.8 + rm * 0.6);
}
#endif

#if KIND == 0 && NEAR > 0
// 盾面纹章。绘制范围跟盾面 UV 一起运动，雅典士兵按各自固定的外观编号选用个人纹章。
vec3 aspis(vec2 q, float stamp, float look, vec3 base, inout float metal, inout float rough) {
    float r=length(q), ax=abs(q.x), y=q.y;
    float aa=clamp(fwidth(r)*.75,.003,.055);
    float patina=texture(g_noise,q*2.2).r;
    float grainy=texture(g_noise,q*11.6).g;
    float wear=patina*.47+grainy*.53;
    vec3 bronze=vec3(.68,.39,.132)*(.76+.38*patina);
    vec3 paint=vec3(.255,.017,.011);
    float cut=1.;
    if (stamp<240.5) {
        // Λ 的两条斜边在顶点交汇。
        cut=max(abs(ax-(y+.645)*.482)-.064,y-.536);
        cut=max(cut,-.738-y+.46*ax);
    } else if (stamp<241.5) {
        // 赫拉克勒斯的木棒，宽头、枝节和缠绳的握柄。
        paint=vec3(.026,.036,.094);
        float w=.050+.08*(1.-smoothstep(-.42,.16,y));
        float bark=.014*sin(51.*y+4.*q.x)*smoothstep(.055,.115,w);
        cut=max(abs(q.x+.022*sin(7.*y))-w-bark,abs(y+.01)-.54);
        cut=min(cut,length(q-vec2(-.006,-.525))-.125);
        cut=min(cut,length(q-vec2(.014,.521))-.079);
        cut=min(cut,length(q-vec2(.105,-.29))-.066);
        cut=min(cut,length(q-vec2(-.121,-.116))-.044);
        if (y>.14 && y<.449) { cut=max(cut,.004-abs(fract((y+q.x*.38)*16.)-.5)*.062); }
    } else {
        float seal=fract(look*31.37);
        if (seal<.36) { return base; }
        float a=atan(q.y,q.x+.00001);
        if (seal<.69) {
            paint=vec3(.035,.054,.060);
            cut=min(r-.175,max(r-.642,abs(sin(6.*a))*r-.172+.231*r));
            cut=max(cut,.018-abs(r-.14));
        } else {
            paint=vec3(.207,.040,.022);
            // 猫头鹰的双眼、喙、翅羽与栖枝。保留铜色线条之间的底漆。
            vec2 p=vec2(ax,y);
            float head=(length((p-vec2(0.,-.255))*vec2(.70,1.))-.249);
            float body=length((p-vec2(0.,.16))*vec2(1.21,.88))-.32;
            float wing=abs(ax-(.192+.062*cos(7.*(y-.19))));
            body=max(body,min(.018-wing,min(y-.017,.426-y)));
            float quill=.014-abs(fract((y-.96*ax)*9.)-.5)*.111;
            body=max(body,min(quill,min(.167-ax,min(y-.05,.38-y))));
            float eye=length(p-vec2(.149,-.266));
            cut=min(head,body);
            cut=max(cut,min(.119-eye,eye-.084));
            cut=max(cut,.046-eye);
            cut=max(cut,min(.051-ax-.52*(y+.201),y+.201));
            cut=min(cut,max(abs(y-.548)-.022,ax-.41));
            cut=min(cut,max(abs(ax-.127)-.032,abs(y-.518)-.075));
            cut=min(cut,max(abs(y+.433+.24*ax)-.032,ax-.377));
        }
        cut=min(cut,abs(r-.73)-.016);
    }
    float ink=1.-smoothstep(-aa,aa,cut+(wear-.5)*.018);
    float rim=smoothstep(.878-aa,.878+aa,r);
    ink=max(ink,rim);
    ink=max(ink,smoothstep(.733,.817,wear)*(.35+.65*smoothstep(.54,.9,r)));
    metal=mix(.16,.86,ink);
    rough=mix(.56,.37,ink)+.14*(wear-.5);
    float rivet=length(vec2((fract(atan(q.y,q.x+.00001)*6.3662+.5)-.5)*.143,r-.909));
    float rimlight=1.-.33*(1.-smoothstep(.003,.017,abs(r-.85)))+.34*(1.-smoothstep(.001,.017,rivet));
    return mix(paint*(.57+.84*wear),bronze,ink)*rimlight;
}
#endif

void fragment() {
	vec3 N0 = normalize(NORMAL), N = N0, P = VERTEX, c; float D = length(P), od = 1.0, mk = 1.0, hr = 0.0, ro = 0.8, me = 0.0, ao = 1.0, sk = 0.0; vec3 nb = abs(normalize(vnb));
	#if NEAR > 0 && KIND < 2
	c = dye(texture(ta, UV), vi); vec4 b = texture(tb, UV);
	#if KIND == 1
	if (UV.x > 0.5 && UV.y < 0.62) { c = dapple(c, UV, vb, vi.y, D); }
	#endif
	me = smoothstep(0.49, 0.53, b.z); ro = me > 0.5 ? (b.z - 0.52) / 0.48 : b.z / 0.48; ro = clamp(ro, 0.12, 1.0); ro = max(ro, mix(0.12, 0.5, smoothstep(8.0, 40.0, D)));
	if (iron > 0.5 && me > 0.5) { ro = clamp(ro + 0.17, 0.40, 0.8); c *= 0.86; }
	#if NEAR > 1
	vec3 sk0 = KIND == 0 && skin.r > 0.0 ? skin : vec3(0.599, 0.354, 0.239); float L0 = max(lum(c), 0.001), Lk = lum(sk0), sn = smoothstep(0.36, 0.18, length(c / L0 - sk0 / Lk)) * smoothstep(min(0.05, Lk * 0.25), min(0.12, Lk * 0.6), L0) * (1.0 - me);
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
	{ vec2 px = vec2(textureSize(ta, 0)), a1 = dFdx(UV) * px, a2 = dFdy(UV) * px; float mp = 0.5 * log2(max(max(dot(a1, a1), dot(a2, a2)), 1.0)); mp = smoothstep(4.4, 6.2, mp); c = mix(c, dye(vec4(lin(vc.rgb), vc.a), vi), mp); me *= 1.0 - mp; ro = mix(ro, 0.8, mp); } // 太小的贴图把铁和布抹在一起，整个人泛白：连同金属、粗糙一起换成顶点上的，和最远那档接得上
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
		float kd = floor(vm.w * 255.0 + 0.5); if (kd > 31.5) { kd -= 32.0; mk = 0.0; } else if (kd == 15.0) { kd = 3.0; }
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
	#if KIND == 1
	if (horse && UV.x > .5 && UV.y < .62 && od > .5 && me < .5 && vc.a > .5) {
		// 毛色按坐骑固定，保留原来的斑纹与明暗，马具和骑手另有贴图区。
		float r = fract(vi.y * 47.17);
		vec3 hue = r < .17 ? vec3(.48,.53,.62) : r < .48 ? vec3(1.) : r < .74 ? vec3(2.1,1.4,1.05) : vec3(3.4,1.86,1.21);
		float l = lum(c); c = mix(c * hue, c, smoothstep(.14, .4, l));
		if (r > .91) { c = mix(c, vec3(.97,.93,.88) * l * 6., .88 * (1. - smoothstep(.10, .20, l))); }
		if (fract(vi.y * 63.79) < .27 && vb.z > 1.2) {
			float y = vb.y - 1.78, width = .011 + .023 * exp(-95. * y * y);
			float blaze = 1. - smoothstep(width - .005, width + .005, abs(vb.x + .004 * sin(31. * y + r)));
			c = mix(c, vec3(.33,.31,.285), blaze * smoothstep(1.49, 1.61, vb.y) * (1. - smoothstep(1.79, 1.90, vb.y)));
		}
	}
	#endif
	#if (KIND == 0 || KIND == 1) && NEAR < 2
	// 中远景新增的盔冠、披风等只有顶点色，不读取图集左上角，也不套用衣裤染色。
	if (vm.w > .249 && vm.w < .41) { od = 0.0; c = lin(vc.rgb); me = vm.y; ro = vm.z; }
	#endif
	#if KIND == 0 && NEAR > 0
	if (vm.w > .939 && vm.w < .952) {
		vec2 q=(UV-vec2(.925,.672))/vec2(.075,.072);
		c=aspis(q,vm.w*255.,vi.y,c,me,ro);
		N=N0;
	}
	// 228 为底衣布料，16 为新做的迷彩盔罩。远处使用同一套配色，避免渐变回母本军服。
	float textile = vm.w * 255.;
	if (tailored && ((textile > 216.5 && textile < 233.) || abs(textile - 16.) < .5)) {
		if (textile > 216.5 && textile < 225.5) {
			vec3 base = textile < 219.5 ? vec3(.169, .128, .079) : textile < 222.5 ? vec3(.036,.032,.025) : vec3(.025,.037,.059);
			c = base * clamp(.69 + lum(c)*3., .68, 1.23);
		} else {
			c = field_cloth(c, vb, vi.y, D);
		}
		ro = .84;
		me = 0.;
	}
	#endif
	c = tint(c, vi);
	if (!FRONT_FACING) { ro = max(ro, 0.72); ao *= 0.86;
		#if KIND < 2
		float sx = KIND == 1 ? UV.x * 2.0 : UV.x; if (sx > 0.5 && sx < 0.7 && UV.y > 0.6 && UV.y < 0.8) { c *= 0.55; ao = min(ao, 0.7); }
		#endif
	}
	#if KIND == 0 && NEAR > 0
	if (plate.z > 0.0 && od > 0.5 && vc.a > 0.95 && vb.z > 0.02 && vb.y > plate.y - plate.w * 1.25 && vb.y < plate.y + plate.w * 1.25 && abs(vb.x - plate.x) < plate.z * 1.2 && c.r > c.b * 6.0 && c.g > c.r * 0.28 && c.r > 0.05) { vec3 e = eagle((vb.xy - plate.xy) / plate.zw); N = normalize(mix(N, grain(N0, P, e.x), 1.0 - smoothstep(6.0, 22.0, D))); c = mix(vec3(0.62, 0.36, 0.10), vec3(0.86, 0.58, 0.22), e.z) * (0.86 + 0.28 * texture(g_noise, vb.xy * 9.0).g); me = 0.92; ro = mix(0.34, 0.24, e.y); }
	#endif
	#if KIND < 2 && NEAR > 0
	// 步兵和骑手的头共用绑定坐标。只补黑领巾越过下颌线的部分，保留独立的帽带和脖子上的领巾。
	// strap 由资源的 stk 指定。头部标记 205 单独用会误伤留胡须的骑手，坐骑占贴图右半边。
	if (strap > 0.5 && (KIND == 0 || (horse && UV.x < 0.5)) && vc.a > 0.795 && vc.a < 0.815 && vb.y > 1.40 && vb.y < 1.475) {
		vec3 s0 = skin.r > 0.0 ? skin : vec3(0.599, 0.354, 0.239);
		float jw = smoothstep(-0.003, 0.003, vb.y - 1.465 + 0.33 * max(vb.z, 0.0));
		float lw = 1.0 - smoothstep(1.468, 1.474, vb.y);
		c = mix(c, s0 * mix(0.80, 0.96, smoothstep(1.43, 1.465, vb.y)), max(1.0 - smoothstep(0.06, 0.15, lum(c)), lw) * jw);
		N = normalize(mix(N, N0, lw * jw));
		me *= 1.0 - lw * jw;
		ro = mix(ro, 0.55, lw * jw);
	}
	#endif
	#if KIND == 0
	if (skin.r > 0.0) { float L = max(lum(c), 0.001), Ls = lum(skin), q = L / Ls; sk = smoothstep(0.34, 0.16, length(c / L - skin / Ls)) * smoothstep(0.40, 0.60, q) * smoothstep(2.1, 1.7, q) * (1.0 - me); float nf = sk * (1.0 - smoothstep(1.41, 1.44, vb.y) * smoothstep(0.0, 0.03, vb.z)); c = mix(c, skin * q, 0.45 * nf) * mix(1.0, pow(max(q, 1.0), -0.75), nf); }
	{
		float h1 = fract(vi.y * 17.31), h2 = fract(vi.y * 41.7), h3 = fract(vi.y * 71.9), mxc = max(c.r, max(c.g, c.b)), mnc = min(c.r, min(c.g, c.b));
		float wh = (1.0 - smoothstep(0.22, 0.42, (mxc - mnc) / max(mxc, 0.001))) * smoothstep(0.05, 0.12, mxc) * smoothstep(0.02, 0.10, vb.y) * smoothstep(1.02, 0.92, vb.y) * od;
		vec3 tr = h1 < 0.46 ? vec3(1.0, 0.97, 0.90) : h1 < 0.70 ? vec3(0.66, 0.61, 0.52) : h1 < 0.86 ? vec3(0.46, 0.38, 0.29) : vec3(0.52, 0.56, 0.64); tr = mix(vec3(1.0), tr, trou);
		c = mix(c, c * tr, wh); float lu = lum(c); c = mix(c, vec3(lu) * vec3(1.05, 1.0, 0.95), 0.05 + 0.16 * h2);
		float md = smoothstep(0.34 + 0.36 * h3 + 0.25 * max(g_soil.w, 0.0) + 1.1 * vk.y, 0.03, vb.y) * max(0.0, 0.35 + 0.6 * h2 + 0.25 * g_soil.w + 0.6 * vk.y) * mk; c = mix(c, mix(g_soil.rgb * 0.36, g_dust.rgb * 0.42, 0.35) * (0.8 + 0.5 * h1), min(md * 0.8, 0.9));
		c = mix(c, g_dust.rgb * 0.40, max(g_soil.w, 0.0) * (0.06 + 0.16 * h1) * smoothstep(1.35, 0.3, vb.y));
		float fc = smoothstep(1.40, 1.43, vb.y) * smoothstep(0.10, 0.08, abs(vb.x)) * smoothstep(0.02, 0.05, vb.z);
		if (h2 < moust) { float ax = abs(vb.x), t = ax / mix(0.026, 0.033, h3), yc = 1.4967 - 0.08 * ax - (h1 < 0.35 ? -2.2 : 3.4) * ax * ax, hw = mix(0.0042, 0.0008, t * t) * (0.72 + 0.28 * smoothstep(0.0, 0.004, ax)) * mix(0.8, 1.2, h1), mo = smoothstep(hw + 0.0011, hw - 0.0011, abs(vb.y - yc)) * smoothstep(1.03, 0.90, t) * step(0.09, vb.z) * (0.86 + 0.14 * sin(vb.x * 5200.0 + vb.y * 1900.0)); c = mix(c, mix(vec3(0.030, 0.018, 0.011), vec3(0.13, 0.075, 0.035), h3 * h3), mo * 0.86); }
		c *= mix(vec3(1.0), mix(vec3(0.80, 0.74, 0.69), vec3(1.14, 1.10, 1.07), h3), max(fc * smoothstep(1.60, 1.58, vb.y), sk));
		#if NEAR > 1
		float fs = max(smoothstep(1.40, 1.43, vb.y) * smoothstep(1.64, 1.60, vb.y) * smoothstep(0.10, 0.08, abs(vb.x)) * smoothstep(0.0, 0.04, vb.z) * (1.0 - me), sk * 0.45); BACKLIGHT = c * vec3(0.40, 0.15, 0.085) * fs;
		#endif
	}
	#endif
	#if KIND == 0
	if (vk.w > 0.5 && od > 0.5 && UV.x > 0.5 && UV.x < 0.75 && UV.y > 0.075 && UV.y < 0.125) { c = fac[int(vk.w) - 1] * (0.72 + 0.2 * fract(vi.y * 7.3)); me = 0.0; ro = 0.85; } // 两边穿一样的军服：左右上臂各绑一道阵营颜色的布
	#endif
	if (vk.z > 0.5) { // 倒下的人：脸上没了血色，衣服沾上土；着过火的一身焦黑
		c = mix(c, vec3(lum(c)) * vec3(0.98, 1.0, 0.97), max(sk, 0.18) * 0.55); c = mix(c, mix(g_soil.rgb * 0.36, g_dust.rgb * 0.42, 0.35), 0.16 * (1.0 - me)); if (vk.z > 1.5) { c = vec3(0.014, 0.012, 0.010) + c * 0.09; ro = 0.95; me *= 0.3; }
	}
	#if KIND == 0 && NEAR > 0
	if (drill && vb.y > 1.04 && vb.y < 1.40 && abs(vb.x) < .37) {
		float neck = .023 + .062 * smoothstep(1.16, 1.37, vb.y);
		float front = (1. - smoothstep(neck, neck + .013, abs(vb.x))) * smoothstep(.03, .065, vb.z) * (1. - smoothstep(1.36, 1.39, vb.y)) * smoothstep(1.04, 1.08, vb.y);
		// 沿原衣领留一道短 V 口，盖住旧贴图一直开到腰带的裸胸。衣襟保留布纹和暗色扣子。
		float collar = vb.y - 1.365 - abs(vb.x) * .58;
		front *= 1. - smoothstep(.0, .008, collar);
		float seam = 1. - .19 * (1. - smoothstep(.001, .003, abs(abs(vb.x) - .015)));
		float stud = length(vec2(vb.x, (fract((vb.y - 1.115) * 14. + .5) - .5) / 14.));
		seam *= .78 + .22 * smoothstep(.0035, .005, stud);
		vec3 khaki = vec3(.268,.196,.113) * (.90 + .18 * texture(g_noise, vb.xy * 5.1).g);
		if (od > .5) { float k = smoothstep(1.04, 1.09, vb.y) * (1. - smoothstep(1.32, 1.40, vb.y)) * (1. - smoothstep(.32, .37, abs(vb.x))); N = normalize(mix(N, N0, .76 * k)); c = mix(c, khaki * (.62 + .93 * lum(c)), .52 * k); ro = max(ro, .79 * k); }
		c = mix(c, khaki * seam, front); me *= 1. - front; ro = mix(ro, .84, front);
	}
	#endif
	c = mix(vec3(lum(c)), c, 0.88) * mix(0.70, 1.0, me);
	if (wet > 0.0) { float k = wet * (1.0 - me); c *= 1.0 - 0.32 * k * (1.0 - sk); ro = mix(ro, max(ro * 0.52, 0.16), k * 0.75); }
	if (snow > 0.0) { float up = (INV_VIEW_MATRIX * vec4(N0, 0.0)).y, q = smoothstep(0.42, 0.80, up + (texture(g_noise, vb.xz * 5.0 + vi.y).g - 0.5) * 0.5) * snow * (vk.z > 0.5 ? 0.95 : 0.62) * (1.0 - sk); c = mix(c, vec3(0.70, 0.73, 0.78), q); ro = mix(ro, 0.9, q); me *= 1.0 - q; }
	c *= 1.0 + 0.55 * pow(1.0 - clamp(dot(N, VIEW), 0.0, 1.0), 3.5) * (1.0 - me); // 毛呢和皮毛边缘的一圈柔光
	float sp = .45;
	#if KIND == 0 && NEAR > 1
	// 唇片边缘的小三角形不该像金属一样亮，湿天也别把嘴角擦成一串白点。
	if (abs(vm.w * 255. - 36.) < .5 && abs(vb.y - 1.482) < .012 && abs(vb.x) < .037 && vb.z > .10) { sp = .19; ro = max(ro, .56); }
	#endif
	// 只替换金属反射中的蓝天，太阳高光和物体本来的颜色保留。
	#if NEAR > 0
	vec3 r = mat3(INV_VIEW_MATRIX) * reflect(-VIEW, N);
	vec3 sky = mix(g_gnd.rgb * 1.2, mix(g_hor.rgb, g_zen.rgb, max(r.y, 0.)), smoothstep(-.12, .2 + ro * .3, r.y));
	RADIANCE = vec4(vec3(lum(sky)) * vec3(1.10,1.05,.99), smoothstep(.45, .9, me) * mix(.62, .65, iron));
	#endif
	ALBEDO = clamp(c, 0.0, 1.0); METALLIC = me; ROUGHNESS = clamp(ro, 0.08, 1.0); SPECULAR = sp; AO = ao; AO_LIGHT_AFFECT = 0.35; NORMAL = N; SHADE
}
