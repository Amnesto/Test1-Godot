shader_type spatial;
render_mode cull_disabled;
// 帆：收起来和张开之间过渡，按风鼓起来；跟着桁转、跟着桅倒；打破的地方有窟窿。照网页版 nv_view.js 的 SV、SF
#define SHADE_BACK
#include "res://shaders/shade.gdshaderinc"
#include "res://shaders/sea_ship_pool.gdshaderinc"
uniform int o_sail = 4; uniform int o_mast = 4; // 帆、桅在这条船那一段里从第几格起
uniform vec3 cloth : source_color = vec3(.66, .61, .50); uniform vec4 stripe = vec4(0.);
varying vec2 vU; varying flat vec4 vT; varying float vX; varying float vF;
void vertex() {
	int o = int(INSTANCE_CUSTOM.x + .5), mi = int(CUSTOM2.x + .5), t = int(CUSTOM2.y + .5), sg = int(CUSTOM1.z + .5); vec4 a = pl(o + o_sail), b = pl(o + o_sail + 1), f = pl(o + o_sail + 2); float s = t < 4 ? a[t] : b[t - 4]; bool fore = CUSTOM1.w > .5; s *= 1. - .82 * pl(o + o_mast + mi * 3 + 2).w; // 跟着桅倒下去的帆塌成一条
	float am = fore ? f.y : f.x; am += f.z * sin(g_time * 7. + UV.x * 1.3 + UV.y * .9) * .25; am += (fore ? .05 : .035) * sin(g_time * 1.7 + UV.x * .35 + float(mi) * 2.1) * f.w;
	vec3 p = mix(CUSTOM0.xyz, VERTEX, s), n; float sl1 = CUSTOM1.x, sl2 = CUSTOM1.y; if (!fore) { p.z += CUSTOM0.w * am * s; n = normalize(vec3(-sl1 * am, -sl2 * am, 1.)); } else { p.x += CUSTOM0.w * am * s; n = normalize(vec3(1., -sl2 * am, -sl1 * am)); }
	float foot = pl(o + o_mast + mi * 3).y;
	bool visible = INSTANCE_CUSTOM.y == INSTANCE_CUSTOM.z || (foot >= INSTANCE_CUSTOM.y && foot <= INSTANCE_CUSTOM.z);
	bool ok = mast(o + o_mast, mi, !fore, sg > 1, p, n) && visible; vec4 c = pl(o + o_mast + mi * 3 + 2); vT = vec4(float(t), c.z, float(mi), 0.); vF = s; if (!ok || t == 6 && s < .03 || c.z > .97) p = vec3(0.);
	vU = UV; VERTEX = p; NORMAL = n; vec3 e = (MODELVIEW_MATRIX * vec4(p, 1.)).xyz; vX = length(e) * 2. / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
}
vec2 h2(vec2 p) { return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453); }
float hole(vec2 u, float d) {
	if (d < .01) return 0.; vec2 p = u + vec2(vT.x * 13.7 + vT.z * 41., vT.x * 5.), f = floor(p / 1.5); float h = 0.;
	for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec2 b = f + vec2(float(x), float(y)), w = h2(b + 3.); if (w.x > d * .85) continue; vec2 o = (b + .5 + (h2(b + 17.) - .5) * .9) * 1.5; float r = mix(.12, .34, w.y) + .75 * step(.86, w.y) * d; h = max(h, 1. - smoothstep(r - .04, r + .04, length(p - o) + (texture(g_noise, p * .35).r - .5) * .5 * r)); }
	return max(h, smoothstep(1.02 - d * .42, 1.06 - d * .42, texture(g_noise, p * .031).r * .6 + texture(g_noise, p * .083).g * .55));
}
void fragment() {
	if (vF > .25 && vT.y > .01 && hole(vU, vT.y) > .5) discard; float px = vX; vec3 c = stripe.w > 0. ? mix(cloth, stripe.rgb, smoothstep(.5 - px / stripe.w, .5 + px / stripe.w, abs(fract(vU.x / stripe.w * .5) - .5) * 2.)) : cloth;
	c *= .80 + .32 * texture(g_noise, vU * .045 + vT.z * .37).r; c *= .93 + .14 * texture(g_noise, vU * .21).g; float a = clamp(1. - px * 7., 0., 1.), k = fract(vU.x / .62); c *= 1. - .22 * a * (1. - smoothstep(.0, .07, min(k, 1. - k)));
	if (vT.x < 1.5 && vF > .5) for (int i = 1; i <= (vT.x < .5 ? 2 : 4); i++) { float y = float(i) * 1.55 - vU.y; c *= 1. - .16 * (1. - smoothstep(.10, .13 + px, abs(y))) * clamp(1. - px * 4., 0., 1.); float q = step(abs(fract(vU.x / .62 * .5) - .5), .05) * step(0., -y + .12) * step(-y, .75); c *= 1. - .30 * q * a; }
	if (vT.x > 6.5) { float b = abs(fract(vU.y / 1.25) - .5) * 1.25; c *= 1. - .55 * (1. - smoothstep(.05, .07 + px, b)) * clamp(.07 / max(px, .02), 0., 1.); c *= .85 + .3 * texture(g_noise, vU * vec2(.9, .12)).g; }
	float fold = 1. - vF; c *= 1. - .30 * fold * (.5 + .5 * sin(vU.x * 3.1 + vU.y * 2.)); if (!FRONT_FACING) NORMAL = -NORMAL;
	ALBEDO = c * (1. - .35 * g_wet); ROUGHNESS = .92; SPECULAR = .2; BACKLIGHT = c * mix(.42, .12, fold);
	SHADE
}
