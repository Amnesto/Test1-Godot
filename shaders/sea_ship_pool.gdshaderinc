// 每条船这一帧的活动部分都在一张浮点图里（ShipPool，src/View/Sea/Ships/Pool.cs 按同样的次序填）。
// INSTANCE_CUSTOM.x 是这条船从第几格起：
//  +0 炮座、桅、零件、桨各从第几格起   +1 螺旋桨、舵、雷达、破洞从第几格起
//  +2 划桨走到哪了、左桨、右桨、断了几成（左×64+右，各 0..63）   +3 烤黑、灯光、桨收进来几成（左×64+右，各 0..63）、潮湿
uniform sampler2D pool : filter_nearest, repeat_disable;
vec4 pl(int i) { return texelFetch(pool, ivec2(i & 1023, i >> 10), 0); }
float ph1(float n) { return fract(sin(n * 91.7) * 43758.5); }

void turn2(inout vec2 p, float a) { float c = cos(a), s = sin(a); p = vec2(c * p.x + s * p.y, c * p.y - s * p.x); }
// 桅：先跟着桁转，再上半截倒，再整根倒。一根桅三格：x z 断口高 桅帽高；整根倒角、上半截倒角、桁的转角、没了几段；整根往哪边倒、上半截往哪边倒、帆破了几成、帆塌了几成
void topple(inout vec3 p, inout vec3 n, vec3 o, float dir, float a) {
	vec3 k = vec3(cos(dir), 0., -sin(dir)); float c = cos(a), s = sin(a); vec3 q = p - o;
	p = o + q * c + cross(k, q) * s + k * dot(k, q) * (1. - c); n = n * c + cross(k, n) * s + k * dot(k, n) * (1. - c);
}
// seg 0 下桅 1 上半截；返回这一段还在不在
bool mast(int om, int i, bool yard, bool top, inout vec3 p, inout vec3 n) {
	vec4 a = pl(om + i * 3), b = pl(om + i * 3 + 1), c = pl(om + i * 3 + 2); bool up = p.y > a.z - .01;
	if (yard) { vec2 q = p.xz - a.xy; turn2(q, b.z); p.xz = q + a.xy; turn2(n.xz, b.z); }
	if (top && b.y != 0.) topple(p, n, vec3(a.x, a.w, a.y), c.y, b.y);
	if (b.x != 0. && up) topple(p, n, vec3(a.x, a.z, a.y), c.x, b.x);
	// 整根没了的，甲板上还留着一截带茬的桩
	if (b.w > 2.5) return false;
	if (b.w > 1.5 && !yard && !top) { if (up) p = vec3(a.x, a.z + .3 * ph1(p.x * 3.), a.y); return true; }
	return b.w < .5 || b.w < 1.5 && !top;
}
