shader_type spatial;
// 天边的山。k：雾里几成、火山、雪、有没有树
render_mode cull_disabled, specular_disabled, diffuse_lambert, shadows_disabled;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sky.gdshaderinc"
uniform vec3 ca; uniform vec3 cb; uniform vec4 k;
varying vec3 vP; varying vec3 vN;
void vertex() { vP = VERTEX; vN = NORMAL; }
void fragment() {
	// 几层转了角度、大小不成倍数的杂点叠起来，几公里的山坡上才看不出一格一格
	vec3 N = normalize(vN); if (N.y < 0.) N = -N; vec2 q1 = mat2(vec2(.80, .60), vec2(-.60, .80)) * vP.xz + vP.y * .7, q2 = mat2(vec2(.93, -.37), vec2(.37, .93)) * vP.xz - vP.y * .5; vec4 t1 = texture(g_noise, q1 / 2300.), t2 = texture(g_noise, q2 / 1310. + .37);
	float n = texture(g_noise, vP.xz / 3700.).g * .45 + t1.r * .30 + t2.g * .25, n2 = t2.r * .5 + texture(g_noise, q1 / 470.).g * .5; vec3 c; float D = length(vP.xz - CAMERA_POSITION_WORLD.xz), f; N = normalize(N + (vec3(t1.g + t2.r, 1., t1.b + t2.b) - 1.) * .55);
	if (k.y > .5) { float s = smoothstep(820., 1010., vP.y + (n - .5) * 620.); c = mix(mix(vec3(.055, .075, .045), vec3(.13, .105, .085), smoothstep(250., 700., vP.y + (n - .5) * 300.)), vec3(.82, .86, .92), s); f = .50 + .40 * smoothstep(700., -60., vP.y); }
	else { c = mix(ca, cb, smoothstep(.9, .55, N.y + (n - .5) * .4)) * (.75 + .5 * n) * (.86 + .28 * n2); if (k.w > .5) c = mix(c, ca * vec3(.55, .62, .5), smoothstep(.50, .62, n * .5 + n2 * .5) * .6);
		if (k.w > 1.5) { float y = vP.y + (n - .5) * 900. + (n2 - .5) * 300.; c = mix(c, vec3(.045, .058, .034) * (.7 + .6 * n2), smoothstep(620., 320., y) * .85); c = mix(c, vec3(.70, .74, .80), smoothstep(1150., 1500., y) * smoothstep(.35, .62, N.y)); } // 高山：下面林子，上面雪
		 c = mix(c, vec3(.66, .69, .75), k.z * smoothstep(.35, .75, N.y)); f = k.x * smoothstep(1500., 6500., D) + .34 * smoothstep(260., -50., vP.y) * smoothstep(1800., 5000., D); }
	f = clamp(f + .5 * g_fg.z + .12 * (g_fg.x - 1.) * step(1., g_fg.x), 0., 1.); vec3 h = g_fgc.rgb;
	// 阴天、雨雪、大雾：山往它背后那块天的颜色里化，不留一道发亮或者发暗的剪影
	float o = smoothstep(.5, .8, g_fg.z); if (o > 0.) { vec3 d = normalize(vP - CAMERA_POSITION_WORLD); float cl; h = sky_col(d, 4., cl); h = mix(vec3(dot(h, vec3(.3, .5, .2))), h, 1.25) * 1.32; h = mix(h, fgc, smoothstep(.10, -.01, d.y) * mix(.72, 1., fg.z)); f = mix(f, .74 + .26 * clamp((g_fg.x - 1.5) / 4., 0., 1.), o); }
	ALBEDO = c; NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ROUGHNESS = 1.; FOG = vec4(h, f);
}