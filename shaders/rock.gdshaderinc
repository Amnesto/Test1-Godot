// 石头。实例自带：随机数、半径、长没长青苔的地方（0..1）、无。贴图三个方向投影，近处再叠一层细的
render_mode skip_vertex_transform, specular_schlick_ggx;
#ifdef ENVG
#include "res://shaders/globals.gdshaderinc"
#else
#include "res://shaders/tree_env.gdshaderinc"
#endif
uniform sampler2D tc : source_color, filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2D tn : filter_linear_mipmap_anisotropic, repeat_enable; uniform vec3 mean; uniform vec3 stone; uniform float snow;
varying vec3 vW; varying vec3 vN; varying vec3 vL; varying flat vec2 vR; varying float vA;
void vertex() { vR = INSTANCE_CUSTOM.xy; vL = VERTEX * vR.y; vW = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; vN = normalize(mat3(MODEL_MATRIX) * NORMAL); vA = COLOR.r; VERTEX = (VIEW_MATRIX * vec4(vW, 1.)).xyz; NORMAL = mat3(VIEW_MATRIX) * vN; }
vec3 tri(sampler2D t, vec3 p, vec3 b) { return texture(t, p.zy).rgb * b.x + texture(t, p.xz).rgb * b.y + texture(t, p.xy).rgb * b.z; }
// 三向法线：每个方向的起伏加回自己的平面里
vec3 trn(vec3 p, vec3 b, float k) { vec2 x = texture(tn, p.zy).xy * 2. - 1., y = texture(tn, p.xz).xy * 2. - 1., z = texture(tn, p.xy).xy * 2. - 1.; return (vec3(0., x.y, x.x) * b.x + vec3(y.x, 0., y.y) * b.y + vec3(z.x, z.y, 0.) * b.z) * k; }
void fragment() {
	float d = length(VERTEX), k = 1. - smoothstep(9., 28., d); vec3 N = normalize(vN), b = pow(abs(N), vec3(4.)); b /= b.x + b.y + b.z; vec3 p = vW / 2.1 + vR.x * 7.; vec3 a = tri(tc, p, b) / mean; float l = dot(a, vec3(.333)); a = mix(vec3(l), a, .55); vec3 n = trn(p, b, 1.05); if (k > 0.) { vec3 q = p.yzx * 4.3; float e = dot(tri(tc, q, b) / mean, vec3(.333)); a *= mix(1., .55 + .45 * e, k); n += trn(p * 4.3 + .37, b, .55 * k); }
	N = normalize(N + n); vec3 g = texture(g_noise, vW.xz / 3.).rgb, g2 = texture(g_noise, vW.xz / .7 + vW.y * .9).rgb; float base = smoothstep(.0, .30, vL.y / max(vR.y, .1) + .28); a *= stone * (.72 + .4 * vR.x) * (.80 + .40 * texture(g_noise, vec2(vL.y * .9 + g.r * .12, vR.x)).g); // 一层层的颜色深浅
	float s = max(snow, g_snow * .85), ms = smoothstep(.45, .85, N.y * .8 + (g.g - .5) * 1.1 + (g2.r - .5) * .5 + (1. - base) * .25); a = mix(a, vec3(.085, .095, .035) * (.6 + .8 * g2.g), ms * .72 * (1. - s)); a = mix(a, vec3(.26, .25, .17) * (.7 + .5 * l), smoothstep(.66, .74, g2.b) * smoothstep(-.2, .4, N.y) * .45 * (1. - s)); // 青苔、地衣
	a = mix(a, vec3(.68, .71, .77), smoothstep(.40, .70, N.y + (g2.r - .5) * .3) * s); a *= (1. - .28 * g_wet) * .66; float ao = clamp(vA * mix(.55, 1., base), 0., 1.) * clamp(.62 + .42 * l, .5, 1.);
	FOG = g_haze(vW, CAMERA_POSITION_WORLD, a); ALBEDO = a; NORMAL = mat3(VIEW_MATRIX) * N; ROUGHNESS = mix(.88, .45, g_wet); SPECULAR = .3; IRRADIANCE = vec4(g_amb(N) * ao, 1.); LIGHT_VERTEX = VERTEX + NORMAL * .04;
}
void light() { float s = ATTENUATION, nl = max(dot(NORMAL, LIGHT), 0.); if (LIGHT_IS_DIRECTIONAL) s *= g_cloud(vW.xz); vec3 L = LIGHT_COLOR / PI * s; DIFFUSE_LIGHT += L * nl; float h = max(dot(NORMAL, normalize(VIEW + LIGHT)), 0.), e = mix(18., 90., g_wet); SPECULAR_LIGHT += L * nl * pow(h, e) * mix(.03, .22, g_wet); }
