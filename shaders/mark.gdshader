shader_type spatial;
// 贴地标记。每个实例一块方片，顶点自己去高度图上找地面；MODEL_MATRIX 当数据用：
// 第 0 列 横向半边（米，x z）和种类，第 2 列 纵向半边，第 3 列 中心和抬高
render_mode unshaded, blend_premul_alpha, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
uniform sampler2D hgt : filter_linear, repeat_disable;
uniform sampler2D dep : hint_depth_texture, filter_nearest, repeat_disable;
uniform float half_m = 620.0;
uniform float texels = 621.0;
uniform float bright = 1.0;
uniform float snow = 0.0;                                                                                                           // 地上白不白：下雪的天，或者雪地战场
varying flat vec2 rim;                                                                                                              // 细的那一头放宽了几倍（横、纵），给描边留地方
varying flat float kind;
varying flat vec4 par;
varying float vz;
varying vec2 q;
varying vec4 col;

float ground(vec2 p) { return textureLod(hgt, ((p + half_m) / (2.0 * half_m) * (texels - 1.0) + 0.5) / texels, 0.0).r; }

void vertex() {
	vec3 a = MODEL_MATRIX[0].xyz, b = MODEL_MATRIX[2].xyz, o = MODEL_MATRIX[3].xyz;
	q = VERTEX.xz * 2.0; kind = floor(INSTANCE_CUSTOM.x + 0.5); par = INSTANCE_CUSTOM;
	if (kind == 0.0 || kind == 4.0) {                                                                                               // 线条至少一个多像素粗：远处、贴着地皮看也断不了
		vec3 e = CAMERA_POSITION_WORLD - vec3(o.x, ground(o.xz), o.z); float L = length(e), se = clamp(abs(e.y) / L, 0.12, 1.0);
		float px = 0.0018 * L / abs(PROJECTION_MATRIX[1][1]); vec2 h = e.xz / max(length(e.xz), 0.001);                               // 半边 0.9 个 1080 线像素合多少米
		float la = max(length(a.xz), 1e-4), lb = max(length(b.xz), 1e-4); vec2 ua = a.xz / la, ub = b.xz / lb;
		float pa = px / mix(1.0, se, abs(dot(ua, h))), pb = px / mix(1.0, se, abs(dot(ub, h))); la = max(la, pa); lb = max(lb, pb);
		rim = la < lb ? vec2(1.0 + clamp(1.5 * pa / la, 0.35, 1.2), 1.0) : vec2(1.0, 1.0 + clamp(1.5 * pb / lb, 0.35, 1.2));
		a.xz = ua * la * rim.x; b.xz = ub * lb * rim.y;
	} else { rim = vec2(1.0); }
	vec2 p = o.xz + a.xz * q.x + b.xz * q.y;
	float y = ground(p);
	if (par.w > 0.5) y = ground(o.xz);
	vec4 v = VIEW_MATRIX * vec4(p.x, y + 0.12 + o.y, p.y, 1.0);
	vz = -v.z; col = COLOR;
	POSITION = PROJECTION_MATRIX * v;
}

void fragment() {
	float a = 1.0, e = 0.0; vec3 c = col.rgb;                                                                                         // a 实心部分，e 描边：标记落在亮地、花地上也认得出
	if (kind == 1.0) { float r = length(q); a = smoothstep(0.93, 0.80, r) * (0.30 + 0.70 * smoothstep(0.50, 0.70, r)); e = smoothstep(1.0, 0.93, r) * (1.0 - a); }          // 圆片：边实心淡
	else if (kind == 2.0) { float x = abs(q.x); float d = abs(q.y + x * 0.9 - 0.45) - 0.30; a = smoothstep(0.0, -0.05, d) * step(x, 0.95); e = smoothstep(0.08, 0.03, d) * step(x, 1.0) * (1.0 - a); }      // 箭头
	else if (kind == 3.0) { a = pow(clamp(0.5 + 0.5 * q.y, 0.0, 1.0), 1.6); }                                                      // 往里淡出的边
	else if (kind == 4.0) { float w = fwidth(q.y), t = abs(q.x) * rim.x, f = fwidth(t), k = smoothstep(0.5 + w, 0.5 - w, abs(fract((q.y * 0.5 + 0.5) * par.y - par.z) - 0.5) * 2.0); a = smoothstep(1.0 + f * 0.5, 1.0 - f * 0.5, t) * k; e = smoothstep(rim.x, mix(1.0, rim.x, 0.5), t) * k * (1.0 - a); }  // 流动的虚线
	else if (kind == 5.0) { float r = length(q), w = max(fwidth(r), 0.02); a = smoothstep(0.94, 0.94 - w, r) * smoothstep(0.78 - w, 0.78, r); e = smoothstep(1.0, 0.95, r) * smoothstep(0.68, 0.76, r) * (1.0 - a); } // 细圈
	else if (kind == 6.0) { a = smoothstep(1.0, 0.3, length(q)); }                                                                  // 软点
	else { vec2 t = abs(q) * rim, w = fwidth(t), k = smoothstep(1.0 + w * 0.5, 1.0 - w * 0.7, t); a = k.x * k.y; vec2 s = smoothstep(rim + 0.001, mix(vec2(1.0), rim, 0.5), t), m = step(1.001, rim); e = mix(k.x, s.x, m.x) * mix(k.y, s.y, m.y) * (1.0 - a); }
	vec3 ec = vec3(0.012, 0.012, 0.014); float mx = max(c.r, max(c.g, c.b)), gray = smoothstep(0.24, 0.16, mx - min(c.r, min(c.g, c.b))) * step(0.6, mx) * snow;    // 雪地上米白的线看不见：换成深蓝的线、白的边
	c = mix(c, vec3(0.010, 0.030, 0.085), gray); ec = mix(ec, vec3(0.9), gray); e *= mix(0.42, 0.55, snow);
	vec4 d = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, textureLod(dep, SCREEN_UV, 0.0).r, 1.0);
	float z = -d.z / d.w, bias = 0.30 + 0.0028 * vz;
	float o = col.a * mix(1.0, 0.30, smoothstep(bias, bias * 2.2, vz - z));                                                       // 被挡住的地方淡，但看得见
	ALBEDO = (c * a + ec * e) * o * bright; ALPHA = (a + e) * o;
}