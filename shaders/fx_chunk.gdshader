shader_type spatial;
render_mode skip_vertex_transform, cull_disabled;
// 炸飞、打落的碎块：土块、砖、石、木片。A 起点+时刻；B 初速+落地要多久；C 三个方向的尺寸+随机数；D 颜色+留多久
global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable;
uniform float tm; varying flat vec3 vc; varying vec3 vq;
mat3 rot(vec3 a, float t) { float c = cos(t), s = sin(t), k = 1. - c; return mat3(vec3(c + a.x * a.x * k, a.y * a.x * k + a.z * s, a.z * a.x * k - a.y * s), vec3(a.x * a.y * k - a.z * s, c + a.y * a.y * k, a.z * a.y * k + a.x * s), vec3(a.x * a.z * k + a.y * s, a.y * a.z * k - a.x * s, c + a.z * a.z * k)); }
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), C = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]); vec4 D = INSTANCE_CUSTOM;
	float t = tm - A.w, q = clamp(t, 0., B.w), e = max(t - B.w, 0.), r = C.w; vec3 p = A.xyz + B.xyz * q + vec3(0., -4.9 * q * q, 0.); float vy = abs(B.y - 9.8 * B.w) * .22, h = vy / 4.9;   // 落地以后弹一下，再滚一小段
	p += vec3(B.x, 0., B.z) * .16 * (1. - exp(-e * 3.)); if (e < h) p.y += vy * e - 4.9 * e * e; p.y += min(C.x, min(C.y, C.z)) * .35 * step(1e-4, e);
	vec3 ax = normalize(vec3(sin(r * 71.), sin(r * 113. + 1.), cos(r * 157.)) + 1e-3); float sp = mix(3., 13., fract(r * 17.3)); mat3 M = rot(ax, r * 40. + sp * (q + .3 * (1. - exp(-e * 3.)))); if (e > 0.) { float k = min(e / max(h, .05), 1.); M = mat3(normalize(mix(M[0], vec3(cos(r * 40.), 0., sin(r * 40.)), k)), normalize(mix(M[1], vec3(0., 1., 0.), k)), normalize(mix(M[2], vec3(-sin(r * 40.), 0., cos(r * 40.)), k))); }
	float s = 1. - smoothstep(D.w - 1.5, D.w, t); if (t < 0. || t > D.w) s = 0.; vec3 l = VERTEX * C.xyz * s; vq = VERTEX * C.xyz + r * 7.; vec3 w = p + M * l;
	VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz; NORMAL = normalize((VIEW_MATRIX * vec4(M * (NORMAL / max(C.xyz, vec3(.01)) * .1), 0.)).xyz); vc = D.rgb * D.rgb;
}
void fragment() { vec3 m = normalize(NORMAL); NORMAL = dot(m, VIEW) < 0. ? -m : m; float n = texture(g_noise, vq.xz * 1.7 + vq.y).g; ALBEDO = vc * (.65 + .7 * n); ROUGHNESS = .95; SPECULAR = .2; }