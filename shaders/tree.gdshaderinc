// 树、灌木。WOOD 枝干；LEAF 叶片，NEAR 带细法线；IMP 替身，SHADE 只投影
// 实例自带的四个数：随机数、换档（1 全画，0..1 渐入，负数是互补的那一半）、掉了几成叶子（正数是烧的，还会焦黑；负数是炸掉的）、倒在地上的程度
#ifdef WOOD
render_mode skip_vertex_transform, specular_schlick_ggx;
#elif defined(SHADE)
render_mode skip_vertex_transform, cull_disabled, unshaded;
#else
render_mode skip_vertex_transform, cull_disabled, alpha_to_coverage;
#endif
#ifdef ENVG
#include "res://shaders/globals.gdshaderinc"
#else
#include "res://shaders/tree_env.gdshaderinc"
#endif
uniform float tall; uniform bool pine; uniform vec3 tint; uniform float snow; uniform sampler2D bark : source_color, filter_linear_mipmap_anisotropic, repeat_enable; uniform vec4 bkc; uniform vec2 ring;
uniform sampler2D leaf : source_color, filter_linear_mipmap, repeat_disable; uniform sampler2D leafn : filter_linear_mipmap, repeat_disable; uniform vec4 bd; /* 中心高 半宽 半高 一边几格 */ uniform float rad;
uniform sampler2D imc : filter_linear_mipmap, repeat_disable; uniform sampler2D imn : filter_linear_mipmap, repeat_disable;
varying flat vec4 vI; varying vec3 vW;
float ign(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(.06711056, .00583715)))); }
bool gone(vec2 f, float k) { float g = ign(f); return k >= 0. ? g >= k : g < -k; }
vec3 powder(vec3 al, vec3 w, float up, float v) {
	float s = max(snow, g_snow * .8);
	if (s <= 0.) return al;
	// 同一枝的上面接雪。去掉随树冠高度变化的硬分界，阴面留出底色。
	float clouds = texture(g_noise, w.xz * .07 + vec2(w.y * .21, vI.x)).r;
	float q = texture(g_noise, w.zx * .29 + w.y * .53).g;
	float cover = smoothstep(.41, .66, clouds * .41 + q * .59 + (vI.x - .5) * .08 + up * .04);
	return mix(al, vec3(.70, .74, .80) * (.54 + .38 * v), s * cover * (.77 + .23 * smoothstep(-.45, .35, up)));
}
vec3 night_tint(vec3 al) { return mix(al, vec3(dot(al, vec3(.30, .59, .11))), g_night * .86); }
vec3 sway(vec3 o, float y, float id, float t) { // 树身随风弯，单位米
	float h = max(y, 0.) / tall, w = textureLod(g_noise, o.xz / 90. + t * .03, 0.).r - .5, g = sin(t * 1.4 + id * 40. + y * .35), b = h * sqrt(h) * min(tall, 12.) * .022, k = clamp(length(g_wind.xz) / 2.3, .3, 4.); vec2 d = normalize(g_wind.xz + vec2(1e-3, 0.)); return vec3(d.x, 0., d.y) * (w * 2.2 + g * .35 + (k - 1.) * .25) * b * k;
}

// 冠自己挡自己：背着太阳的那一侧只剩几成光。远处影子图太粗，挡不出来。e 是离冠中心多远（冠的边上是 1），q 让边界参差；d 离镜头多远，远了叶片之间的小影子看不见，整体压暗补上
float crown(vec3 e, float q, float d) {
	float sun = dot(e, g_sun.xyz) + q;
	if (tall < 4.) return mix(.72, 1., smoothstep(-.72, .2, sun));
	float far_k = smoothstep(55., 240., d);
	float outside = smoothstep(-.48, .42, sun + e.y * .15);
	return mix(.37 - .17 * far_k, 1., outside) * mix(1., .84, far_k);
}

#if !defined(IMP)
varying float vT; varying vec3 vE;
void vertex() {
	vI = INSTANCE_CUSTOM; vec3 o = MODEL_MATRIX[3].xyz; float s = length(MODEL_MATRIX[1].xyz); vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz, n = normalize(mat3(MODEL_MATRIX) * NORMAL); float still = 1. - vI.w; w += sway(o, VERTEX.y, vI.x, g_time) * still;
#ifdef LEAF
	{ float f = COLOR.b * (.021 + .008 * length(g_wind.xz)) * min(tall * .25, 1.) * still; w += vec3(sin(g_time * 3.1 + COLOR.g * 31. + vI.x * 9.), sin(g_time * 2.7 + COLOR.g * 57.) * .7, sin(g_time * 3.7 + COLOR.g * 17.)) * f; if (vI.z != 0. && COLOR.g < abs(vI.z) * 1.3 - .15) w = o; } // 烧掉、震掉的叶片缩成一点
#endif
	vE = mat3(MODEL_MATRIX) * (VERTEX - vec3(0., bd.x, 0.)) / s / bd.yzy; vW = w; vT = s; VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz; NORMAL = mat3(VIEW_MATRIX) * n;
}
#endif

#ifdef WOOD
void fragment() {
	if (vI.y < 1. && gone(FRAGCOORD.xy, vI.y)) discard;
	vec3 b = texture(bark, UV).rgb, b2 = texture(bark, UV * vec2(2., .37) + .31).rgb; float l = dot(b, vec3(.3, .55, .15)), l2 = dot(b2, vec3(.3, .55, .15)); vec3 al = b * .55 * (.6 + 3.2 * l2); al = mix(al, bkc.rgb * (.42 + 4. * l), bkc.a); if (COLOR.a > .5) al = vec3(.36, .27, .155) * (.55 + 1.3 * l); // 断口的白茬
	if (pine) al = mix(dot(al, vec3(.34, .51, .15)) * vec3(.88, .80, .70), al, smoothstep(-.22, .48, vE.y));
	if (ring.x > 0.) { float q = fract(UV.y * ring.x); al *= 1. - ring.y * (1. - smoothstep(0., .12, q) + .5 * smoothstep(.9, 1., q)); }
	vec3 N = normalize(NORMAL); float d = length(VERTEX), k = 1. - smoothstep(12., 45., d);
	if (k > 0.) { vec3 a_ = dFdx(VERTEX), b_ = dFdy(VERTEX), r = cross(b_, N), q = cross(N, a_); float e = dot(a_, r), h = l * .030 * k; vec3 g = sign(e) * (dFdx(h) * r + dFdy(h) * q); vec3 v = abs(e) * N - g; if (dot(v, v) > 1e-18) N = normalize(mix(N, normalize(v), .85)); } // 边缘像素的导数会是零，不查就出坏点
	vec3 wn = mat3(INV_VIEW_MATRIX) * N; float sn = max(snow, g_snow * .8); al = mix(al, vec3(.70, .74, .80), sn * smoothstep(.43, .88, wn.y + (l - .18) * .38)); al *= mix(1., .16, max(vI.z, 0.)); al *= 1. - .3 * g_wet;
	FOG = g_haze(vW, CAMERA_POSITION_WORLD, al); ALBEDO = al; NORMAL = N; ROUGHNESS = .92; SPECULAR = .2; AO = .22 + .78 * clamp(COLOR.r, 0., 1.); IRRADIANCE = vec4(g_amb(wn) + g_gnd.rgb * .12, 1.);
}
void light() { float s = ATTENUATION; if (LIGHT_IS_DIRECTIONAL) s *= g_cloud(vW.xz); DIFFUSE_LIGHT += LIGHT_COLOR / PI * s * max(dot(NORMAL, LIGHT), 0.); }

#else
varying float vA; varying float vH; // 直射光剩几成；叶片厚薄
#if defined(LEAF)
void fragment() {
	if (vI.y < 1. && gone(FRAGCOORD.xy, vI.y)) discard;
	vec4 t = texture(leaf, UV, -.6); vec3 N = normalize(NORMAL); if (!FRONT_FACING) N = -N; vec3 n0 = N; vec4 m = texture(leafn, UV);
#ifdef NEAR
	float k = 1. - smoothstep(60., 160., length(VERTEX)); if (k > 0.) { vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 q1 = cross(p2, N), q2 = cross(N, p1), T = q1 * u1.x + q2 * u2.x, B = q1 * u1.y + q2 * u2.y; float iv = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-12)); vec2 e = (m.xy * 2. - 1.) * 1.25; N = normalize(mix(N, normalize(T * iv * e.x + B * iv * e.y + N * sqrt(max(.05, 1. - dot(e, e)))), k * .9)); }
#endif
	// 细枝与叶片的边缘采样可能外推。亮度、遮挡和叶色只取顶点色合法范围。
	vec4 leaf_color = clamp(COLOR, vec4(0.), vec4(1.));
	vec3 al = t.rgb * tint * (.80 + .40 * leaf_color.g); if (leaf_color.a < .5) al = mix(al, dot(al, vec3(.33)) * vec3(2.1, 1.45, .80), .85); vec3 w0 = mat3(INV_VIEW_MATRIX) * n0; al = powder(al, vW, (mat3(INV_VIEW_MATRIX) * N).y, leaf_color.r); al = mix(al, vec3(.020, .017, .014), smoothstep(0., .8, vI.z)); al = night_tint(al) * (1. - .22 * g_wet);
	FOG = g_haze(vW, CAMERA_POSITION_WORLD, al); ALBEDO = al; NORMAL = N; ROUGHNESS = .8; SPECULAR = .0; vA = crown(vE, (leaf_color.g - .5) * .5, length(VERTEX)); vH = m.z; LIGHT_VERTEX = VERTEX + n0 * .12 + mat3(VIEW_MATRIX) * g_sun.xyz * .18; IRRADIANCE = vec4(g_amb(mat3(INV_VIEW_MATRIX) * N) * .55 + g_amb(w0) * .45, 1.); AO = min(1., (tall < 4. ? .60 : .45) + .80 * leaf_color.r);
	ALPHA = clamp((t.a - .46) / max(fwidth(t.a), .02) + .5, 0., 1.); ALPHA_SCISSOR_THRESHOLD = .04; // 边缘锐化到一个像素宽再交给多重采样，远处才不会变稀
}
#else
// ---- 替身 ----
varying vec2 vU0; varying vec2 vU1; varying vec2 vU2; varying flat vec2 f0; varying flat vec2 f1; varying flat vec2 f2; varying flat vec3 vB; varying flat vec2 p0; varying flat vec2 p1; varying flat vec2 p2; varying flat vec4 vR; varying flat vec3 vL; varying flat vec3 vO;
vec3 octD(vec2 e) { vec2 f = e * 2. - 1., t = vec2(f.x + f.y, f.x - f.y) * .5; return normalize(vec3(t.x, 1. - abs(t.x) - abs(t.y), t.y)); }
vec2 octE(vec3 d) { vec2 t = d.xz / (abs(d.x) + abs(d.y) + abs(d.z)); return vec2(t.x + t.y, t.x - t.y) * .5 + .5; }
void ax(vec3 d, out vec3 r, out vec3 u) { r = d.y > .9995 ? vec3(1., 0., 0.) : normalize(vec3(d.z, 0., -d.x)); u = cross(d, r); }
void pj(vec3 q, vec3 l, vec2 f, out vec2 uv, out vec2 pa) { vec3 r, u; ax(octD(f / (bd.w - 1.)), r, u); uv = vec2(dot(q, r) / bd.y, dot(q, u) / bd.z) * .5 + .5; pa = vec2(dot(l, r) / bd.y, dot(l, u) / bd.z) * .5 * rad; }
void vertex() {
	vI = INSTANCE_CUSTOM; mat3 M = mat3(MODEL_MATRIX); float S = length(M[1]); M /= S; vec3 C = MODEL_MATRIX[3].xyz + M[1] * (bd.x * S - .05);
#ifdef SHADE
	vec3 v = INV_VIEW_MATRIX[2].xyz;
#else
	vec3 v = normalize(CAMERA_POSITION_WORLD - C);
#endif
	vec3 l = v * M; l.y = max(l.y, .012); l = normalize(l); vec3 r, u; ax(l, r, u); vec3 q = r * VERTEX.x * bd.y + u * VERTEX.y * bd.z; vec3 w = C + M * (q * S) + sway(MODEL_MATRIX[3].xyz, VERTEX.y * bd.z + bd.x, vI.x, g_time);
#ifdef SHADE
	w -= v * S * rad * (tall < 4. ? .035 : .25); // 投影的平面往背光面退，冠上才不会横着一道笔直的明暗线
#endif
	vec2 e = clamp(octE(l), 0., .99999) * (bd.w - 1.), f = min(floor(e), bd.w - 2.), k = e - f; vec2 g = f; if (k.x > k.y) { g.x += 1.; vB = vec3(1. - k.x, k.x - k.y, k.y); } else { g.y += 1.; vB = vec3(1. - k.y, k.y - k.x, k.x); }
	f0 = f; f1 = g; f2 = f + 1.; vec2 a_, b_; pj(q, l, f, a_, b_); vU0 = a_; p0 = b_; pj(q, l, g, a_, b_); vU1 = a_; p1 = b_; pj(q, l, f + 1., a_, b_); vU2 = a_; p2 = b_; vR = vec4(M[0].x, M[0].z, S * rad, 0.); vL = M * l; vO = C; vW = w; VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz; NORMAL = vec3(0., 0., 1.);
}
vec4 im(sampler2D t, vec2 u, vec2 f, vec2 dx, vec2 dy) { return textureGrad(t, (f + clamp(u, .004, .996)) / bd.w, dx, dy); }
void fragment() {
	vec2 dx = dFdx(vU0) * .78 / bd.w, dy = dFdy(vU0) * .78 / bd.w;
	// 贴图里记着每一点离中心面多远：顺着视线挪一挪，三个角度就能对上，不重影
	vec4 a0 = im(imn, vU0, f0, dx, dy), a1 = im(imn, vU1, f1, dx, dy), a2 = im(imn, vU2, f2, dx, dy);
	vec4 q0 = im(imc, vU0, f0, dx, dy), q1 = im(imc, vU1, f1, dx, dy), q2 = im(imc, vU2, f2, dx, dy); vec2 z0 = vU0, z1 = vU1, z2 = vU2;
	if (q0.a > .1) z0 += p0 * (a0.a / q0.a * 2. - 1.); if (q1.a > .1) z1 += p1 * (a1.a / q1.a * 2. - 1.); if (q2.a > .1) z2 += p2 * (a2.a / q2.a * 2. - 1.);
	vec4 c = im(imc, z0, f0, dx, dy) * vB.x + im(imc, z1, f1, dx, dy) * vB.y + im(imc, z2, f2, dx, dy) * vB.z; float a = c.a;
if (vI.z != 0.) a -= abs(vI.z) * (.15 + 1.1 * textureLod(g_noise, vW.xz * .13 + vW.y * .19 + vI.x, 0.).g);
#ifdef SHADE
	if (a < .44) discard;
#else
	if (vI.y < 1. && gone(FRAGCOORD.xy, vI.y)) discard;
	vec4 n4 = im(imn, z0, f0, dx, dy) * vB.x + im(imn, z1, f1, dx, dy) * vB.y + im(imn, z2, f2, dx, dy) * vB.z; float ia = 1. / max(c.a, .02); vec3 al = c.rgb * ia; al *= al; n4 *= ia; vec3 n = n4.xyz * 2. - 1.; float ao = min(length(n), 1.);
	vec3 N = normalize(vec3(vR.x * n.x - vR.y * n.z, n.y, vR.y * n.x + vR.x * n.z) + 1e-4); al *= tint * (.84 + .32 * fract(vI.x * 7.13)); al = powder(al, vW, N.y, ao); al = mix(al, vec3(.020, .017, .014), smoothstep(0., .8, vI.z)); al = night_tint(al) * (1. - .22 * g_wet);
	vec3 p = vW + vL * (clamp(n4.a, 0., 1.) * 2. - 1.) * vR.z; LIGHT_VERTEX = (VIEW_MATRIX * vec4(p + g_sun.xyz * .13, 1.)).xyz;
	FOG = g_haze(vW, CAMERA_POSITION_WORLD, al); ALBEDO = al; NORMAL = mat3(VIEW_MATRIX) * N; ROUGHNESS = .8; SPECULAR = 0.; vA = crown((p - vO) / vR.z * rad / bd.yzy, (c.g * ia - .45) * .5, length(VERTEX)); vH = .14 + .44 * ao; IRRADIANCE = vec4(g_amb(N), 1.); AO = min(1., (tall < 4. ? .57 : .37) + .85 * ao);
	ALPHA = clamp((a - .42) / max(fwidth(a), .02) + .5, 0., 1.); ALPHA_SCISSOR_THRESHOLD = .04;
#endif
}
#endif
#ifndef SHADE
void light() {
	float s = ATTENUATION, nl = dot(NORMAL, LIGHT); if (LIGHT_IS_DIRECTIONAL) s *= g_cloud(vW.xz); vec3 L = LIGHT_COLOR / PI * s * vA;
	float b = max(dot(-VIEW, LIGHT), 0.); DIFFUSE_LIGHT += L * (max(nl * .74 + .26, 0.) * 1.062 + mix(vec3(1.42, 1.50, .46), vec3(1.), g_night) * vH * (max(.30 - nl * .6, 0.) * .455 + b * b * b * .67));
#ifdef NEAR
	float h = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.); SPECULAR_LIGHT += L * vH * (pow(h, 20.) * .024 + pow(h, 80.) * .033);
#endif
}
#endif
#endif
