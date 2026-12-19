shader_type spatial;
// Licking fire around a loft: hot heart, torn rim. UV.y runs nose to tail.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_add, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .35, .08);
uniform float power = 1.;
#include "res://Shaders/common.gdshaderinc"
void vertex() { float n = vnoise(vec2(UV.x * 8., UV.y * 4. - TIME * 7.)); VERTEX += NORMAL * (n - .35) * .22 * UV.y; }
void fragment() { float n = fbm2(vec2(UV.x * 9., UV.y * 3. - TIME * 5.)), face = abs(dot(normalize(NORMAL), VIEW)), a = smoothstep(UV.y * .85 - .1, UV.y * .85 + .18, n * .8 + face * .25); ALBEDO = mix(tint, vec3(1., .92, .6), smoothstep(.35, 1., face * (1. - UV.y) + n * .35)) * 1.6; ALPHA = a * (.35 + .65 * face) * power; }
