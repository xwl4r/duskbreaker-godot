shader_type spatial;
// Expanding ground ring or air shell with torn edges.
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .8, .4);
uniform float age = 0.;
#include "res://Shaders/common.gdshaderinc"
void fragment() { vec2 p = UV * 2. - 1.; float r = length(p), a = atan(p.y, p.x), front = 1. - pow(1. - age, 3.), n = vnoise(vec2(a * 5., age * 4.)) * .12, x = r - front * .9 + n, b = smoothstep(.16 * (1. - age) + .02, 0., abs(x)) + .3 * smoothstep(.5, 0., -x) * step(x, 0.) * vnoise(vec2(a * 12., r * 3.)); ALBEDO = mix(tint, vec3(1.), .3 * b) * 1.05; ALPHA = .75 * b * (1. - age) * step(r, 1.); }
