shader_type spatial;
render_mode skip_vertex_transform, cull_disabled;
// 海上飞着、浮着的小东西：弹、箭、鱼雷、水雷、导弹、飞机。A 位置+缩放；B 朝向+滚转；C 颜色乘数、远处怎么留得住：正的只加粗（箭），负的整个放大到至少占这么大的角（弹）；D 只画哪几段（0 全部）、发光、金属感、随机数
// 顶点色存的是开方值；a 是金属感
#include "res://shaders/shade.gdshaderinc"
varying flat vec4 vk; varying vec3 vc; varying float vm;
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), C = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]);
	vec3 cam = CAMERA_POSITION_WORLD, f = normalize(B.xyz), s = normalize(cross(vec3(0., 1., .02), f)), u = cross(f, s); float c = cos(B.w), q = sin(B.w), D = length(cam - A.xyz); vec3 S = s * c + u * q, U = u * c - s * q;
	vec3 l = VERTEX * A.w, n = NORMAL; if (C.w < 0.) l *= max(1., D * -C.w / A.w); else l.xy *= 1. + D * C.w;
	vec3 w = A.xyz + S * l.x + U * l.y + f * l.z; VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz; NORMAL = normalize((VIEW_MATRIX * vec4(S * n.x + U * n.y + f * n.z, 0.)).xyz);
	vc = COLOR.rgb * COLOR.rgb * C.rgb; vm = COLOR.a; vk = INSTANCE_CUSTOM;
}
void fragment() {
	vec3 n = normalize(NORMAL); NORMAL = dot(n, VIEW) < 0. ? -n : n; ALBEDO = vc; METALLIC = vm * .75; ROUGHNESS = mix(.82, .42, vm); SPECULAR = .4; EMISSION = vc * vk.y; SHADE
}