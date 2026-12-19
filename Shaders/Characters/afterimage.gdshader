shader_type spatial;
render_mode blend_add, unshaded, cull_back, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 tint : source_color = vec3(.4, .7, 1.);
uniform float fade = 1.;
void fragment() { float f = 1. - clamp(dot(NORMAL, VIEW), 0., 1.); ALBEDO = tint * (.25 + 1.3 * f * f); ALPHA = fade * (.22 + .6 * f); }
