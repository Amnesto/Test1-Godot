// 水里的光：看得多远、什么颜色。海面从下往上看、水下的雾、光柱、气泡共用。由 src/View/Sea/Water/Deep.cs 填
uniform vec4 dw = vec4(.01, .08, .10, .008); // 水色；每米挡掉几成
uniform vec4 dq = vec4(0., 1., 0., 5.);      // 太阳在水里的方向；镜头多深（米）
vec3 deep_t(float d) { return exp(-d * dw.w * vec3(2.2, 1., .84)); }
// 朝 v 看到底的水色：头顶亮，脚下黑，朝太阳那边亮一片
vec3 deep_in(vec3 v) { float u = v.y; return dw.rgb * (mix(.20, .95, smoothstep(-1., .35, u)) + .85 * smoothstep(.1, 1., u) + .75 * pow(max(dot(v, dq.xyz), 0.), 5.)); }
// 太阳透过浪落下来的光斑，w 是水面上的位置
float deep_net(vec2 w, float lod) { float a = textureLod(g_noise, w / 23. + g_time * vec2(.017, .011), lod).r, b = textureLod(g_noise, w.yx / 17. - g_time * vec2(.013, .019), lod).g; float q = 1. - abs(a + b - 1.) * 3.; return q * q * step(0., q); }
