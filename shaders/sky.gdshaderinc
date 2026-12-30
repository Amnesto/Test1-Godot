// 天空照片和霞光、夜空的换算。天空和水面的倒影共用；参数由 SkyPart.FeedSky 填
uniform sampler2D pano : filter_linear_mipmap, repeat_enable;
uniform vec3 sun; uniform vec3 fgc; uniform vec3 glo; uniform vec3 disc; uniform vec3 twa; uniform vec3 twb; uniform vec4 fg;
uniform vec4 tod; // 霞光几成、夜里几成、照片转多少圈、太阳现在的高度（度；照片里是 39）

vec3 photo(vec3 d, float lod) {
	float el = degrees(asin(clamp(d.y, -1., 1.))), az = atan(d.x, -d.z) / 6.2831853 + tod.z; if (el > 0.) el = el < tod.w ? el * 39. / tod.w : mix(39., 90., (el - tod.w) / (90. - tod.w));
	// 照片压缩时留下一块块的色差，霞光会把它放大：差得很少的细节换成糊的
	vec2 u = vec2(az, clamp((90. - el) / 94., .002, .998)); vec3 a = textureLod(pano, u, lod).rgb; if (lod > 1.5) return a; vec3 b = (textureLod(pano, u + vec2(.0022, .0012), 3.).rgb + textureLod(pano, u - vec2(.0022, .0012), 3.).rgb + textureLod(pano, u + vec2(-.0012, .0040), 3.).rgb + textureLod(pano, u + vec2(.0012, -.0040), 3.).rgb) * .25, q = a - b; return b + q * smoothstep(.010, .055, max(abs(q.r), max(abs(q.g), abs(q.b))));
}
// 霞光、夜空：照片只用来分出哪里是云、哪里亮
vec3 sky_col(vec3 d, float lod, out float cloud) {
	vec3 p = photo(d, lod), c = p * p * 1.8; float l = dot(c, vec3(.3, .5, .2)); cloud = smoothstep(.58, .90, c.r / max(c.b, 1e-3)); float e = max(d.y, 0.), s = max(dot(d, sun), 0.); vec3 day = c;
	if (tod.x > 0.) {
		float a = dot(normalize(d.xz + 1e-4), normalize(sun.xz)) * .5 + .5; vec3 lo = mix(vec3(.25, .23, .30), twa, a * a * a), mi = mix(vec3(.24, .26, .36), twb, a * a), sk = mix(lo, mi, smoothstep(0., .20, e)); sk = mix(sk, vec3(.12, .17, .30), smoothstep(.10, .72, e));
		vec3 cc = mix(mix(vec3(.15, .145, .19), vec3(.36, .29, .33), smoothstep(.15, 1.2, l)), mix(twb * .42, twa * 1.25 + .10, smoothstep(.12, 1.1, l)), a * a * (1. - .45 * smoothstep(.2, .9, e)));
		c = mix(c, mix(sk, cc, cloud * .95) + glo * pow(s, 14.) * .22, tod.x);
	}
	if (tod.y > 0.) {
		vec3 sk = mix(vec3(.014, .020, .036), vec3(.0045, .0075, .018), smoothstep(0., .7, e)) + disc * pow(s, 18.) * .10, cl = vec3(.026, .031, .043) * (.25 + l) + disc * l * pow(s, 10.) * .16; c = mix(c, mix(sk, cl, cloud * .92), tod.y);
	}
	return mix(c, fgc * (1.12 + .16 * (p.b - .6)), smoothstep(.80, .93, fg.z) * .93);
}

