shader_type spatial;
// A jagged tear in space. UV.x along the cut, UV.y across. open widens it, burst detonates it.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_premul_alpha, fog_disabled;
uniform float open = 0.;
uniform float burst = 0.;
uniform float seed = 0.;
uniform vec3 edge : source_color = vec3(.7, .42, 1.);
#include "res://Shaders/common.gdshaderinc"
void vertex() { VERTEX += NORMAL * (vnoise(vec2(UV.x * 9. + seed * 7., floor(TIME * 14.))) - .5) * .06 * open; }
void fragment() {
	float t = UV.x, y = abs(UV.y - .5) * 2., taper = pow(sin(3.1416 * t), .55), jag = (vnoise(vec2(t * 34. + seed * 31., 2.)) - .5) * .5 + (vnoise(vec2(t * 90. + seed * 13., 7.)) - .5) * .25, w = taper * (.34 + .2 * jag) * open * (1. + burst * 2.2), drawn = step(t, open * 1.6);
	float core = 1. - smoothstep(w * .72, w * .8 + .01, y), rim = smoothstep(.34, 0., y - w) * (1. - core), hot = smoothstep(.07, 0., abs(y - w * .85)); vec3 stars = vec3(.5, .4, 1.) * step(.975, hash21(floor(SCREEN_UV * vec2(240., 135.)) + seed)) * .8, inner = mix(vec3(.02, .004, .05), vec3(.12, .03, .28), fbm2(SCREEN_UV * 8. + TIME * .3)) + stars;
	inner = mix(inner, vec3(1.), burst); float fade = 1. - smoothstep(.55, 1., burst); float a = core * drawn * fade; vec3 c = inner * a + (edge * rim * .5 + mix(edge, vec3(1.), .6) * hot * 1.3) * step(.01, open) * drawn * taper * fade * (1. + burst * 3.);
	ALBEDO = c; ALPHA = a;
}
