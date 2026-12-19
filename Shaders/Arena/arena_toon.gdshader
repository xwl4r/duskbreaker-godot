shader_type spatial;
// Arena geometry: vertex colour, painted noise detail from world position, cel ramp. COLOR.a > 0.5 lit surface, below it an emitter.
render_mode cull_back, ambient_light_disabled;
uniform vec3 shade_tint : source_color = vec3(.5, .42, .58);
uniform vec3 rim_color : source_color = vec3(.5, .35, .3);
uniform float rim_strength = 1.;
uniform float detail = 1.;
uniform float moss = 0.;
uniform vec3 moss_color : source_color = vec3(.25, .35, .2);
uniform float emission_scale = 2.4;
uniform float fill = .28;
varying vec3 wp; varying vec3 wn;
#include "res://Shaders/common.gdshaderinc"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.)).xyz); }
void fragment() {
	vec3 c = COLOR.rgb;
	if (COLOR.a < .5) { ALBEDO = vec3(0.); EMISSION = c * emission_scale * (.92 + .08 * sin(TIME * 7. + wp.x * 3.)); }
	else {
		if (detail > 0.) {
			vec2 uv = abs(wn.y) > .6 ? wp.xz : vec2(wp.x + wp.z, wp.y); float n = fbm2(uv * 1.7), g = fbm2(uv * vec2(7., 2.2) + 3.);
			c *= mix(1., .78 + .34 * n + .16 * (step(.55, g) - .5), detail);
			c = mix(c, moss_color * (.7 + .6 * n), moss * smoothstep(.35, .7, wn.y + (n - .5) * .7));
		}
		ALBEDO = c; float f = pow(1. - clamp(dot(NORMAL, VIEW), 0., 1.), 4.);
		EMISSION = c * fill * shade_tint * (1. + .5 * wn.y) + rim_color * rim_strength * smoothstep(.3, .5, f) * (c + .1) * .6;
	}
	ROUGHNESS = .9; SPECULAR = .1;
}
void light() {
	float ndl = dot(NORMAL, LIGHT), lit = smoothstep(.0, .1, ndl) * smoothstep(.25, .6, ATTENUATION);
	DIFFUSE_LIGHT += (LIGHT_IS_DIRECTIONAL ? mix(shade_tint * shade_tint * mix(.6, 1., smoothstep(-.5, .0, ndl)), vec3(1.), lit) : vec3(max(0., ndl) * ATTENUATION)) * LIGHT_COLOR / PI;
}
