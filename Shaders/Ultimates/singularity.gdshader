shader_type spatial;
// Gravity well on a camera-facing sheet: bends the scene inward around a black heart with a spinning accretion swirl.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix, fog_disabled;
uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;
uniform float power = 1.;
uniform vec3 tint : source_color = vec3(.56, .33, 1.);
#include "res://Shaders/common.gdshaderinc"
void fragment() {
	vec2 p = UV * 2. - 1.; float r = length(p), a = atan(p.y, p.x), hole = .2 * power, k = power * .22 / max(r, .12) * smoothstep(1., .35, r); vec2 dir = p / max(r, .001); vec2 uv = SCREEN_UV + vec2(dir.x, -dir.y) * k * .35 * vec2(VIEWPORT_SIZE.y / VIEWPORT_SIZE.x, 1.);
	vec3 c = textureLod(screen, clamp(uv, .001, .999), 0.).rgb; float sw = fbm2(vec2(a * 1.6 + 3. / max(r, .08) + TIME * 3., r * 5. - TIME * 1.5)), arms = smoothstep(.45, .8, sw) * smoothstep(.95, .25, r) * smoothstep(hole * .8, hole * 1.4, r); float ring = smoothstep(.05, 0., abs(r - hole * 1.12));
	c = mix(c, c * .35, smoothstep(.9, .2, r) * power); c += tint * arms * 1.7 * power + mix(tint, vec3(1.), .6) * ring * 2.6 * power; c *= smoothstep(hole * .92, hole * 1.02, r); ALBEDO = c; ALPHA = smoothstep(1., .88, r) * step(.01, power);
}
