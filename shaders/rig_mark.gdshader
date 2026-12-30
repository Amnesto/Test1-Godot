shader_type spatial;
// 装甲上的弹痕：INSTANCE_CUSTOM = 种类（0 孔 1 擦痕 2 麻点）、随机数、烧黑、八个方向能伸多远（各两位）
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
#include "res://shaders/shade.gdshaderinc"
varying flat vec4 vi; varying vec2 q;
void vertex() { vi = INSTANCE_CUSTOM; q = VERTEX.xy; }
float h1(float n) { return fract(sin(n * 127.1 + 3.7) * 43758.5453); }
float wob(float a, float s) { return sin(a * 3. + s * 20.) * .5 + sin(a * 5. + s * 47.) * .3 + sin(a * 9. + s * 71.) * .2; }
float lim(int w, int i) { return float(w >> ((i & 7) * 2) & 3) * .333 + .06; }
void fragment() {
	float r = length(q), a = atan(q.y, q.x), s = vi.y, w = fwidth(r) + .01; vec3 c = vec3(.02); float al = 0., me = 0., ro = .8;
	if (vi.x < .5) { float j = wob(a, s) * .10, h = 1. - smoothstep(.55 + j - w, .55 + j, r), rim = 1. - smoothstep(.78 + j * 1.6 - w, .84 + j * 1.6, r), so = 1. - smoothstep(.75, 1., r); c = mix(vec3(.05, .045, .04), vec3(.42, .39, .35), rim * (1. - h) * (.7 + .3 * sin(a * 11. + s * 9.))); c = mix(c, vec3(.0015), h); al = max(max(h, rim), so * .5); me = rim * (1. - h) * .8; ro = mix(.45, 1., h); }
	else if (vi.x < 1.5) { vec2 z = vec2(q.x * 1.6, q.y); float l = length(z), j = wob(atan(z.y, z.x), s) * .13; float i = 1. - smoothstep(.62 + j - w, .72 + j, l); c = mix(vec3(.30, .285, .27), vec3(.14, .13, .12), 1. - smoothstep(.1, .45, l)); al = i * .95; me = .75; ro = .42; }
	else { al = 0.; for (int i = 0; i < 30; i++) { float f = float(i) + s * 91.; float t = h1(f) * 6.283, d = .10 + pow(h1(f + 31.), 1.7) * .8, e = (.03 + .05 * h1(f + 57.)) * (1.15 - d * .6); float k = 1. - smoothstep(e * .7, e + w * .5, length(q - vec2(cos(t), sin(t) * .86) * d)); if (k > al) { al = k; c = i % 3 == 0 ? vec3(.012) : vec3(.15, .14, .12); } } float so = (1. - smoothstep(.1, .95, r + wob(a, s) * .08)) * .55; c = mix(vec3(.018), c, clamp(al / max(al + so, .01), 0., 1.)); al = max(al, so); ro = .9; }
	{ float g = fract(a / 6.28318) * 8.; int i = int(g), o = int(vi.w + .5); if (o != 65535) al *= 1. - smoothstep(-w, w, r - mix(lim(o, i), lim(o, i + 1), g - float(i))); }
	ALBEDO = mix(c, vec3(.012), vi.z * .7); METALLIC = me * (1. - vi.z); ROUGHNESS = ro; ALPHA = al; SPECULAR = .5; SHADE
}