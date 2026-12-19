shader_type spatial;
// Moonlit water: mirrored view, two scrolling wave layers, moon path, foam at the rim, and up to eight live ripples from footsteps and impacts.
render_mode ambient_light_disabled, cull_back, specular_disabled;
uniform sampler2D mirror : source_color, filter_linear, repeat_disable, hint_default_black;
uniform float mirror_amount = 0.;
uniform vec3 deep : source_color = vec3(.02, .04, .12);
uniform vec3 shallow : source_color = vec3(.10, .16, .34);
uniform vec3 sky_tint : source_color = vec3(.42, .38, .62);
uniform vec3 moon_color : source_color = vec3(.95, .92, 1.);
uniform vec3 moon_dir = vec3(-.22, .3, 1.);
uniform vec4 ripples[8]; // x, z, age, strength
uniform float detail = 1.;
varying vec3 wp;
#include "res://Shaders/common.gdshaderinc"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; }
float waves(vec2 p) { return fbm2(p * .5 + TIME * vec2(.12, .07)) * .6 + fbm2(p * 1.7 - TIME * vec2(.1, .16)) * .3; }
void fragment() {
	vec2 p = wp.xz; float e = .12, h = waves(p); vec2 g = vec2(waves(p + vec2(e, 0.)) - h, waves(p + vec2(0., e)) - h) / e; float foam = 0.;
	for (int i = 0; i < 8; i++) { vec4 r = ripples[i]; if (r.w <= 0.) continue; vec2 d = p - r.xy; float l = length(d) + .001, x = l - r.z * 3.2, k = exp(-x * x * 9.) * r.w * exp(-r.z * 1.5); g += d / l * cos(x * 11.) * k * 1.6; foam += k * smoothstep(.5, 1., cos(x * 11.)); }
	vec3 n = normalize(vec3(-g.x * .22, 1., -g.y * .22)), v = normalize(CAMERA_POSITION_WORLD - wp); float fr = .04 + .96 * pow(1. - max(0., dot(n, v)), 4.);
	vec3 refl = sky_tint * (.35 + .65 * smoothstep(0., 1., 1. - v.y));
	if (mirror_amount > 0.) refl = mix(refl, texture(mirror, vec2(1. - SCREEN_UV.x, SCREEN_UV.y) + n.xz * .06).rgb, mirror_amount);
	vec3 c = mix(mix(deep, shallow, h), refl, clamp(fr + .5 * mirror_amount, 0., 1.)); vec3 hv = normalize(v + normalize(moon_dir)); float s = pow(max(0., dot(n, hv)), 240.); c += moon_color * smoothstep(.25, .6, s) * .9;
	c += moon_color * smoothstep(.93, .97, vnoise(p * 3.1 + g * 2.)) * .12 * detail; c += vec3(.6, .7, .95) * clamp(foam, 0., 1.) * .5;
	ALBEDO = vec3(0.); EMISSION = c; ROUGHNESS = 1.;
}
