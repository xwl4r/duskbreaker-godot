shader_type spatial;
// Petal of living fire: ember veins run from the root, the rim burns away. UV.y runs root to tip.
render_mode unshaded, cull_disabled, depth_draw_always, shadows_disabled, blend_mix;
uniform float burn = 0.;
uniform float heat = 1.;
uniform vec3 root : source_color = vec3(1., .78, .25);
uniform vec3 mid : source_color = vec3(1., .22, .04);
uniform vec3 tip : source_color = vec3(.72, .02, .06);
#include "res://Shaders/common.gdshaderinc"
void vertex() { VERTEX += NORMAL * sin(TIME * 3. + UV.y * 5. + UV.x * 3.) * .02 * UV.y; }
void fragment() {
	float e = abs(UV.x - .5) * 2., t = UV.y, n = fbm2(vec2(UV.x * 5., t * 4. - TIME * 1.6)); float vein = smoothstep(.1, .0, abs(fract(UV.x * 7. + (UV.x - .5) * t * 2.) - .5) * (.4 + t)) * (1. - t);
	if (n * .8 + t * .35 + pow(e, 4.) * .25 > 1.18 - burn * 1.1) discard; vec3 c = mix(root, mid, smoothstep(0., .5, t + (n - .5) * .3)); c = mix(c, tip, smoothstep(.45, 1., t + (n - .5) * .3)); float rim = smoothstep(.6, 1., e) + smoothstep(.82, 1., t);
	float f = pow(1. - abs(dot(normalize(NORMAL), VIEW)), 2.); ALBEDO = (c * (.85 + .5 * n) + root * (vein * .8 + rim * .7 + f * .5)) * heat; ALPHA = 1.;
}
