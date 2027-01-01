// 成行的庄稼和芦苇，一株一个实例，真叶子真秆。矩阵里装的数同 grass，种类那格是 踩倒*15 + 垄向*16，留几成那格是离镜头多远
// 顶点颜色：rgb 开方存的底色，a 1 叶子（颜色乘在地块颜色上）0 秆、穗、桩子（自己的颜色）。UV：横 −1..1 竖 0..1，叶子从基部到尖
render_mode skip_vertex_transform, cull_disabled, specular_schlick_ggx;
#ifdef ENVG
#include "res://shaders/globals.gdshaderinc"
#else
#include "res://shaders/tree_env.gdshaderinc"
#endif
uniform float soft; // 多软：风里晃多少
// Leaf / Tube 每个图元的底色和种类相同。MSAA 在细叶轮廓外取插值时，不能让它们和高度一起外推。
varying flat vec3 vC;
varying flat vec2 vP; // 种类、距离
varying vec2 vShade; // 高度明暗、积雪
varying vec3 vW;
void vertex() {
	vec3 mc = vec3(MODEL_MATRIX[0].x, MODEL_MATRIX[1].x, MODEL_MATRIX[2].x), p = MODEL_MATRIX[3].xyz; float h = MODEL_MATRIX[0].y, d = MODEL_MATRIX[1].z, sd = MODEL_MATRIX[2].z; vec2 sl = vec2(MODEL_MATRIX[1].y, MODEL_MATRIX[2].y); int pk = int(MODEL_MATRIX[0].z); float lay = smoothstep(.12, .7, float(pk & 15) / 15.);
	float a = fract(sd * 37.7) * 6.2832, ca = cos(a), sa = sin(a), y = VERTEX.y; vec3 q = VERTEX, n = NORMAL; q.xz = mat2(vec2(ca, sa), vec2(-sa, ca)) * q.xz; n.xz = mat2(vec2(ca, sa), vec2(-sa, ca)) * n.xz; q *= h; float lf = COLOR.a;
	float wk = clamp(length(g_wind.xz) / 2.3, .3, 3.2), wi = (textureLod(g_noise, p.xz / 70. - g_time * g_wind.xz * .016, 0.).r - .5) * .55 + .12 * sin(g_time * 1.9 + p.x * .7 + sd * 40.) + (wk - 1.) * .08; vec2 wd = normalize(g_wind.xz + vec2(1e-3, 0.)); q.xz += wd * wi * wk * y * y * h * soft * (1. - lay); q += vec3(sin(g_time * 3.3 + UV.y * 2. + sd * 90. + q.x * 9.), sin(g_time * 2.6 + sd * 50. + q.z * 9.), 0.) * step(.5, lf) * UV.y * .014 * h * wk * (1. - lay);
	{ float b = fract(sd * 91.3) * 6.2832; vec2 e = vec2(cos(b), sin(b)); float t = lay * 1.42 * (.85 + .15 * fract(sd * 13.)), c = cos(t), s = sin(t), u = dot(q.xz, e); vec3 z = vec3(e.x, 0., e.y), o = q - z * u - vec3(0., q.y, 0.); q = o + z * (u * c + q.y * s) + vec3(0., (q.y * c - u * s) * (1. - .5 * lay) + lay * .05, 0.); float m = dot(n, z); n = n - z * m - vec3(0., n.y, 0.) + z * (m * c + n.y * s) + vec3(0., n.y * c - m * s, 0.); }
	vec3 W = p + q; W.y += dot(q.xz, sl) - .02; vec3 c = COLOR.rgb * COLOR.rgb; c = lf > .5 ? mc * c * 4. : c; float up = smoothstep(.0, .9, y);
	vShade = vec2(up, step(.3, abs(n.y)) * up);
	vW = W; vC = c; vP = vec2(lf, d); VERTEX = (VIEW_MATRIX * vec4(W, 1.)).xyz; NORMAL = mat3(VIEW_MATRIX) * n;
}
varying vec4 vF; // 朝向、遮挡
vec3 crop_unit(vec3 v, vec3 backup) {
	float d = dot(v, v);
	return d > 1e-10 && d < 1e10 ? v * inversesqrt(d) : backup;
}
void fragment() {
	vec2 shade = clamp(vShade, vec2(0.), vec2(1.));
	vec2 uv = clamp(UV, vec2(-1., 0.), vec2(1.));
	vec3 al = mix(vC * mix(.50, 1.12, shade.x), vec3(.62, .66, .72), max(g_snow * .8 - .2, 0.) * shade.y) * (1. - .18 * g_wet);
	vec3 F = crop_unit(NORMAL, VIEW); if (dot(F, VIEW) < 0.) F = -F; vF = vec4(F, mix(.35, 1., shade.x)); vec3 up = (VIEW_MATRIX * vec4(0., 1., 0., 0.)).xyz; float k = 1. - smoothstep(8., 40., vP.y); if (vP.x > .5) { al *= 1. + k * (.28 * (1. - smoothstep(0., .12, abs(uv.x))) - .10 * sin(uv.x * 34.)); al *= mix(1., mix(1.12, .82, smoothstep(.2, 1., uv.y)), k); }
	else if (vP.x > .1) { vec2 g = vec2(uv.x * 9., uv.y * 27.); g.x += .5 * mod(floor(g.y), 2.) + uv.y * 1.7; vec2 i = floor(g); g = fract(g) - .5 - (vec2(fract(sin(dot(i, vec2(12.99, 78.2))) * 437.5), fract(sin(dot(i, vec2(39.3, 11.1))) * 437.5)) - .5) * .35; al *= mix(.62, .22 + 1.0 * (1. - smoothstep(.18, .62, length(g))) * (.7 + .6 * fract(sin(dot(i, vec2(7.7, 31.))) * 437.5)), k); } // 穗上一粒粒的
	vec3 N = crop_unit(F + up * (vP.x > .5 ? .55 : .15), F), wn = mat3(INV_VIEW_MATRIX) * N; al = mix(vec3(dot(al, vec3(.3, .55, .15))), al, .92) * .84; FOG = g_haze(vW, CAMERA_POSITION_WORLD, al); ALBEDO = al; NORMAL = N; ROUGHNESS = .7; SPECULAR = .0; IRRADIANCE = vec4(g_amb(wn) * vF.w, 1.); LIGHT_VERTEX = VERTEX + (VIEW_MATRIX * vec4(g_sun.xyz, 0.)).xyz * .10;
}
void light() {
	float s = ATTENUATION, nl = dot(vF.xyz, LIGHT); if (LIGHT_IS_DIRECTIONAL) s *= g_cloud(vW.xz); vec3 L = LIGHT_COLOR / PI * s; float b = max(dot(-VIEW, LIGHT), 0.);
	DIFFUSE_LIGHT += L * (max(dot(NORMAL, LIGHT), 0.) * .85 + .10 + vP.x * vec3(1.30, 1.40, .50) * (max(-nl, 0.) * .45 + b * b * b * .35)) * mix(.55, 1., vF.w); float h = clamp(dot(vF.xyz, crop_unit(VIEW + LIGHT, vec3(0.))), 0., 1.); SPECULAR_LIGHT += L * vP.x * pow(h, 24.) * .05;
}
