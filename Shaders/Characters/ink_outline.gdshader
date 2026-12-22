shader_type spatial;
// Inverted hull: the mesh again, pushed out along its normals by a near-constant screen width.
render_mode cull_front, unshaded, shadows_disabled, fog_disabled;
uniform vec3 ink : source_color = vec3(.06, .03, .05);
uniform float width = 1.;
uniform vec3 glow : source_color = vec3(0.);
uniform float dissolve = 0.;
void vertex() {
	float d = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.)).xyz);
	VERTEX += NORMAL * width * .0014 * clamp(d, .8, 14.) * COLOR.a;
}
void fragment() { if (dissolve > .3) discard; ALBEDO = ink + glow; }
