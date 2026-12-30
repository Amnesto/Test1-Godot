// 碎渣：一池子石子、木刺、碎瓦。COLOR 颜色（线性）+ 形状，INSTANCE_CUSTOM.x 随机数
render_mode cull_back, diffuse_burley, specular_schlick_ggx;
#include "res://shaders/shade.gdshaderinc"
varying vec3 vb; varying float vr;

void vertex() { vb = VERTEX; vr = INSTANCE_CUSTOM.x; float D = length((MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz - CAMERA_POSITION_WORLD); VERTEX *= 1.0 + D * 0.004; } // 远处放大一点点，免得一像素以下乱闪

void fragment() {
	float n = texture(g_noise, vb.xz * 0.9 + vb.y * 0.6 + vr * 7.0).g, m = texture(g_noise, vb.xy * 2.7 + vr * 3.0).r;
	ALBEDO = COLOR.rgb * (0.55 + 0.75 * n); NORMAL = normalize(NORMAL + (vec3(n, m, 0.5) - 0.5) * 0.7); ROUGHNESS = 0.92; SPECULAR = 0.3;
	IRRADIANCE = vec4(g_amb(mat3(INV_VIEW_MATRIX) * NORMAL), 1.);
	SHADE
}
