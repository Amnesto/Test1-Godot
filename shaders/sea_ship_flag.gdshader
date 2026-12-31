shader_type spatial;
render_mode cull_disabled, skip_vertex_transform;
// 船上的旗：MODEL_MATRIX 只有位置，第一根轴是 (长, 高, 朝哪边飘)，第二根是 (随机数, 风力 0..1, 破了几成)，第三根是升旗绳往哪边斜（每高一米水平走几米，竖着的是 0）
#define SHADE_BACK
#include "res://shaders/shade.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable; uniform float zi = 0.; varying float vT;
vec3 f(vec2 q, vec3 a, vec3 b, vec3 l) {
	float t = g_time * 3.4 + b.x * 20., L = a.x, h = a.y, x = q.x; vec3 d = vec3(sin(a.z), 0., cos(a.z)), s = vec3(d.z, 0., -d.x); float dr = mix(.95, .22, b.y) * (1. + .25 * sin(g_time * .6 + b.x * 9.)); vec3 e = normalize(d - vec3(0., dr, 0.));
	float w = (sin(x * L * 1.15 - t + q.y * 1.4) * .10 + sin(x * L * 2.3 - t * 1.6 + q.y * 2.6) * .035) * min(1., x * 3.) * min(L, 8.) * mix(.45, 1., b.y); return (vec3(0., 1., 0.) + l) * q.y * h + e * x * L + s * w - vec3(0., x * x * h * .35 * (1. - b.y), 0.);
}
void vertex() {
	vec3 a = MODEL_MATRIX[0].xyz, b = MODEL_MATRIX[1].xyz, l = MODEL_MATRIX[2].xyz, o = MODEL_MATRIX[3].xyz; vec2 q = VERTEX.xy; vec3 p = f(q, a, b, l), u = f(q + vec2(.02, 0.), a, b, l) - p, v = f(q + vec2(0., .05), a, b, l) - p; vec3 n = normalize(cross(u, v)); vT = b.z;
	VERTEX = (VIEW_MATRIX * vec4(o + p, 1.)).xyz; NORMAL = mat3(VIEW_MATRIX) * n; POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.); UV = vec2(q.x, .5 - q.y);
}
void fragment() {
	vec2 u = UV; if (!FRONT_FACING) { NORMAL = -NORMAL; if (u.x > .04 && u.x < zi - .04) u.x = zi - u.x; }
	vec4 q = texture(tex, u); if (q.a < .5) discard; if (vT > .01 && texture(g_noise, UV * vec2(.7, .5) + vT * 3.).r + UV.x * .25 > 1.15 - vT * .5) discard; vec3 c = q.rgb * .85; ALBEDO = c; ROUGHNESS = .9; SPECULAR = .2; BACKLIGHT = c * .5;
	SHADE
}
