shader_type spatial;
render_mode cull_disabled;
// 只投影子
#define SHADOW
#include "res://shaders/sea_ship.gdshaderinc"
void fragment() {
	if (vI.x != vI.y && (vL.z < vI.x || vL.z > vI.y)) discard; // 断开的船一截一截地投
	ALBEDO = vec3(0.);
}
