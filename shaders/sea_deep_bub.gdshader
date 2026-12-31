shader_type spatial;
// 气泡：一片里一小团，越往上越散越大，到水面就没了。实例四行：出生点+时刻；寿命、多大、上浮快慢、随机数
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sea_deep.gdshaderinc"
varying vec2 vU; varying float vA; varying float vR; varying vec3 vT;
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]); float t = g_time - A.w, k = t / B.x; vU = VERTEX.xy; vR = B.w; vA = 0.;
	if (k <= 0. || k >= 1.) { VERTEX = vec3(0.); POSITION = vec4(2., 2., 2., 1.); }
	else { vec3 p = A.xyz + vec3(sin(t * 2.7 + B.w * 40.) * .14, B.z * t * (.7 + .3 * min(t, 1.)), cos(t * 2.3 + B.w * 60.) * .14) * vec3(1. + t * .35, 1., 1. + t * .35); float up = smoothstep(-.1, -.9, p.y), r = B.y * (1. + 1.9 * k); vec3 v = (VIEW_MATRIX * vec4(p, 1.)).xyz; float c = cos(B.w * 50. + t * .3), s = sin(B.w * 50. + t * .3); v.xy += mat2(vec2(c, s), vec2(-s, c)) * vU * r; float d = length(v); vA = (1. - k) * smoothstep(0., .06, k) * up * smoothstep(.2, .8, d); vT = deep_t(d); VERTEX = v; POSITION = PROJECTION_MATRIX * vec4(v, 1.); }
}
void fragment() {
	float l = length(vU); if (l > 1. || vA < .004) discard; vec2 q = vU * 3.4 + vR * 37., g = floor(q); float a = 0., hi = 0., w = fwidth(q.x); for (int j = -1; j < 2; j++) for (int i = -1; i < 2; i++) { vec2 c = g + vec2(float(i), float(j)); float r = fract(sin(dot(c, vec2(127.1, 311.7)) + vR) * 43758.5), r2 = fract(r * 91.7), R = .12 + .36 * r2 * r2; if (r < .3) continue; vec2 o = q - c - .5 - (vec2(fract(r * 17.3), fract(r * 41.9)) - .5) * .7; float d = length(o), e = smoothstep(R + w, R - w, d); a = max(a, e * (.18 + .82 * smoothstep(R * .55, R * .98, d))); hi += e * smoothstep(R * .42, .0, length(o - vec2(-.3, .38) * R)); }
	float fuzz = smoothstep(.12, .5, w); a = mix(a, .34, fuzz); a *= vA * smoothstep(1., .35, l); vec3 c = dw.rgb * vec3(6., 3.4, 3.) + .03 + hi * .5 * dw.g * 3.; ALBEDO = mix(dw.rgb * 1.1, c, vT) * a; ALPHA = a * mix(.75, .0, 1. - vT.g);
}
