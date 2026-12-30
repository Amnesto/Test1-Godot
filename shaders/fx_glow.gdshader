shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
// 枪口火光、亮点、曳光。A 位置+大小；B 方向（曳光：从头到尾的向量）+亮度；C 颜色+种类（0 枪口焰 1 圆亮点 2 曳光）；D 随机数、进度
#include "res://shaders/globals.gdshaderinc"
varying vec2 vl; varying flat vec4 vk; varying flat vec3 vc;
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), C = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]);
	vec3 cam = CAMERA_POSITION_WORLD, V = normalize(cam - A.xyz), w, ex, fc; float I = B.w; vl = VERTEX.xy; vk = vec4(C.w, INSTANCE_CUSTOM.xyz);
	if (C.w < .5) { vec3 d = B.xyz, s = normalize(cross(d, V) + vec3(1e-4, 0., 0.)); float al = abs(dot(d, V)), L = A.w * mix(1., .45, al); w = A.xyz + d * (VERTEX.x * .5 + .42) * L * 1.5 + s * VERTEX.y * L * mix(.42, .62, al) + V * min(L * .7, length(cam - A.xyz) * .4); }
	else if (C.w < 1.5) { vec3 rt = normalize(cross(vec3(0., 1., 0.), V)), up = cross(V, rt); float s = max(A.w, length(cam - A.xyz) * .0011); I *= A.w / s; w = A.xyz + (rt * VERTEX.x + up * VERTEX.y) * s + V * min(A.w * .5, .6); }
	else { float L = length(B.xyz); vec3 d = B.xyz / max(L, .01), c = A.xyz + d * (.5 - VERTEX.y * .5) * L; float D = length(cam - c); vec3 r = normalize(cross(d, cam - c)); w = c + r * VERTEX.x * (A.w + D * .00085); }
	g_fog(w, cam, fc, ex); vc = C.rgb * I * ex; VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz;
}
void fragment() {
	float c; vec3 k = vec3(1.);
	if (vk.x < .5) {
		// 从枪口喷出去的火舌：根上一团白热，往前分成几股、变橙变暗
		float x = vl.x * .5 + .5, n = texture(g_noise, vec2(vl.x * .30 + vk.y * 9., vl.y * .45 + vk.y * 5.)).g, n2 = texture(g_noise, vec2(vl.x * .5 + vk.y * 4., vl.y * 1.6 + vk.y * 7.)).r, y = vl.y * (1. + (n - .5) * 1.6), w = mix(.20, .62, smoothstep(0., .55, x)) * (1.15 - x * .75);
		float b = exp(-y * y / (w * w * .30)) * smoothstep(1., .25 + n2 * .7, x) * smoothstep(.02, .22, x) * smoothstep(.25, .75, n2 + .55 - x * .35), r = length(vec2((x - .20) * 2.1, vl.y)); c = b + exp(-r * r * 26.) * .9 + exp(-dot(vl, vl) * 3.) * .05;
		c *= (1. - smoothstep(.7, 1., abs(vl.y))) * smoothstep(0., .08, x) * smoothstep(1., .92, x); k = mix(vec3(1., .26, .04), vec3(1., .74, .36), smoothstep(.25, 1.1, c));
	} else if (vk.x < 1.5) { float r = dot(vl, vl); c = max(exp(-r * 5.) - .0067, 0.) + exp(-r * 60.) * 2.; }
	else { c = (1. - abs(vl.x)) * smoothstep(-1., .8, vl.y); c *= c; }
	if (c < .002) discard;
	ALBEDO = vc * k * c;
}