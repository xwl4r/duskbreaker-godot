shader_type spatial;
// Rune drawn on the ground stroke by stroke: rings, ticks, and a ring of original glyphs built from short bars.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_add;
uniform vec3 tint : source_color = vec3(1., .4, .15);
uniform float progress = 1.;
uniform float fade = 1.;
uniform float sides = 6.;
uniform float spin = .25;
#include "res://Shaders/common.gdshaderinc"
float ring(float r, float at, float w) { return smoothstep(w, w * .3, abs(r - at)); }
void fragment() {
	vec2 p = UV * 2. - 1.; float r = length(p), a0 = atan(p.y, p.x), a = a0 + TIME * spin, sweep = step(fract(a0 / 6.2832 + .25), progress * 1.02); float m = ring(r, .95, .014) + ring(r, .9, .008) + ring(r, .66, .01) + ring(r, .3, .012);
	float n = sides * 4., c = fract(a / 6.2832 * n), id = floor(mod(a / 6.2832 * n, n)); vec2 g = vec2(c - .5, (r - .78) / .17); vec2 cell = floor((g + .5) * vec2(5., 5.)); float bar = step(.5, hash21(vec2(abs(cell.x - 2.), cell.y) + id * 3.1)) * step(abs(g.x), .36) * step(abs(g.y), .5); m += bar * .9;
	float b = -TIME * spin * 1.4; for (int i = 0; i < 2; i++) { float s = 6.2832 / sides, t = mod(a0 + b + float(i) * s * .5, s) - s * .5; m += smoothstep(.012, .004, abs(r * cos(t) - .6 * cos(s * .5))) * step(r, .62); } m += smoothstep(.02, 0., abs(sin(a * sides * .5)) * r) * step(.3, r) * step(r, .6) * .5;
	m = clamp(m, 0., 1.) * sweep; float glow = exp(-abs(r - .78) * 6.) * .18 * progress; ALBEDO = mix(tint, vec3(1.), m * .35) * 1.6; ALPHA = (m + glow) * fade * step(r, 1.);
}
