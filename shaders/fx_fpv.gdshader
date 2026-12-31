shader_type spatial;
render_mode skip_vertex_transform, cull_disabled, depth_draw_never;
// 一副桨叶一张圆盘，内圈看得到叶形，叶尖拖成半透明的弧。相邻电机反向转动。
#include "res://shaders/shade.gdshaderinc"

varying vec2 radial;
varying flat vec2 spin;

void vertex() {
	vec4 a = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]);
	vec4 b = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]);
	vec4 c = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]);
	radial = VERTEX.xy; spin = vec2(b.w, c.w);
	vec3 p = a.xyz + (b.xyz * radial.x + c.xyz * radial.y) * a.w;
	VERTEX = (VIEW_MATRIX * vec4(p, 1.0)).xyz;
	NORMAL = mat3(VIEW_MATRIX) * cross(c.xyz, b.xyz);
}
void fragment() {
	float r = length(radial);
	float w = clamp(fwidth(r), .003, .32);
	float blade = cos(3.0 * (atan(radial.y, radial.x + .00001) + spin.x + spin.y * .28 * r));
	float density = mix(.82, .32, smoothstep(.08, .89, r));
	float sweep = smoothstep(.22, .98, blade) * (1.0 - smoothstep(.05, .25, w));
	ALPHA = (density * (.45 + .85 * sweep)) * (1.0 - smoothstep(1.0 - w, 1.0, r));
	NORMAL = dot(NORMAL, VIEW) < 0.0 ? -NORMAL : NORMAL;
	ALBEDO = mix(vec3(.025, .03, .03), vec3(.37, .33, .18), smoothstep(.87, .93, r));
	ROUGHNESS = .67; SPECULAR = .27; SHADE
}
