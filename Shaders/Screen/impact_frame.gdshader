shader_type canvas_item;
// Two-tone ink frame for the biggest hits: the rendered picture reduced to paper and ink.
uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;
uniform float power = 0.;
uniform float invert = 0.;
uniform vec4 paper : source_color = vec4(1., .95, .86, 1.);
uniform vec4 ink : source_color = vec4(.05, .02, .08, 1.);
void fragment() { float l = dot(texture(screen, SCREEN_UV).rgb, vec3(.3, .59, .11)), s = smoothstep(.3, .36, l); COLOR = vec4(mix(ink.rgb, paper.rgb, mix(s, 1. - s, invert)), power); }
