shader_type spatial;
// A flame shell around a fighter: rising licks cut out of scrolling noise.
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .7, .2);
uniform float power = 1.;
#include "res://Shaders/common.gdshaderinc"
void vertex() { float n = vnoise(vec2(UV.x * 14., UV.y * 3. - TIME * 3.4)); VERTEX.xz *= 1. + (n - .4) * .5 * UV.y; }
void fragment() {
	float h = UV.y, n = fbm2(vec2(UV.x * 12., UV.y * 2.6 + TIME * 2.8)), l = smoothstep(h * .8 + .12, h * .8 + .34, n);
	float edge = pow(abs(dot(normalize(NORMAL), VIEW)), .8);
	ALBEDO = mix(tint, vec3(1.), l * .35 * (1. - h)) * 1.1; ALPHA = l * .62 * edge * smoothstep(0., .06, UV.y) * smoothstep(1., .55, h) * power;
}
