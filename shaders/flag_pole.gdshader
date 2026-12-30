shader_type spatial;
render_mode world_vertex_coords, diffuse_burley;
#include "res://shaders/flag.gdshaderinc"
varying float h;
void vertex() { vec3 o = MODEL_MATRIX[3].xyz, v = VERTEX - o, a = axis(INSTANCE_CUSTOM); VERTEX = o + a * v.y + vec3(v.x, 0.0, v.z); h = v.y; }
void fragment() { float n = texture(g_noise, vec2(h * 0.7, UV.x)).g; bool tip = h > 1.955; ALBEDO = tip ? vec3(0.60, 0.42, 0.14) : vec3(0.095, 0.055, 0.032) * (0.6 + 0.8 * n); METALLIC = tip ? 0.9 : 0.0; ROUGHNESS = tip ? 0.38 : 0.6; SPECULAR = 0.5; SHADE }