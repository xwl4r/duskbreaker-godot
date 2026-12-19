shader_type canvas_item;
// Ink speed lines closing in from the frame's edge toward a focus point.
uniform float power = 0.;
uniform vec4 tint : source_color = vec4(1.);
uniform vec2 focus = vec2(.5);
uniform float aspect = 1.78;
uniform float density = 90.;
#include "res://Shaders/common.gdshaderinc"
void fragment() { vec2 p = (UV - focus) * vec2(aspect, 1.); float r = length(p), a = atan(p.y, p.x) / 6.2832 + .5, t = floor(TIME * 18.), id = floor(a * density), h = hash21(vec2(id, t)), start = mix(1.25, .42, power) + h * .5, w = abs(fract(a * density) - .5) * 2.; float l = step(.45, hash21(vec2(id * 1.7, t + 3.))) * smoothstep(start, start + .35, r) * smoothstep(1., .55, w + (1. - smoothstep(start, start + .5, r)) * .5); COLOR = vec4(tint.rgb, l * tint.a * power); }
