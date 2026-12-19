shader_type spatial;
// Wall of the sandstorm: streaked grains on a funnel, lit from one side.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;
uniform vec3 dark : source_color = vec3(.36, .2, .08);
uniform vec3 lit : source_color = vec3(1., .72, .32);
uniform float power = 1.;
uniform float speed = 1.;
#include "res://Shaders/common.gdshaderinc"
void vertex() { float n = vnoise(vec2(UV.x * 7. + TIME * speed, UV.y * 4.)); VERTEX.xz *= 1. + (n - .5) * .28; }
void fragment() {
	float u = UV.x + TIME * speed * .22 + (1. - UV.y) * .9, n = fbm(vec2(u * 18., UV.y * 5. + u * 2.)), g = vnoise(vec2(u * 160., UV.y * 55.)); float d = smoothstep(.34, .72, n + .1 * g); vec3 w = (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz; float l = clamp(.5 + .5 * dot(normalize(w.xz + .001), vec2(-.6, .7)), 0., 1.);
	vec3 c = mix(dark, lit, l * .75 + .35 * (n - .4) + .25 * step(.72, g)); float face = abs(dot(normalize(NORMAL), VIEW)), near = smoothstep(1.2, 4.5, -VERTEX.z); ALBEDO = c; ALPHA = d * (.2 + .65 * (1. - face)) * power * smoothstep(1., .82, UV.y) * smoothstep(0., .08, UV.y) * near;
}
