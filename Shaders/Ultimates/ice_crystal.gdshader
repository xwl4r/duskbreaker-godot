shader_type spatial;
// Faceted ice: refracts the scene behind it, Fresnel edges, buried cracks, facet glints. grow raises it out of the ground, crack fills it with fractures.
render_mode cull_back, depth_draw_always, shadows_disabled, ambient_light_disabled, specular_disabled;
uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform vec3 deep : source_color = vec3(.05, .28, .5);
uniform vec3 pale : source_color = vec3(.75, .95, 1.);
uniform float grow = 1.;
uniform float crack = 0.;
uniform float clear = .55;
varying vec3 lp; varying float h;
#include "res://Shaders/common.gdshaderinc"
void vertex() { lp = VERTEX; h = COLOR.r; float k = smoothstep(0., 1., clamp(grow * 1.6 - COLOR.g * .6, 0., 1.)); VERTEX.y = mix(-.4, VERTEX.y, k); VERTEX.xz *= mix(.3, 1., k); if (grow <= COLOR.g * .375) VERTEX = vec3(0., -50., 0.); }
void fragment() {
	float ndv = clamp(dot(NORMAL, VIEW), 0., 1.), f = pow(1. - ndv, 2.6); vec2 bend = NORMAL.xy * (.05 + .05 * (1. - ndv));
	vec3 back = textureLod(screen, clamp(SCREEN_UV - bend, .001, .999), 1.2).rgb; back.r = back.r * .82; vec2 v = voronoi_edge(lp.xy * 2.2 + lp.z * 1.7 + NORMAL.xy * 3.);
	float vein = 1. - smoothstep(0., .05, v.x), frac = (1. - smoothstep(0., .02 + .05 * crack, voronoi_edge(lp.xy * 5. + lp.zx * 3.).x)) * smoothstep(v.y * .8, v.y * .8 + .1, crack);
	vec3 c = mix(deep, back * vec3(.7, .95, 1.08), clear * ndv) + deep * .35 * v.y; c = mix(c, pale, clamp(f * 1.1 + vein * .16, 0., 1.)); c += pale * frac * 1.5;
	vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz; float glint = step(.965, hash21(floor(up.xz * 9.) + floor(up.y * 7.))) * pow(max(0., sin(TIME * 2.4 + up.x * 17. + up.z * 9.)), 18.); c += vec3(1.) * glint * 1.4 + pale * smoothstep(.55, .95, up.y) * .25;
	ALBEDO = vec3(0.); EMISSION = c; ALPHA = .98;
}
