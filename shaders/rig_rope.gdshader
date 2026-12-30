shader_type spatial;
// 套绳：矩阵的平移是一头，x 列是到另一头的位移；INSTANCE_CUSTOM = 垂多少、半径、是不是麻绳。远处最细也有一个像素左右
render_mode skip_vertex_transform, cull_disabled;
#include "res://shaders/shade.gdshaderinc"
varying flat float vk;
void vertex() {
	vec3 a = MODEL_MATRIX[3].xyz, d = MODEL_MATRIX[0].xyz; float t = VERTEX.z; vec3 f = normalize(d + vec3(0., 1e-5, 0.)), s = normalize(cross(f, vec3(0., 1., .001))), u = cross(s, f), c = a + d * t; c.y -= INSTANCE_CUSTOM.x * 4. * t * (1. - t);
	float w = max(INSTANCE_CUSTOM.y, length(CAMERA_POSITION_WORLD - c) * .0005); vec3 n = s * VERTEX.x + u * VERTEX.y; VERTEX = (VIEW_MATRIX * vec4(c + n * w, 1.)).xyz; NORMAL = mat3(VIEW_MATRIX) * n; vk = INSTANCE_CUSTOM.z;
}
void fragment() { ALBEDO = mix(vec3(.030, .022, .016), vec3(.17, .125, .072), vk); ROUGHNESS = .75; SPECULAR = .5; SHADE }