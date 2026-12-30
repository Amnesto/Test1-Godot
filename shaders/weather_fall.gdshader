shader_type spatial;
// 雨丝和雪片。VERTEX.xy 是方片的角，z 是编号；位置按时间算出来，绕着镜头循环
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform, fog_disabled;
#include "res://shaders/globals.gdshaderinc"
uniform float snow;
varying float va; varying vec2 vu; varying vec3 vc;

vec3 h33(float n) { vec3 p = fract(vec3(n) * vec3(.1031, .1030, .0973)); p += dot(p, p.yzx + 33.33); return fract((p.xxy + p.yzz) * p.zyx); }

void vertex() {
	float id = VERTEX.z; vec3 h = h33(id + 1.), h2 = h33(id + 7919.); vec2 q = VERTEX.xy * 2. - 1.; float far = step(.55, h2.x); vec3 box = snow > .5 ? mix(vec3(26., 18., 26.), vec3(90., 46., 90.), far) : mix(vec3(22., 16., 22.), vec3(70., 34., 70.), far), cam = CAMERA_POSITION_WORLD, vel, p = h * box; float t = g_time;
	if (snow > .5) { vel = vec3(g_wind.x * .55, -1.05 - .55 * h2.y, g_wind.z * .55); p += vel * t + vec3(sin(t * (.7 + h2.z) + h.x * 40.), 0., cos(t * (.6 + h2.y) + h.z * 40.)) * (.25 + .35 * h2.z); }
	else { vel = vec3(g_wind.x * .9, -8.6 - 1.6 * h2.y, g_wind.z * .9); p += vel * t; }
	p = cam + mod(p - cam + box * .5, box) - box * .5; vec3 v = p - cam; float d = length(v), px = d * 2. / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y); vec3 l = g_hor.rgb * .75 + g_suncol.rgb * .10;
	if (snow > .5) {
		float r = (.0075 + .0125 * h2.z * h2.z) * (1. + far * 1.3), w = max(r, px * .9); vec3 rt = normalize(cross(v, vec3(0., 1., 0.))), up = normalize(cross(rt, v)); p += (rt * q.x + up * q.y) * w; va = .95 * min(1., 1.6 * r * r / (w * w)); vc = l * 1.75;
	} else {
		// 用相机深度把近处雨丝限制在两像素内，控制条长，压窄后不再补亮。
		px = max(.00001, -2. * (VIEW_MATRIX * vec4(v, 0.)).z / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y));
		vec3 dir = normalize(vel), side = normalize(cross(v, dir)); float r = .0016 * (1. + far), w = clamp(r, px * .55, px * .95), len = min(.16 + .16 * h2.z, px * 32.);
		p += side * q.x * w - dir * q.y * len; va = .50 * min(1., r / w) * smoothstep(2., 4., d); vc = l * 1.5 + g_suncol.rgb * .1;
	}
	va *= smoothstep(.35, 1.4, d) * (1. - smoothstep(box.x * .36, box.x * .5, max(abs(v.x), abs(v.z)))); vu = q; VERTEX = (VIEW_MATRIX * vec4(p, 1.)).xyz;
}

void fragment() { ALBEDO = vc; ALPHA = va * (snow > .5 ? smoothstep(1., .35, length(vu)) : max(1. - vu.x * vu.x, 0.) * max(1. - vu.y * vu.y, 0.)); /* 多重采样时像素中心会落在细条外面，不夹住就成了负的 */ }
