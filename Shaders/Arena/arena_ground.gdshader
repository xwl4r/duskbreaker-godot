shader_type spatial;
// Arena floor. kind: 0 shrine flagstones and leaves, 1 desert ruins, 2 glacier, 3 lake shore.
render_mode ambient_light_disabled, cull_back;
uniform int kind = 0;
uniform vec3 base : source_color = vec3(.4, .33, .35);
uniform vec3 alt : source_color = vec3(.3, .24, .28);
uniform vec3 line : source_color = vec3(.16, .11, .15);
uniform vec3 edge : source_color = vec3(.35, .26, .2);
uniform vec3 shade_tint : source_color = vec3(.5, .42, .58);
uniform float detail = 1.;
uniform vec3 glow : source_color = vec3(1., .7, .3);
uniform float ring_radius = 16.6;
varying vec3 wp;
#include "res://Shaders/common.gdshaderinc"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; }
void fragment() {
	vec2 p = wp.xz; float r = length(p), a = atan(p.x, p.y), n = fbm(p * .55), fine = fbm2(p * 5.), w = fwidth(r) + .004; vec3 c; float gloss = 0.; vec3 em = vec3(0.);
	float inside = 1. - smoothstep(ring_radius, ring_radius + .5, r + (n - .5) * 1.2);
	if (kind == 0) {
		// concentric flagstones
		float ring = floor(r / 1.9), count = max(6., floor(ring * 6.2832 * 1.9 / 2.3)), off = hash11(ring) * 6.28; vec2 cell = vec2(fract((a + off) / 6.2832 * count), fract(r / 1.9)); float id = hash21(vec2(ring, mod(floor((a + off) / 6.2832 * count), count)));
		vec2 g = min(cell, 1. - cell) * vec2(6.2832 * max(r, .6) / count, 1.9); float joint = smoothstep(.02, .02 + w + .035, min(g.x, g.y) - .015 * fine);
		c = mix(base, alt, id * .8) * (.8 + .35 * n + .1 * step(.62, fine)); c = mix(line, c, joint);
		float seal = smoothstep(.07, .05, abs(r - 5.4)) + smoothstep(.05, .03, abs(r - 5.05)) + smoothstep(.05, .035, abs(abs(fract(a / 6.2832 * 12.) - .5) * 6.2832 * r / 12. - .02)) * step(5.4, r) * step(r, 6.6); c = mix(c, c * .45 + glow * .18, clamp(seal, 0., 1.) * .8 * joint);
	} else if (kind == 1) {
		vec2 q = p / 2.6 + vec2(0., step(1., mod(floor(p.x / 2.6), 2.)) * .5); vec2 f = fract(q); float id = hash21(floor(q)); float joint = smoothstep(.0, .05, min(min(f.x, 1. - f.x), min(f.y, 1. - f.y)) - .02 * fine);
		vec3 tile = mix(base, alt, id) * (.82 + .3 * n); tile = mix(line, tile, joint); float dune = smoothstep(.42, .62, n + .12 * smoothstep(8., 17., r)); vec3 sand = edge * (.92 + .1 * sin(p.x * 5. + p.y * 2.2 + n * 14.)); c = mix(tile, sand, dune);
		float moon = smoothstep(.09, .05, abs(r - 4.6)) + (1. - smoothstep(0., .06, max(r - 4.0, 3.5 - length(p - vec2(1.5, .6))))); em = glow * clamp(moon, 0., 1.) * (1. - dune) * .16; c = mix(c, c * 1.35 + glow * .06, clamp(moon, 0., 1.) * (1. - dune) * .7);
	} else if (kind == 2) {
		vec2 v = voronoi_edge(p * .42 + n * .5), v2 = voronoi_edge(p * 1.6 + 9.); float big = 1. - smoothstep(.0, .05, v.x), small = (1. - smoothstep(.0, .03, v2.x)) * step(.6, v2.y);
		c = mix(base, alt, n) * (.9 + .2 * v.y); c = mix(c, line, big * .75 + small * .3); c = mix(c, vec3(.58, .73, .88) * (.9 + .22 * fbm2(p * 2.3)), smoothstep(.5, .66, n + .1 * fine) * .85); // blue-tinted snow with drifts, not white gloss = 1. - smoothstep(.5, .66, n); em = glow * big * .22 * (.7 + .3 * sin(TIME * 1.4 + p.x * .5));
	} else {
		vec2 v = voronoi_edge(p * .8); c = mix(base, alt, v.y) * (.78 + .4 * n); c = mix(line, c, smoothstep(.02, .09, v.x)); c = mix(c, edge, smoothstep(.55, .72, n) * .6); gloss = .7 * smoothstep(.5, .3, n);
		float rune = smoothstep(.06, .03, abs(r - 6.2)) + smoothstep(.04, .02, abs(r - 6.5)) + smoothstep(.07, .04, abs(length(p - 4.1 * normalize(p + .0001)) - .01)) * step(.82, fract(a / 6.2832 * 8.)); em = glow * clamp(rune, 0., 1.) * .5 * (.75 + .25 * sin(TIME * 1.1));
	}
	vec3 wild = edge * (.75 + .5 * n + .12 * step(.6, fine)); c = mix(wild, c, inside);
	c = mix(c, c * mix(vec3(1.), vec3(.86), step(.5, fine)), detail * .5);
	ALBEDO = c; ROUGHNESS = mix(.95, .22, gloss * detail); SPECULAR = .25 + .4 * gloss; EMISSION = c * .26 * shade_tint + em * inside;
}
void light() {
	float lit = smoothstep(.2, .62, ATTENUATION) * smoothstep(0., .15, dot(NORMAL, LIGHT));
	DIFFUSE_LIGHT += (LIGHT_IS_DIRECTIONAL ? mix(shade_tint * shade_tint, vec3(1.), lit) : vec3(max(0., dot(NORMAL, LIGHT)) * ATTENUATION)) * LIGHT_COLOR / PI;
	float s = pow(max(0., dot(NORMAL, normalize(LIGHT + VIEW))), mix(220., 12., ROUGHNESS)); SPECULAR_LIGHT += s * SPECULAR_AMOUNT * (1. - ROUGHNESS) * lit * LIGHT_COLOR / PI;
}
