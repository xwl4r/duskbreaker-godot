shader_type spatial;
// Cel shading for fighters. UV2.x picks the surface: 0 atlas, 1 plain colour, 2 emissive, 3 hair. UV2.y is baked occlusion.
render_mode cull_disabled, ambient_light_disabled, shadows_disabled;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 palette = vec4(1., 1., 1., 0.); // rgb tint, a = strength
uniform vec3 element : source_color = vec3(1., .7, .2);
uniform vec3 shade_tint : source_color = vec3(.62, .52, .70);
uniform vec3 rim_color : source_color = vec3(.9, .75, .6);
uniform float rim_strength = 1.;
uniform float flash = 0.;
uniform vec3 flash_color : source_color = vec3(1., .96, .88);
uniform float awaken = 0.;
uniform float emissive_boost = 1.;
uniform float fill = .2;
uniform float dissolve = 0.;
uniform float silhouette = 0.; // 1 = flat ink shape for finishing frames
uniform float frost = 0.;
varying vec3 local;

#include "res://Shaders/common.gdshaderinc"

void vertex() { local = VERTEX; }

void fragment() {
	int kind = int(UV2.x + .5);
	vec4 tex = kind == 0 ? texture(albedo_tex, UV) : vec4(1.);
	if (tex.a < .45) discard;
	if (dissolve > 0. && vnoise(local.xy * 22. + local.z * 17.) < dissolve) discard;
	vec3 c = tex.rgb * COLOR.rgb;
	if (palette.a > 0.) {
		float l = dot(c, vec3(.3, .59, .11)), mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
		// skin keeps its own colour: warm, bright, mildly saturated
		float skin = kind == 0 ? smoothstep(.02, .10, c.r - c.b) * smoothstep(.22, .36, l) * (1. - smoothstep(.55, .75, (mx - mn) / (mx + .001))) : 0.;
		c = mix(c, l * palette.rgb * 1.35, palette.a * (1. - .85 * skin));
	}
	c = mix(c, mix(vec3(.35, .62, .85), vec3(.9, .98, 1.), dot(c, vec3(.33))), frost);
	c = mix(vec3(dot(c, vec3(.3, .59, .11))), c, 1.14); // a little more colour: skin and hair were washing out
	c *= mix(1., .6, smoothstep(.4, .95, dot(c, vec3(.3, .59, .11)))); // white cloth stays below the glow threshold and keeps its folds
	ALBEDO = c;
	ROUGHNESS = kind == 3 ? .35 : kind == 1 ? .12 : .75;
	SPECULAR = kind == 3 ? .5 : kind == 1 ? .14 : 0.;
	float fres = pow(1. - clamp(dot(NORMAL, VIEW), 0., 1.), 3.);
	float band = smoothstep(.28, .42, fres);
	vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.)).xyz;
	vec3 e = c * (fill + .10 * max(0., up.y)) * mix(vec3(1.), shade_tint, .5) * (1. - .35 * UV2.y);
	e += band * rim_strength * mix(rim_color * (.25 + c), element * 1.7, awaken) * (.55 + .45 * max(0., up.y + .35));
	if (kind == 2) e += c * 2.6 * emissive_boost;
	if (awaken > 0.) e += element * awaken * (.12 + .5 * fres) * (.8 + .2 * sin(TIME * 9. + local.y * 7.));
	e = mix(e, flash_color * 1.2, flash);
	EMISSION = mix(e, vec3(.004, .003, .008), silhouette);
	ALBEDO = mix(ALBEDO, vec3(0.), max(silhouette, flash * .25));
}

void light() {
	float ndl = dot(NORMAL, LIGHT), a = ATTENUATION;
	// two steps: shade -> half tone -> lit
	// hard-edged cel steps: the edge is about two pixels wide whatever the surface angle
	float edge = max(fwidth(ndl), .004);
	float lit = smoothstep(.04 - edge, .04 + edge, ndl) * smoothstep(.36, .44, a), half_tone = smoothstep(-.3 - edge, -.3 + edge, ndl);
	vec3 ramp = mix(shade_tint * shade_tint * .6, shade_tint * .85, half_tone); ramp = mix(ramp, vec3(.84), lit);
	DIFFUSE_LIGHT += ramp * LIGHT_COLOR / PI * (LIGHT_IS_DIRECTIONAL ? 1. : a);
	float s = pow(max(0., dot(NORMAL, normalize(LIGHT + VIEW))), mix(90., 22., ROUGHNESS));
	SPECULAR_LIGHT += smoothstep(.42, .5, s) * SPECULAR_AMOUNT * .55 * lit * LIGHT_COLOR / PI;
}
