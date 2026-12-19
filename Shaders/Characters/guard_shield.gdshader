shader_type spatial;
// Guard sphere: health 1..0 runs cyan -> amber -> crimson while cracks spread; burst > 0 throws the pieces outward.
render_mode blend_mix, unshaded, cull_back, depth_draw_never, shadows_disabled, fog_disabled;
uniform float health = 1.;
uniform float hit = 0.;
uniform float burst = 0.;
uniform float gold = 0.;
uniform float alpha = 1.;
#include "res://Shaders/common.gdshaderinc"
varying float cell;
void vertex() { cell = hash21(floor(UV * vec2(14., 8.))); VERTEX += NORMAL * burst * (.5 + cell * 1.7); VERTEX.y -= burst * burst * cell * 1.2; }
void fragment() {
	vec3 col = health > .5 ? mix(vec3(1., .62, .12), vec3(.2, .85, 1.), (health - .5) * 2.) : mix(vec3(1., .09, .12), vec3(1., .62, .12), health * 2.);
	col = mix(col, vec3(1., .82, .28), gold);
	vec2 v = voronoi_edge(UV * vec2(11., 6.)); float damage = 1. - health;
	float crack = (1. - smoothstep(.0, .035 + .03 * damage, v.x)) * step(v.y, damage * 1.25);
	float f = pow(1. - clamp(dot(NORMAL, VIEW), 0., 1.), 2.4), hex = 1. - smoothstep(.0, .05, voronoi_edge(UV * vec2(26., 14.)).x);
	float a = .05 + .62 * f + hex * .07 + crack * .9 + hit * .35;
	if (burst > 0.) { if (v.x < .03 + burst * .25) discard; a = (.55 + .3 * f) * (1. - burst); }
	ALBEDO = col * (1.1 + crack * 1.6 + hit * 1.2) + gold * .4; ALPHA = clamp(a, 0., 1.) * alpha;
}
