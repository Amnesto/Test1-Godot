shader_type spatial;
render_mode skip_vertex_transform, cull_disabled;
// 鸟群，全在这里算：绕着圈飞、扇翅、滑翔。A 群号、圈上位置、随机数、大小；B 颜色、扇翅频率；C 圆心+半径；D 速度（带正负）
#define SHADE_BACK
#include "res://shaders/shade.gdshaderinc"
uniform float tm; varying flat vec3 vc; varying float vw;
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), f = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]); float sp = INSTANCE_CUSTOM.x, t = tm, k = A.x, h = A.z, aw = UV.x;
	float R = f.w * (.86 + .30 * h), a = t * sp / f.w + A.y * 6.2832, e = t * .11 + k * 2.1, z = .55 + .35 * sin(e); vec3 c = f.xyz + vec3(cos(a) * R, sin(t * .31 + h * 17.) * 3. + h * 9. + sin(a * 2. + k) * f.w * .06, sin(a) * R * z);
	vec3 d = normalize(vec3(-sin(a) * R, 0., cos(a) * R * z)) * sign(sp), s = normalize(cross(vec3(0., 1., 0.), d)), S = normalize(s - vec3(0., 1., 0.) * .35 * sign(sp)), U = normalize(cross(d, S));
	float gl = smoothstep(.15, .65, sin(t * .37 + h * 31.)), G = mix(.62, .05, B.w < 1. ? .92 : gl), w = sin(t * B.w * 6.2832 + h * 40.); vec3 p = VERTEX; p.y += aw * aw * (w * G * .55 + .07) + aw * w * G * .18; p.x *= 1. - abs(w) * G * .22 * aw; p *= A.w * (1. + length(c - CAMERA_POSITION_WORLD) * .0011);
	vec3 P = c + S * p.x + U * p.y + d * p.z; NORMAL = normalize((VIEW_MATRIX * vec4(normalize(U - S * sign(VERTEX.x) * aw * w * G * .8), 0.)).xyz); VERTEX = (VIEW_MATRIX * vec4(P, 1.)).xyz; vc = B.rgb * (aw > 1.05 ? .55 : 1.);
}
void fragment() { vec3 n = normalize(NORMAL); NORMAL = dot(n, VIEW) < 0. ? -n : n; ALBEDO = vc; ROUGHNESS = .8; SPECULAR = .3; BACKLIGHT = vc * .3; SHADE }