shader_type spatial;
// Branching bolt. UV.x along the branch (0 at its root), UV.y across, COLOR.r branch delay, COLOR.g width class. Vertices are swollen toward the camera's side axis.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_add, fog_disabled;
uniform vec3 tint : source_color = vec3(1., .31, .6);
uniform float reveal = 1.;
uniform float fade = 1.;
uniform float width = 1.;
#include "res://Shaders/common.gdshaderinc"
void vertex() {
	// NORMAL holds the branch direction: expand across it, facing the camera
	vec3 p = (MODELVIEW_MATRIX * vec4(VERTEX, 1.)).xyz, d = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.)).xyz), s = normalize(cross(d, normalize(p)) + vec3(1e-5)); float jig = floor(TIME * 24.); p += (vec3(hash21(VERTEX.xy * 3. + jig), hash21(VERTEX.yz * 3. + jig), hash21(VERTEX.zx * 3. + jig)) - .5) * .12 * width;
	p += s * (UV.y - .5) * 2. * .2 * width * COLOR.g; POSITION = PROJECTION_MATRIX * vec4(p, 1.);
}
void fragment() { float on = step(COLOR.r + UV.x * .3, reveal * 1.3), y = abs(UV.y - .5) * 2.; float core = smoothstep(.22, .06, y), glow = pow(1. - y, 2.6); float fl = .75 + .25 * hash11(floor(TIME * 30.)); ALBEDO = mix(tint * 1.5, vec3(1.8), core); ALPHA = (core + glow * .55) * on * fade * fl; }
