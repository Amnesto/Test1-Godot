// 原来用引擎自带光照和雾的材质（人、车、房子、旗、碎块）补上共用的两样：和地面、草木同一个公式的雾，太阳光里的云影。
// 用法：不要再写 #include globals，写这个；fragment 最后一句调 SHADE。别的都照旧写 ALBEDO、ROUGHNESS、METALLIC、SPECULAR、AO。
// light() 和引擎自带的一样（Burley 漫反射、GGX 高光，见 scene_forward_lights_inc.glsl），只是太阳多乘了云影
#include "res://shaders/globals.gdshaderinc"
varying float g_cs; varying float g_sp;
#ifdef SHADE_FOG_ONLY
#define SHADE { vec3 w_ = (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz, a_ = ALBEDO; FOG = g_haze(w_, CAMERA_POSITION_WORLD, a_); ALBEDO = a_; }
#else
#define SHADE { vec3 w_ = (INV_VIEW_MATRIX * vec4(VERTEX, 1.)).xyz, a_ = ALBEDO; FOG = g_haze(w_, CAMERA_POSITION_WORLD, a_); ALBEDO = a_; g_cs = g_cloud(w_.xz); g_sp = SPECULAR; }

float g_f5(float u) { float m = 1. - u, q = m * m; return q * q * m; }
void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0., 1.), nv = max(dot(NORMAL, VIEW), 1e-4), s = ATTENUATION; if (LIGHT_IS_DIRECTIONAL) s *= g_cs;
	vec3 H = normalize(VIEW + LIGHT), L = LIGHT_COLOR * s; float lh = clamp(dot(LIGHT, H), 0., 1.), nh = clamp(dot(NORMAL, H), 0., 1.), fd = 2. * lh * lh * ROUGHNESS - .5;
	float df = (1. + fd * g_f5(nv)) * (1. + fd * g_f5(nl)) * nl / PI; DIFFUSE_LIGHT += L * df;
#ifdef SHADE_BACK
	DIFFUSE_LIGHT += L * (1. / PI - df) * BACKLIGHT; // 布透光
#endif
	float a = ROUGHNESS * ROUGHNESS, an = nh * a, k = a / (1. - nh * nh + an * an), D = k * k / PI, G = .5 / mix(2. * nl * nv, nl + nv, a);
	vec3 f0 = mix(vec3(.16 * g_sp * g_sp), ALBEDO, METALLIC); float f9 = clamp(dot(f0, vec3(16.5)), METALLIC, 1.); SPECULAR_LIGHT += L * nl * D * G * (f0 + (f9 - f0) * g_f5(lh)) * SPECULAR_AMOUNT;
}
#endif
