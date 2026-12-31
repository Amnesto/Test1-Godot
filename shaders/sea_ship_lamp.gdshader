shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, shadows_disabled, fog_disabled, depth_draw_never;
// 船上的灯：尾灯笼、桅灯、舷灯。面朝镜头的小方片，中间是灯，外面一圈光晕。INSTANCE_CUSTOM = 颜色、灯多大（米）
varying flat vec3 vc; varying vec2 vu; varying flat float vk;
void vertex() {
	vec3 e = (MODELVIEW_MATRIX * vec4(0., 0., 0., 1.)).xyz; float D = length(e), px = D * 2. / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y), r = max(INSTANCE_CUSTOM.w * 11., px * 4.); // 远处至少占几个点，几公里外还看得见一粒光
	vk = max(INSTANCE_CUSTOM.w, px * .9) / r; vc = INSTANCE_CUSTOM.rgb * mix(1., .55, smoothstep(1500., 9000., D)); vu = VERTEX.xy * 2.; POSITION = PROJECTION_MATRIX * vec4(e + vec3(VERTEX.xy * 2. * r, 0.) - normalize(e) * .25, 1.);
}
void fragment() { float d = length(vu), core = smoothstep(vk * 1.3, vk * .6, d), halo = pow(max(1. - d, 0.), 3.) * .22; ALBEDO = vc * (core * 2.5 + halo * 1.6); }
