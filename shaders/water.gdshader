shader_type spatial;
// 河、湖、海。算法照抄网页版 terra.js 的 water，加上屏幕里的倒影、雨点和落水的圈。
// UV 水流方向，UV2.x 深水，UV2.y 离岸（负的在水里），COLOR.r 种类：0 河 .5 湖 1 海，COLOR.g 水田
render_mode blend_premul_alpha, depth_draw_never, cull_disabled, ambient_light_disabled, fog_disabled, specular_schlick_ggx;
#include "res://shaders/globals.gdshaderinc"
uniform float land_r = 600.0;
#include "res://shaders/sky.gdshaderinc"
uniform sampler2D ht : filter_nearest, repeat_disable; uniform vec3 wd; uniform vec3 wt; uniform float turb; uniform float ssr; uniform vec4 ring[24]; // 圈：xz、什么时候、多大
uniform sampler2D field : filter_linear_mipmap, repeat_disable;
uniform sampler2D scr : hint_screen_texture, repeat_disable, filter_linear_mipmap; uniform sampler2D dpt : hint_depth_texture, repeat_disable, filter_nearest;
varying vec3 vP; varying vec4 vA; varying float vB; varying vec3 lb; varying float lg; varying float cs;

float hgt(vec2 p) {
	vec2 u = clamp((p + land_r) / 3., 0., (land_r * 2. / 3. - .001)); ivec2 i = ivec2(u); vec2 f = u - vec2(i); float a = texelFetch(ht, i, 0).r, b = texelFetch(ht, i + ivec2(1, 0), 0).r, c = texelFetch(ht, i + ivec2(0, 1), 0).r, d = texelFetch(ht, i + ivec2(1, 1), 0).r; return f.x + f.y < 1. ? a + (b - a) * f.x + (c - a) * f.y : d + (c - d) * (1. - f.x) + (b - d) * (1. - f.y);
}
// 波纹的坡度。lp：一个像素盖住多少米，按它挑贴图的级数，不然远处的水面会闪
vec2 rip(vec2 p, float s, vec2 o, float lp) { vec2 u = p / s + o; float z = float(textureSize(g_noise, 0).x), l = max(log2(lp / s * z), 0.), e = max(.012, exp2(l) / z), k = .06 / e * smoothstep(5.5, 3., l); if (k <= 0.) return vec2(0.); float a = textureLod(g_noise, u, l).g, b = textureLod(g_noise, u + vec2(e, 0.), l).g, c = textureLod(g_noise, u + vec2(0., e), l).g; return vec2(a - b, a - c) * k; }
void vertex() { vP = VERTEX; vA = vec4(UV, UV2); vB = COLOR.g > .5 ? 3. : COLOR.r * 2.; }

// 沿稳定的反射射线取样，深度从水面后方变到前方时才找交点。
// 用细分后的深度差、屏幕边缘和射线长度共同决定混入多少倒影。
vec4 mirror(vec3 origin, vec3 ray, mat4 proj, mat4 inv, float dist) {
    float len = .30, stride = .42;
    vec3 prev = origin;
    for (int i = 0; i < 18; i++) {
        vec3 point = origin + ray * len;
        vec4 clip = proj * vec4(point, 1.);
        if (clip.w <= .01) break;
        vec2 uv = clip.xy / clip.w * .5 + .5;
        if (any(lessThan(uv, vec2(0.))) || any(greaterThan(uv, vec2(1.)))) break;
        float z = textureLod(dpt, uv, 0.).r;
        vec4 eye = inv * vec4(uv * 2. - 1., z, 1.);
        float dz = eye.z / eye.w - point.z;
        if (z > 0. && dz > 0.) {
            vec3 low = prev, high = point;
            for (int j = 0; j < 5; j++) {
                vec3 mid = (low + high) * .5;
                vec4 q = proj * vec4(mid, 1.);
                vec2 x = q.xy / q.w * .5 + .5;
                vec4 hit = inv * vec4(x * 2. - 1., textureLod(dpt, x, 0.).r, 1.);
                float gap = hit.z / hit.w - mid.z;
                if (gap > 0.) { high = mid; uv = x; dz = gap; } else low = mid;
            }
            vec2 border = smoothstep(vec2(0.), vec2(.09), min(uv, 1. - uv));
            float weight = border.x * border.y * (1. - smoothstep(45., 135., len));
            weight *= 1. - smoothstep(.04, .30 + stride * .07 + dist * .002, dz);
            float blur = .65 + 1.35 * smoothstep(3., 58., dist) + .6 * smoothstep(4., 80., len);
            return vec4(min(textureLod(scr, uv, blur).rgb, vec3(2.4)), weight);
        }
        prev = point; len += stride; stride *= 1.34;
    }
    return vec4(0.);
}

void fragment() {
	bool paddy = vB > 2.5;
    vec2 p = vP.xz;
    float cover = paddy ? smoothstep(.56, .90, texture(field, (p + land_r + 100.) / (2. * land_r + 200.)).a) : 1.;
    if (cover < .01) discard;
    vec3 cam = CAMERA_POSITION_WORLD; bool in_ = max(abs(p.x), abs(p.y)) <= land_r - 3.; float dep = paddy ? .09 : in_ ? vP.y - hgt(p) : max(0., -vA.w * .10); if (dep < -.02) discard;
    // 支流和干沟交会时，河床两侧有时陡降数米，插值水面却还在上层。
    // 浅河的水深至多约 0.75 米；在明显离开床面的边缘收口，深河、湖海不裁。
    if (vB < .5 && vA.z < .5 && in_) cover *= 1. - smoothstep(.95, 1.85, dep);
    if (cover < .01) discard;
    float D = length(cam - vP); vec3 V = (cam - vP) / D; vec2 fl = vA.xy; float t = g_time, lx = length(dFdx(p)), ly = length(dFdy(p)), lp = sqrt(max(lx, ly) * min(lx, ly)) * 1.3 + max(lx, ly) * .12, near = 1. - smoothstep(60., 420., D), sp = vB < .5 ? mix(1.15, .65, vA.z) : 0.; vec2 n;
	if (paddy) n = rip(p, 6., t * vec2(.013, .008), lp) * .10;
    else if (vB < .5) { float f0 = fract(t * .16), f1 = fract(t * .16 + .5), k = abs(f0 * 2. - 1.); vec2 a = rip(p - fl * sp * f0 * 6.2, 5.2, vec2(0.), lp) + rip(p - fl * sp * f0 * 6.2, 1.9, vec2(.3), lp) * .55, b = rip(p - fl * sp * f1 * 6.2, 5.2, vec2(.41, .17), lp) + rip(p - fl * sp * f1 * 6.2, 1.9, vec2(.7), lp) * .55; n = mix(a, b, k) * mix(.28, .19, vA.z); }
	else if (vB < 1.5) n = (rip(p, 6., t * vec2(.020, .011), lp) + rip(p, 2.3, -t * vec2(.031, .022), lp) * .6) * .30;
	else n = rip(p, 24., t * vec2(.020, .014) - fl * t * .02, lp) * 1.4 + rip(p, 8., -t * vec2(.026, .019), lp) * .9 + rip(p, 2.6, t * vec2(.05, .04), lp) * .5;
	n *= mix(.16, 1., near) * (1. - .75 * smoothstep(300., 1600., D));
    if (vB < .5) n *= (1. - .58 * smoothstep(10., 82., D)) * mix(.50, 1., smoothstep(.06, .38, V.y));
	float rf = 0.; if (D < 320.) for (int i = 0; i < 24; i++) { float a = t - ring[i].z; if (a < 0. || a > 5. || ring[i].w <= 0.) continue; vec2 v = p - ring[i].xy; float d = length(v), r = a * (paddy ? .70 : 2.1), w = (d - r) / (paddy ? .12 + a * .06 : .35 + a * .22); if (abs(w) < 3.) n += v / max(d, .05) * sin(w * 3.2) * exp(-w * w) * ring[i].w * (1. - a / 5.) * .95; rf += (exp(-w * w * 1.5) * .35 + exp(-d * d / (ring[i].w * 2.2))) * max(1. - a / 2.6, 0.) * min(ring[i].w, 1.); }
	if (g_wet > .05 && D < 45.) for (int i = 0; i < 3; i++) { vec2 u = p * 4.4 + float(i) * vec2(3.7, 9.1), c = floor(u), f = fract(u) - .5; float r = fract(sin(dot(c, vec2(127.1, 311.7))) * 43758.5453), a = fract(t * 1.2 + r * 7.), d = length(f - (fract(r * vec2(17.3, 41.7)) - .5) * .4); n += f / max(d, .01) * sin(clamp((d - a * .45) * 60., -3.14, 3.14)) * (1. - a) * .25 * g_wet * (1. - smoothstep(20., 45., D)); }
	vec3 N = normalize(vec3(n.x, 1., n.y)); float nv = max(dot(N, V), .03), F = min(.02 + .98 * pow(1. - nv, 5.), .86);
	if (paddy) F *= .72;
    vec3 R = reflect(-V, N); R.y = abs(R.y); float cl; vec3 sk = sky_col(normalize(R + vec3(0., .02, 0.)), 2.2, cl); float lo = smoothstep(.22, .02, R.y) * (vB > 1.5 && !paddy ? 0. : .72);
    vec4 m = vec4(0.);
    if (ssr > .5 && F > .028 && D < 330.) {
        vec3 glossN = normalize(vec3(n.x * .35, 1., n.y * .35));
        vec3 ray = normalize((VIEW_MATRIX * vec4(reflect(-V, glossN), 0.)).xyz);
        m = mirror(VERTEX, ray, PROJECTION_MATRIX, INV_PROJECTION_MATRIX, D);
        m.a *= smoothstep(.028, .075, F) * (1. - smoothstep(125., 330., D));
    }
    sk = mix(mix(sk, g_gnd.rgb * .55 + vec3(.012, .018, .008), lo), m.rgb, m.a);
	cs = g_cloud(p); vec3 am = g_amb(vec3(0., 1., 0.)) * .9; float al = 1. - exp(-dep * turb * 1.9); vec3 body = mix(wt, wd, smoothstep(.15, 2.2, dep) * (1. - min(turb * .34, .7)));
    // 浅溪越远，水底的卵石越难分辨。河沿的水色仍平滑过渡到泥地。
    if (vB < .5) {
        float shallow = (1. - smoothstep(.3, .9, dep)) * smoothstep(.015, .13, dep);
        al = max(al, shallow * mix(.50, .77, smoothstep(7., 100., D)));
        body = mix(body, vec3(.042, .090, .114), shallow * .58);
    } else if (paddy) {
        al = .39;
        body = mix(wt, vec3(.085, .073, .042), .68);
    }
	// 白沫：贴岸、浅滩急流、海浪
	float fn = textureLod(g_noise, p / 2.4 - fl * t * .10 * sp, 0.).g * .6 + textureLod(g_noise, p / .9 + fl * t * .05, 0.).r * .4, fo = smoothstep(.10, .0, dep) * .42 * smoothstep(.40, .62, fn); if (vB < .5) fo += smoothstep(.62, .80, fn) * smoothstep(.62, .18, dep) * (1. - vA.z * .6) * .55;
	if (vB > 1.5 && !paddy) { float w = sin(dep * 3.4 + t * .75 + textureLod(g_noise, p / 43., 0.).r * 5.); fo += smoothstep(.55, .98, w) * smoothstep(1.5, .05, dep) * smoothstep(.34, .60, fn) * .95; fo += smoothstep(.72, .86, textureLod(g_noise, p / 31. + t * .008, 0.).g * .6 + fn * .4) * .22 * near; }
	if (vB < .5) fo *= .46 * (1. - smoothstep(18., 102., D));
    if (paddy) fo = 0.;
    fo = clamp(fo + rf * (.35 + .65 * smoothstep(.35, .62, fn)), 0., .92); float ed = (vB < .5 ? 1. - smoothstep(720., 860., max(abs(p.x), abs(p.y))) : 1.) * smoothstep(-.02, .05, dep) * cover, a = mix(al * (1. - F) + F, 1., fo) * ed; vec3 fc = vec3(.78, .80, .80), bt = mix(body * al * (1. - F), fc, fo) * ed, hz, ex; g_fog(vP, cam, hz, ex);
	EMISSION = (bt * am + sk * F * (1. - fo) * ed) * ex + hz * a; lb = bt * ex; lg = F * 2.2 * (1. - fo) * ed; NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ALBEDO = vec3(1.); ROUGHNESS = 1.; SPECULAR = 0.; ALPHA = a;
}
void light() {
	vec3 S = LIGHT_COLOR / 2.9 * ATTENUATION; if (LIGHT_IS_DIRECTIONAL) S *= cs; vec3 L = (INV_VIEW_MATRIX * vec4(LIGHT, 0.)).xyz, H = normalize(LIGHT + VIEW); float h = max(dot(NORMAL, H), 0.); DIFFUSE_LIGHT += lb * S * max(L.y, 0.) * .42; SPECULAR_LIGHT += S * (pow(h, 420.) * 7. + pow(h, 60.) * .18) * lg;
}
