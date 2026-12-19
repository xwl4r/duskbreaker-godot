shader_type spatial;
// Leaves and grass on cards: shape cut from UVs, wind from world position. shape: 0 grass blade, 1 leaf cluster, 2 snow tuft.
render_mode cull_disabled, ambient_light_disabled, shadows_disabled;
uniform int shape = 0;
uniform vec3 root_color : source_color = vec3(.2, .25, .12);
uniform vec3 tip_color : source_color = vec3(.6, .6, .3);
uniform vec3 shade_tint : source_color = vec3(.5, .42, .58);
uniform float wind = 1.;
varying float tint;
#include "res://Shaders/common.gdshaderinc"
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; tint = hash21(o.xz * 3.7); float k = shape == 1 ? 1. : 1. - UV.y; float g = vnoise(o.xz * .22 + TIME * vec2(.55, .3)) - .35;
	vec3 push = vec3(g + .12 * sin(TIME * 3.1 + o.x * 2. + VERTEX.y), 0., g * .6 + .08 * sin(TIME * 2.3 + o.z * 2.)) * wind * (shape == 1 ? .16 : .42) * k * k;
	VERTEX += (inverse(MODEL_MATRIX) * vec4(push, 0.)).xyz; if (shape != 1) NORMAL = normalize((inverse(MODEL_MATRIX) * vec4(0., 1., 0., 0.)).xyz);
}
void fragment() {
	vec3 c = mix(root_color, tip_color, clamp(1. - UV.y + (tint - .5) * .5, 0., 1.));
	if (shape == 0) { float x = abs(UV.x - .5) * 2.; vec2 b = vec2(fract(UV.x * 3.), UV.y); float lean = (b.x - .5) + (1. - b.y) * (hash11(floor(UV.x * 3.) + tint * 9.) - .5) * .5; if (abs(lean) > .34 * b.y * .9 + .015 || x > .98) discard; }
	else if (shape == 1) { vec2 q = UV * 5.; vec2 v = voronoi_edge(q + tint * 20.); float rad = length(UV - .5) * 2.; if (v.x < .05 || rad > .96 - .32 * v.y) discard; c = mix(root_color, tip_color, v.y * .7 + (tint - .3) * .5); }
	else { float rad = length((UV - vec2(.5, 1.)) * vec2(2., 1.2)); if (rad > .9 + .1 * vnoise(UV * 9.)) discard; }
	ALBEDO = c; ROUGHNESS = 1.; SPECULAR = 0.; EMISSION = c * .3 * shade_tint;
}
void light() { float lit = smoothstep(.25, .6, ATTENUATION) * (.55 + .45 * smoothstep(-.2, .2, dot(NORMAL, LIGHT))); DIFFUSE_LIGHT += (LIGHT_IS_DIRECTIONAL ? mix(shade_tint * shade_tint, vec3(1.), lit) : vec3(ATTENUATION * .6)) * LIGHT_COLOR / PI; }
