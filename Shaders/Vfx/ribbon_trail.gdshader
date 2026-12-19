shader_type spatial;
// Weapon and limb smear. UV.x 0 (new) .. 1 (old), UV.y across the blade.
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .8, .4);
uniform float strength = 1.;
#include "res://Shaders/common.gdshaderinc"
void fragment() {
	float age = UV.x, e = UV.y, streak = vnoise(vec2(e * 16., age * 3.5)), cut = smoothstep(age * 1.05 - .12, age * 1.05 + .1, .25 + .75 * streak * (1.25 - abs(e - .75)));
	float edge = smoothstep(.55, 1., e) * (1. - smoothstep(.97, 1., e)); vec3 c = mix(tint, vec3(1.), edge * (1. - age));
	ALBEDO = c * (1. + edge * 1.6); ALPHA = cut * (1. - age) * (.25 + .6 * e) * strength;
}
