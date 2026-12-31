shader_type spatial;
// 替身船和炮：纯色方块。hull 为真时颜色从材质来，不然从实例来
#include "res://shaders/shade.gdshaderinc"
uniform vec4 tint = vec4(.4, .4, .4, 0.); varying flat vec4 vc;
void vertex() { vc = tint.a > .5 ? tint : INSTANCE_CUSTOM; }
void fragment() { ALBEDO = vc.rgb * vc.rgb; ROUGHNESS = .8; SPECULAR = .3; SHADE }
