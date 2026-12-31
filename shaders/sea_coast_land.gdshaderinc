// 海岸的高：画用的细格子，靠图边换成粗格子（和 SeaRelief.Y 同一套）
uniform sampler2D hf : filter_linear, repeat_disable; uniform sampler2D hw : filter_linear, repeat_disable; uniform vec4 hfw; uniform vec4 hww; // 图的半边长、一格几米、格数+1；外面那张同样
uniform sampler2D cov : filter_linear_mipmap, repeat_disable; uniform sampler2D lit : filter_linear_mipmap, repeat_disable; uniform sampler2D cov2 : filter_linear_mipmap, repeat_disable; uniform sampler2D lit2 : filter_linear_mipmap, repeat_disable; uniform vec4 covw;      // 林子、田、镇子、杂点；太阳照得到几成、天露出几成；带 2 的是图外面那张，格子粗；covw 图的半边长、格数、外面那张的半边长
float land_y(vec2 w) {
	float k = smoothstep(.93, .995, max(abs(w.x), abs(w.y)) / hfw.x), a = 0., b = 0.; if (k < 1.) a = textureLod(hf, ((w + hfw.x) / hfw.y + .5) / hfw.z, 0.).r; if (k > 0.) b = textureLod(hw, ((w + hww.x) / hww.y + .5) / hww.z, 0.).r; return mix(a, b, k);
}
vec4 land_two(sampler2D a, sampler2D b, vec2 w, float lod) { float k = smoothstep(.95, .995, max(abs(w.x), abs(w.y)) / covw.x); vec4 p = vec4(0.), q = vec4(0.); if (k < 1.) p = textureLod(a, w / covw.x * .5 + .5, lod); if (k > 0.) q = textureLod(b, w / covw.z * .5 + .5, max(lod - log2(covw.z / covw.x), 0.)); return mix(p, q, k); }
vec4 land_cov(vec2 w, float lod) { return land_two(cov, cov2, w, lod); }
