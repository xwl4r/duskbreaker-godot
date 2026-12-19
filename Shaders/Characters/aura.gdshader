shader_type spatial;
// A flame shell around a fighter: rising licks cut out of scrolling noise.
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .7, .2);
uniform float power = 1.;
#include "res://Shaders/common.gdshaderinc"
void vertex() { float n = vnoise(vec2(UV.x * 14., UV.y * 3. - TIME * 3.4)); VERTEX.xz *= 1. + (n - .4) * .5 * UV.y; }
void fragment() {
	float h = 1. - UV.y, n = fbm2(vec2(UV.x * 12., UV.y * 2.6 + TIME * 2.8)), l = smoothstep(h * .9, h * .9 + .22, n * (1.2 - h * .45) + .06);
	float edge = pow(1. - abs(dot(normalize(NORMAL), VIEW)), 1.5);
	ALBEDO = mix(tint, vec3(1.), l * .35 * (1. - h)) * 1.4; ALPHA = l * (.18 + .6 * edge) * smoothstep(0., .12, UV.y) * smoothstep(1., .55, h) * power;
}
