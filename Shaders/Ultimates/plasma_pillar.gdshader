shader_type spatial;
// Roaring column, used for the fire pillar, the thunder pillar and energy blasts.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_add, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .4, .1);
uniform vec3 core : source_color = vec3(1., .95, .8);
uniform float power = 1.;
uniform float rise = 1.;
uniform float speed = 2.;
uniform float streak = 5.;
#include "res://Shaders/common.gdshaderinc"
void vertex() { float n = vnoise(vec2(UV.x * 9., UV.y * 5. - TIME * speed * 2.)); VERTEX.xz *= (1. + (n - .5) * .35) * mix(.2, 1., power); }
void fragment() {
	float v = 1. - UV.y; float n = fbm2(vec2(UV.x * 10. + v * 3., UV.y * streak + TIME * speed)), m = fbm2(vec2(UV.x * 22. - v * 6., UV.y * streak * 2. + TIME * speed * 1.9)); float face = abs(dot(normalize(NORMAL), VIEW)), head = smoothstep(rise, rise - .1, UV.y);
	float a = smoothstep(.35, .72, n * .75 + m * .4 + face * .18) ; vec3 c = mix(tint, core, smoothstep(.62, 1., n * .7 + m * .4 + face * .12)); ALBEDO = c * (.35 + .6 * a); ALPHA = (a * .7 + .1 + pow(face, 3.) * .12) * power * head * smoothstep(1., .75, UV.y);
}
