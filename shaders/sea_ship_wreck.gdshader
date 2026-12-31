shader_type spatial;
render_mode cull_disabled;
// 漂在水上的残骸和救生艇。顶点色是底色，A 是粗糙度；INSTANCE_CUSTOM = 随机数、烧焦几成、泡过水没有
#include "res://shaders/shade.gdshaderinc"
varying flat vec3 vk; varying vec3 vp;
void vertex() { vk = INSTANCE_CUSTOM.xyz; vp = VERTEX * vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz)); }
void fragment() {
	float n = texture(g_noise, vp.xz * vec2(1.7, .12) + vk.x * 7.).r, m = texture(g_noise, vp.zy * .9 + vp.xx + vk.x).r;
	vec3 c = COLOR.rgb * (.72 + .56 * n) * (.8 + .4 * vk.x); float wet = vk.z * smoothstep(.25, -.1, (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).y - .15 * m); float ch = smoothstep(.35, .8, vk.y * (.55 + .9 * m)); c = mix(c, vec3(.014, .012, .011), ch); c *= 1. - .45 * max(wet, vk.z * .35);
	ALBEDO = c; ROUGHNESS = mix(COLOR.a, .32, max(wet, vk.z * .3)); if (!FRONT_FACING) NORMAL = -NORMAL; SHADE
}
