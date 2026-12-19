shader_type spatial;
// One sprite for all pooled particles. CUSTOM: x age 0..1, y shape (0 glow, 1 spark, 2 smoke, 3 shard, 4 ring, 5 star, 6 leaf, 7 stroke), z seed. Fades near the camera.
render_mode blend_premul_alpha, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
varying flat vec4 data; varying vec4 col; varying float near_fade;
#include "res://Shaders/common.gdshaderinc"
void vertex() { data = INSTANCE_CUSTOM; col = COLOR; vec3 c = (VIEW_MATRIX * MODEL_MATRIX[3]).xyz; near_fade = smoothstep(.7, 2.6, -c.z); }
void fragment() {
	vec2 p = UV * 2. - 1.; float age = data.x, r = length(p), a = 0., add = 1.; vec3 c = col.rgb; int s = int(data.y + .5);
	if (s == 0) { a = exp(-r * r * 4.5) * (1. - smoothstep(.8, 1., r)); c = mix(c, vec3(1.), a * a * .5); }
	else if (s == 1) { float w = 1. - abs(p.x); a = smoothstep(0., .35, w * .9 - abs(p.y) * 1.2) * w; c = mix(c, vec3(1.), smoothstep(.45, .9, w - abs(p.y))); }
	else if (s == 2) { float n = fbm2(p * 1.6 + data.z * 31. + age * .6); a = smoothstep(.0, .3, (1. - r) * 1.15 - n * .55 - age * .35) * (1. - smoothstep(.72, .98, r)); c *= .82 + .3 * step(.1, n - .35 - p.y * .25); add = 0.; }
	else if (s == 3) { float k = max(abs(p.x * 1.6 + p.y * .4), abs(p.y * .9 - p.x * .5)); a = 1. - smoothstep(.72, .78, k); c *= .7 + .9 * step(0., p.x + p.y * .6); add = .3; }
	else if (s == 4) { float rr = .92, th = .07 * (1. - age) + .006; a = smoothstep(th, th * .3, abs(r - rr + th)) * (1. - age) * .85; c = mix(c, vec3(1.), .2); }
	else if (s == 5) { float an = atan(p.y, p.x) + data.z * 6.3, sp = pow(abs(cos(an * 2.5)), 9.) * .8 + pow(abs(cos(an * 4. + 1.)), 16.) * .45 + .16; a = smoothstep(sp, sp * .5, r) * (1. - age * age); c = mix(c, vec3(1.), smoothstep(sp * .6, .0, r) * .8); }
	else if (s == 6) { float w = .42 * sin(3.1416 * clamp(p.x * .5 + .5, 0., 1.)); a = step(abs(p.y + .12 * p.x * p.x), w); c *= .75 + .4 * step(0., p.y); add = 0.; }
	else { float w = .2 * (1. - p.x * p.x) * (1. - age * .8); float n = vnoise(vec2(p.x * 3. + data.z * 9., p.y * 12.)); a = smoothstep(0., .05, w - abs(p.y) - n * .07); c = mix(c, vec3(1.), smoothstep(.04, .14, w - abs(p.y)) * .85); }
	a *= col.a * near_fade; ALBEDO = c * a; ALPHA = a * (1. - add);
}
