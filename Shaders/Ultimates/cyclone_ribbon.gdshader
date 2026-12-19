shader_type spatial;
// Wind ribbons winding up a tornado. UV.x along the ribbon, UV.y across.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;
uniform vec3 tint : source_color = vec3(.3, 1., .69);
uniform vec3 light_color : source_color = vec3(.92, 1., .97);
uniform float power = 1.;
uniform float speed = 1.6;
uniform float rise = 1.;
#include "res://Shaders/common.gdshaderinc"
void fragment() {
	float e = abs(UV.y - .5) * 2., s = fbm2(vec2(UV.x * 16. - TIME * speed * 6., UV.y * 4.)), head = smoothstep(rise, rise - .08, UV.x); float cut = smoothstep(.36, .56, s * (1.25 - e * e)); float line = smoothstep(.12, 0., abs(fract(UV.y * 5. + s) - .5));
	vec3 c = mix(tint * .75, light_color, smoothstep(.5, .85, s) * .7 + line * .12); ALBEDO = c * .8; ALPHA = cut * head * (1. - e * e) * smoothstep(0., .04, UV.x) * smoothstep(1., .85, UV.x) * smoothstep(1., 3.5, -VERTEX.z) * power * .42;
}
