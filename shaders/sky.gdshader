shader_type sky;
// 天空照片 + 太阳月亮、霞光、星星、天边的雾。照片只在换天气时换，不随时间动，反射贴图因此不用重算
global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable;
#include "res://shaders/sky.gdshaderinc"
uniform vec3 gnd;
// 天光校正：照片的低频部分换成规定的天光，这样漫反射的环境光正好等于 g_amb，金属和水面还能映出云
uniform vec3 c0; uniform vec3 cx; uniform vec3 cy; uniform vec3 cz; uniform vec3 c2;

float h11(float p) { p = fract(p * .1031); p *= p + 33.33; p *= p + p; return fract(p); }

void sky() {
	vec3 d = EYEDIR; float cl;
	if (AT_CUBEMAP_PASS) {
		vec3 c = d.y > 0. ? sky_col(d, 3., cl) : gnd * 1.2; float q = d.y * d.y * 1.5 - .5;
		COLOR = max(c + c0 + cx * d.x + cy * d.y + cz * d.z + c2 * q, vec3(0.));
	} else {
		vec3 c = sky_col(d, 0., cl); c = mix(vec3(dot(c, vec3(.3, .5, .2))), c, 1.25) * 1.32; float s = dot(d, sun), up = smoothstep(.80, .93, fg.z);
		if (tod.y > 0.) { // 星星：只在没有云的地方，越靠天边越暗
			vec3 p = d * 210., i = floor(p), f = fract(p) - .5; float r = h11(dot(i, vec3(1., 57., 113.))), b = h11(dot(i, vec3(27.1, 3.7, 61.3))); vec3 o = (vec3(h11(dot(i, vec3(3.1, 17.7, 5.3))), h11(dot(i, vec3(13.7, 1.9, 7.1))), h11(dot(i, vec3(5.9, 23.1, 1.3)))) - .5) * .5;
			c += mix(vec3(1., .86, .70), vec3(.70, .84, 1.), fract(b * 7.)) * step(.984, r) * smoothstep(.17, .03, length(f - o)) * (.06 + .8 * b * b * b * b) * (1. - cl) * smoothstep(.02, .30, d.y) * (1. - up) * tod.y;
			// 月亮：半径 .6 度，有明暗
			float mo = smoothstep(.99990, .99994, s); if (mo > 0.) { vec2 q = vec2(dot(d, normalize(cross(vec3(0., 1., 0.), sun))), d.y - sun.y) * 95.; c = mix(c, vec3(.80, .84, .88) * (.62 + .5 * textureLod(g_noise, q * .16 + .3, 1.).r) * smoothstep(-.9, .7, q.x * .8 + q.y * .5 + .6), mo * tod.y * (1. - cl * .8) * (1. - up)); }
		}
		c += disc * (smoothstep(.99985, .99996, s) * 9. * (1. - tod.y) + pow(max(s, 0.), 900.) * 1.6 + pow(max(s, 0.), 40.) * .12) * fg.w;
		c = mix(c, mix(fgc, glo, pow(max(s, 0.), 6.) * .55 * fg.w), smoothstep(.10, -.01, d.y) * mix(.72, 1., fg.z)); COLOR = c;
	}
}
