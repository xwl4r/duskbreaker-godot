shader_type spatial;
// Glowing frost cracks racing out over the floor.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;
uniform float progress = 0.;
uniform float fade = 1.;
uniform vec3 glow : source_color = vec3(.35, .85, 1.);
#include "res://Shaders/common.gdshaderinc"
void fragment() {
	vec2 p = (UV * 2. - 1.); float r = length(p), a = atan(p.y, p.x), n = fbm2(p * 5.), reach = progress * (1. + .25 * n) ; vec2 v = voronoi_edge(p * 5. + n), w = voronoi_edge(p * 14. + 3.);
	float ray = abs(fract(a / 6.2832 * 7. + fbm2(vec2(r * 4., floor(a / 6.2832 * 7.))) * .5) - .5) * 2.; float spine = 1. - smoothstep(0., .10 * (1.2 - r), 1. - ray), crack = max(1. - smoothstep(0., .07, v.x), spine), small = (1. - smoothstep(0., .04, w.x)) * .5;
	float on = smoothstep(reach, reach - .06, r) * step(r, 1.), front = on * smoothstep(reach - .16, reach, r); float ice = on * smoothstep(.2, .7, n + .35 * (1. - r));
	vec3 c = mix(vec3(.12, .3, .5), vec3(.36, .6, .78), n); c = mix(c, glow * (1.25 + .3 * sin(TIME * 5. + r * 12.)), clamp(crack + front, 0., 1.)); c += glow * small * .2;
	ALBEDO = c; ALPHA = clamp(ice * .75 + crack * on + small * on * .6 + front * .7, 0., 1.) * fade * (1. - smoothstep(.85, 1., r));
}
