shader_type spatial;
// 天边的山。k：雾里几成、火山、雪、有没有树
render_mode cull_disabled, specular_disabled, diffuse_lambert, shadows_disabled;
#include "res://shaders/globals.gdshaderinc"
uniform vec3 ca; uniform vec3 cb; uniform vec4 k;
varying vec3 vP; varying vec3 vN;
void vertex() { vP = VERTEX; vN = NORMAL; }
void fragment() {
	vec3 N = normalize(vN); if (N.y < 0.) N = -N; float n = texture(g_noise, vP.xz / 900.).g * .6 + texture(g_noise, vP.xz / 310. + vP.y / 500.).r * .4, n2 = texture(g_noise, vP.xz / 95.).r; vec3 c; float D = length(vP.xz - CAMERA_POSITION_WORLD.xz), f; N = normalize(N + (vec3(texture(g_noise, vP.xz / 420.).r, .5, texture(g_noise, vP.zx / 420. + .3).g) - .5) * .7);
	if (k.y > .5) { float s = smoothstep(820., 1010., vP.y + (n - .5) * 620.); c = mix(mix(vec3(.055, .075, .045), vec3(.13, .105, .085), smoothstep(250., 700., vP.y + (n - .5) * 300.)), vec3(.82, .86, .92), s); f = .50 + .40 * smoothstep(700., -60., vP.y); }
	else { c = mix(ca, cb, smoothstep(.9, .55, N.y + (n - .5) * .4)) * (.75 + .5 * n) * (.86 + .28 * n2); if (k.w > .5) c = mix(c, ca * vec3(.55, .62, .5), smoothstep(.50, .62, n * .5 + n2 * .5) * .6); c = mix(c, vec3(.66, .69, .75), k.z * smoothstep(.35, .75, N.y)); f = k.x * smoothstep(1500., 6500., D) + .34 * smoothstep(260., -50., vP.y) * smoothstep(1800., 5000., D); }
	f = clamp(f + .5 * g_fg.z + .12 * (g_fg.x - 1.) * step(1., g_fg.x), 0., 1.); ALBEDO = c; NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ROUGHNESS = 1.; FOG = vec4(g_fgc.rgb, f);
}