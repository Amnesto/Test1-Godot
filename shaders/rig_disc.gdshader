shader_type spatial;
// 转起来的桨：INSTANCE_CUSTOM = 浓淡、桨叶数、转角、0 螺旋桨 1 旋翼
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_disabled;
#define SHADE_FOG_ONLY
#include "res://shaders/shade.gdshaderinc"
varying flat vec4 vi; varying vec2 q;
void vertex() { vi = INSTANCE_CUSTOM; q = VERTEX.xy; }
void fragment() {
	float r = length(q), a = atan(q.y, q.x), n = max(2., vi.y), w = fwidth(r); float sm = .5 + .5 * cos(a * n - vi.z * n), k = mix(.55 + .45 * sm, .35 + .65 * pow(sm, 6.), vi.w), hub = mix(1.6, 1.15, smoothstep(.1, .6, r)), tip = smoothstep(.93, .955, r) * step(r, 1.);
	ALBEDO = mix(vec3(.035, .034, .032), vec3(.36, .22, .03), tip * (1. - vi.w * .5)); ROUGHNESS = .6; ALPHA = clamp(vi.x * k * hub * (1. - smoothstep(1. - w * 1.5, 1., r)) * smoothstep(.03, .09, r), 0., .85); SHADE
}