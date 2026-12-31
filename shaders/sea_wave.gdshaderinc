// 浪。和 sim/Sea/Waves.cs 同一条式子：θ = K·p − φ，水面上的点 = p + S·a·cosθ·方向，高 = Σ a·sinθ。
// 坐标都相对 mid（镜头脚下），φ 也换算到那里（SeaStage.PhEye）：离原点几十公里时三角函数才不丢精度
const int NW = 12;
uniform vec4 wa[NW];   // 振幅、Kx、Kz、波长
uniform vec4 wd[NW];   // 方向 x、方向 z、波数、没用
uniform float wp[NW];  // 这一刻的相位 φ
uniform float ws;      // 横移 S
uniform vec2 mid;

// p 相对 mid 的静止位置，cell 这里的网格有多大（米）：网格装不下的短浪收平，不然远处会闪。返回位移，n 是法线
vec3 sea_wave(vec2 p, float cell, out vec3 n) {
	vec3 o = vec3(0.), dx = vec3(1., 0., 0.), dz = vec3(0., 0., 1.);
	for (int i = 0; i < NW; i++) {
		float k = smoothstep(2., 4.5, wa[i].w / cell); if (k <= 0.) continue;
		float t = dot(wa[i].yz, p) - wp[i], s = sin(t), c = cos(t), a = wa[i].x * k, ak = a * wd[i].z; vec2 d = wd[i].xy;
		o += vec3(ws * a * c * d.x, a * s, ws * a * c * d.y);
		dx += vec3(-ws * ak * s * d.x * d.x, ak * c * d.x, -ws * ak * s * d.x * d.y); dz += vec3(-ws * ak * s * d.x * d.y, ak * c * d.y, -ws * ak * s * d.y * d.y);
	}
	n = normalize(cross(dz, dx)); return o;
}
