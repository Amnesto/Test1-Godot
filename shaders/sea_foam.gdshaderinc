// 船留在水面上的东西：航迹波、白沫、船壳占着哪块水面。五层方图跟着镜头走，越外面越粗（SeaWake 每帧重画，见 src/View/Sea/Water/Wake.cs）
uniform sampler2DArray wka : filter_linear, repeat_disable;   // 坡度 x z、高、平静（被船身和螺旋桨抹平的细浪）
uniform sampler2DArray wkb : filter_linear, repeat_disable;   // 新白沫、旧白沫（发青的气泡水）、没用、离船壳多远（存 0..1，−2 到 8 米）
uniform vec4 wkc[5];                                          // 每层的中心（相对 mid）、半边长（用前四层）
uniform float wkon = 0.;

void wake_at(vec2 q, out vec4 a, out vec4 b) {
	a = vec4(0.); b = vec4(0., 0., 0., 99.); if (wkon < .5) return; int l = 0; vec2 u = vec2(0.); float e = 2.;
	for (; l < 4; l++) { u = (q - wkc[l].xy) / wkc[l].z; e = max(abs(u.x), abs(u.y)); if (e < .985) break; } if (l == 4) return;
	vec3 t = vec3(u * .5 + .5, float(l)); a = textureLod(wka, t, 0.); b = textureLod(wkb, t, 0.); float k = smoothstep(.80, .98, e);
	if (k > 0. && l < 3) { t = vec3((q - wkc[l + 1].xy) / wkc[l + 1].z * .5 + .5, float(l + 1)); a = mix(a, textureLod(wka, t, 0.), k); b = mix(b, textureLod(wkb, t, 0.), k); } else if (l == 3) { a *= 1. - k; b.xy *= 1. - k; } b.w = b.w * 10. - 2.;
}
