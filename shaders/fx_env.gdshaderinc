// 特效共用的光照、雾。数值由 FxEnv 每帧填；公式和网页版 glsl.js 相同
uniform float tm; uniform vec3 sun; uniform vec3 sunc; uniform vec3 zen; uniform vec3 hor; uniform vec3 gnd; uniform vec3 fgc; uniform vec3 glo; uniform vec4 fg;
global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable;

vec3 amb(vec3 n) { return n.y > 0. ? mix(hor, zen, .62 * n.y) : mix(hor, gnd, -n.y); }
float cloudsh(vec2 p) { float n = textureLod(g_noise, p / 2600. + tm * vec2(.0011, .0006), 0.).r * .65 + textureLod(g_noise, p / 900. + tm * vec2(.002, 0.), 0.).g * .35; return mix(mix(.86, .38, fg.w), 1., 1. - smoothstep(.44, .62, n)); }
// 雾：out = 颜色 * ex + col
void fogk(vec3 w, vec3 cam, out vec3 col, out vec3 ex) {
	vec3 d = w - cam; float L = max(length(d), .001); vec3 v = d / L; float h = max((cam.y + w.y) * .5, 0.);
	float k = 1. - exp(-L * .000145 * fg.x * exp(-max(h - 20., 0.) * .004) - L * L * 6e-9 * fg.y); k = min(k, mix(.94, .995, fg.z));
	vec3 f = mix(fgc, glo, pow(max(dot(v, sun), 0.), 6.) * .55 * fg.w), k3 = 1. - pow(vec3(1. - k), mix(vec3(.74, .96, 1.42), vec3(1.), fg.z));
	col = f * mix(vec3(1.), vec3(.95, .99, 1.05), k * (1. - fg.z)) * k3; ex = 1. - k3;
}
