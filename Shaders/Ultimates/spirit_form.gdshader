shader_type spatial;
// Body of an elemental creature or projectile: streaming energy with bright edges. grain adds sand texture.
render_mode cull_disabled, unshaded, depth_draw_always, shadows_disabled, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .71, .18);
uniform vec3 dark : source_color = vec3(.45, .2, .03);
uniform float grain = 0.;
uniform float power = 1.2;
uniform float dissolve = 0.;
varying vec3 lp;
#include "res://Shaders/common.gdshaderinc"
void vertex() { lp = VERTEX; float n = vnoise(lp.xz * 6. + TIME * 3.); VERTEX += NORMAL * (n - .5) * .03; }
void fragment() {
	float n = fbm2(vec2(lp.x * 5. + lp.y * 3., lp.z * 4. + TIME * 4.)), g = vnoise(lp.xz * 60. + lp.y * 40.); if (n * .9 + g * .1 < dissolve) discard; float f = pow(1. - abs(dot(normalize(NORMAL), VIEW)), 2.2); vec3 c = mix(dark, tint, smoothstep(.2, .75, n + COLOR.r * .5 - grain * .35 * g)); c = mix(c, mix(tint, vec3(1.), .4) * 1.15, clamp(f * .7 + smoothstep(.66, .9, n) * .4, 0., 1.)); ALBEDO = c * power; ALPHA = 1.;
}
