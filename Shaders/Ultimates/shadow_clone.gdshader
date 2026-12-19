shader_type spatial;
// Translucent clone made of violet smoke.
render_mode unshaded, cull_back, depth_draw_always, shadows_disabled, blend_mix;
uniform float fade = 1.;
uniform vec3 tint : source_color = vec3(.56, .33, 1.);
#include "res://Shaders/common.gdshaderinc"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() { float f = pow(1. - clamp(dot(NORMAL, VIEW), 0., 1.), 2.), n = vnoise(lp.xy * 13. + vec2(0., -TIME * 2.) + lp.z * 9.); if (n > fade * 1.15) discard; float lip = smoothstep(fade * 1.15 - .14, fade * 1.15, n) * step(fade, .98); ALBEDO = mix(vec3(.03, .01, .08), tint * 1.6, clamp(f * 1.1 + lip, 0., 1.)); ALPHA = .55 + .4 * f; }
