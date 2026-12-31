shader_type spatial;
// 替身海面：真的浪形，颜色从简。正式的由画面组写
render_mode ambient_light_disabled, fog_disabled, specular_schlick_ggx, cull_disabled, skip_vertex_transform;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sky.gdshaderinc"
#include "res://shaders/sea_wave.gdshaderinc"
varying vec3 vP; varying vec2 vQ; varying vec3 lb; varying float lg; varying float cs;
float rip(vec2 p, float s, float lp) { return mix(.5, textureLod(g_noise, p / s, max(log2(lp / s * 256.), 0.)).g, smoothstep(s * .5, s * .1, lp)); }
void vertex() { vec2 q = VERTEX.xz; float r = length(q); vec3 n, o = sea_wave(q, max(r * .03, .6), n); vQ = q; vP = vec3(q.x + mid.x, 0., q.y + mid.y) + o; VERTEX = (VIEW_MATRIX * vec4(vP, 1.)).xyz; }
void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD, v = cam - vP; float D = length(v); v /= D; float lp = max(length(dFdx(vQ)), length(dFdy(vQ))); vec3 N; sea_wave(vQ, max(lp * 1.5, .3), N);
	vec2 w = g_wind.xz * g_time * .06; float e = .35 + lp, a = rip(vP.xz - w, 7., lp), b = rip(vP.xz - w + vec2(e, 0.), 7., lp), c = rip(vP.xz - w + vec2(0., e), 7., lp); N = normalize(N + vec3(a - b, 0., a - c) * .35 / e * (1. - smoothstep(200., 1500., D)));
	float nv = max(dot(N, v), .02), F = .02 + .98 * pow(1. - nv, 5.); F = mix(F, min(F, .55), smoothstep(500., 6000., D)); vec3 R = reflect(-v, N); R.y = abs(R.y) + .02; float cl; vec3 sk = sky_col(normalize(R), 2.5 + smoothstep(200., 4000., D) * 2., cl); cs = g_cloud(vP.xz);
	vec3 deep = vec3(.010, .045, .062), hz, ex; float cr = smoothstep(.35, 1.4, vP.y) * .35 * clamp(1. - N.y, 0., .2) * 5.; vec3 body = deep + vec3(.01, .05, .045) * cr; float fo = smoothstep(.60, .78, rip(vP.xz - w * .5, 23., lp) * .7 + rip(vP.xz, 3.1, lp) * .3) * smoothstep(.10, .28, 1. - N.y) * .8; g_fog(vP, cam, hz, ex);
	vec3 am = g_amb(vec3(0., 1., 0.)); EMISSION = ((body * (1. - F) * (1. - fo) + vec3(.75) * fo) * am + sk * F * (1. - fo)) * ex + hz; lb = (body * (1. - F) + vec3(.75) * fo) * ex; lg = F * (1. - fo) * ex.g; NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ALBEDO = vec3(1.); ROUGHNESS = 1.; SPECULAR = 0.;
}
void light() {
	vec3 S = LIGHT_COLOR / 2.9 * ATTENUATION; if (LIGHT_IS_DIRECTIONAL) S *= cs; vec3 L = (INV_VIEW_MATRIX * vec4(LIGHT, 0.)).xyz, H = normalize(LIGHT + VIEW); float h = max(dot(NORMAL, H), 0.); DIFFUSE_LIGHT += lb * S * max(L.y, 0.) * .5; SPECULAR_LIGHT += S * (pow(h, 380.) * 6. + pow(h, 50.) * .15) * lg;
}
