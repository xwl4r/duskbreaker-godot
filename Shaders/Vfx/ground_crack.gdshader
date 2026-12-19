shader_type spatial;
// Impact crater on a floor quad: broken plates, dark fissures, a glow that cools down.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform float age = 0.;      // 0..1 over its life
uniform float seed = 0.;
uniform vec3 heat : source_color = vec3(1., .6, .2);
uniform float heat_amount = 1.;
uniform vec3 dirt : source_color = vec3(.07, .05, .07);
#include "res://Shaders/common.gdshaderinc"
void fragment() {
	vec2 p = UV * 2. - 1.; float r = length(p), a = atan(p.y, p.x), grow = smoothstep(0., .03, age); vec2 v = voronoi_edge(p * 3.2 + seed * 17.); float spokes = abs(fract(a / 6.2832 * 9. + vnoise(vec2(r * 5., seed * 9.)) * .55) - .5) * 2.; float reach = (.55 + .45 * hash11(floor(a / 6.2832 * 9.) + seed)) * grow;
	float crack = max(1. - smoothstep(.0, .05 * (1.1 - r), v.x) , (1. - smoothstep(.0, .12 * (1. - r / reach), 1. - spokes)) * step(r, reach)) * step(r, reach * (.75 + .25 * v.y)); float bowl = (1. - smoothstep(.1, .45, r)) * .55; float fade = 1. - smoothstep(.7, 1., age);
	float hot = crack * heat_amount * (1. - smoothstep(.0, .35, age)) * (1. - r); ALBEDO = mix(dirt, heat * 2.2, clamp(hot, 0., 1.)); ALPHA = clamp(crack * .9 + bowl, 0., 1.) * fade * (1. - smoothstep(.85, 1., r));
}
