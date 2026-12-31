shader_type spatial;
render_mode cull_disabled;
// 只投影子
#define SHADOW
#include "res://shaders/sea_ship.gdshaderinc"
void fragment() {
	ALBEDO = vec3(0.);
}
