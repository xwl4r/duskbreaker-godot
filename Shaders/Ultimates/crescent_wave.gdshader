shader_type spatial;
// Flying crescent cut. UV.x along the arc, UV.y from the leading edge back.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_add, fog_disabled;
uniform vec3 tint : source_color = vec3(.7, .42, 1.);
uniform float power = 1.;
#include "res://Shaders/common.gdshaderinc"
void fragment() { float arc = pow(sin(3.1416 * UV.x), .7), y = UV.y / max(arc, .02), n = fbm2(vec2(UV.x * 14., UV.y * 3. - TIME * 6.)); float edge = smoothstep(.1, 0., abs(y - .07)), tail = smoothstep(1., .1, y + n * .6); ALBEDO = mix(tint, vec3(1.), edge) * (1.3 + edge * 1.6); ALPHA = clamp(edge + tail * .75, 0., 1.) * step(y, 1.) * power; }
