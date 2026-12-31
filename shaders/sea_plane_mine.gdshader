shader_type spatial;
// 水雷的球壳、深弹的铁桶：INSTANCE_CUSTOM = 0 水雷 1 深弹、随机数
#include "res://shaders/shade.gdshaderinc"
varying flat vec2 vk; varying vec3 vp;
void vertex() { vk = INSTANCE_CUSTOM.xy; vp = VERTEX; }
void fragment() {
	float n = texture(g_noise, vp.xy * 1.3 + vp.zx + vk.y).r, r = smoothstep(.5, .75, n); vec3 c = mix(vec3(.030, .032, .034), vec3(.060, .062, .060), vk.x);
	c = mix(c, vec3(.12, .05, .022), r * .7); c = mix(c, vec3(.05, .075, .035), (1. - vk.x) * smoothstep(.45, .7, n) * smoothstep(-.1, .5, vp.y) * .5);
	ALBEDO = c; ROUGHNESS = .6; METALLIC = .2; SHADE
}
