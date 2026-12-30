// 旗：每面旗的 MODEL_MATRIX 只有位置（旗手的手），INSTANCE_CUSTOM = 旗手朝向、旗杆前倾、随机数、第几张图
uniform float now = 0.0; uniform vec2 wind = vec2(2.2, 0.8); uniform float wet = 0.0;
global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable;
vec3 axis(vec4 q) { return normalize(vec3(sin(q.x) * q.y, 1.0, cos(q.x) * q.y)); }
// 旗面上一点：u.x 离旗杆多远，u.y 高低，都是 0..1。风越大飘得越平
vec3 cloth(vec3 o, vec4 q, vec2 u) {
	vec3 a = axis(q); float ws = length(wind), t = now * (2.6 + 0.7 * min(ws, 6.0)) + q.z * 20.0, dr = (0.42 + 0.2 * sin(now * 0.7 + q.z * 9.0)) * clamp(2.4 / max(ws, 0.3), 0.35, 4.0); dr *= 1.0 + 0.8 * wet;
	vec3 wd = normalize(vec3(wind.x, 0.0, wind.y) + vec3(0.0001, 0.0, 0.0)), e = normalize(wd - vec3(0.0, 1.0, 0.0) * dr), s = normalize(cross(e, a)); float x = u.x, w = sin(x * 7.5 - t + u.y * 1.6) * 0.10 * x + sin(x * 13.0 - t * 1.7 + u.y * 3.0) * 0.035 * x + sin(x * 21.0 + u.y * 9.0 - t * 2.3) * 0.010 * x;
	return o + a * (1.05 + u.y * 0.88) + e * x * 0.98 + s * w - vec3(0.0, x * x * 0.12 * (1.0 - u.y * 0.4), 0.0);
}