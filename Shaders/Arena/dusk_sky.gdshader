shader_type sky;
// Painted sky for every arena, and the dramatic skies of the ultimates (storm, eclipse, twilight).
uniform vec3 top : source_color = vec3(.2, .16, .29);
uniform vec3 mid : source_color = vec3(.58, .31, .35);
uniform vec3 horizon : source_color = vec3(.88, .61, .42);
uniform vec3 disc_dir = vec3(-.35, .16, 1.);
uniform vec3 disc_color : source_color = vec3(1., .89, .69);
uniform float disc_size = .07;
uniform float is_moon = 0.;
uniform float stars = 0.;
uniform float clouds = .5;
uniform vec3 cloud_lit : source_color = vec3(1., .75, .55);
uniform vec3 cloud_dark : source_color = vec3(.4, .24, .34);
uniform float storm = 0.;
uniform float bolt = 0.;
uniform float eclipse = 0.;       // 0..1 black disc slides over the disc
uniform vec3 corona : source_color = vec3(.55, .33, 1.);
uniform float aurora = 0.;
#include "res://Shaders/common.gdshaderinc"
void sky() {
	vec3 d = normalize(EYEDIR), sd = normalize(disc_dir); float y = d.y;
	vec3 c = mix(horizon, mid, smoothstep(-.02, .22, y)); c = mix(c, top, smoothstep(.14, .72, y)); c = mix(c, horizon * .55, smoothstep(0., -.2, y));
	vec3 right = normalize(cross(vec3(0., 1., 0.), sd)), up = cross(sd, right); vec2 q = vec2(dot(d, right), dot(d, up)) / disc_size; float front = step(0., dot(d, sd)), l = length(q);
	if (stars > 0. && y > 0.) { vec2 g = d.xz / (y + .35) * 46.; vec2 id = floor(g); float h = hash21(id); vec2 o = fract(g) - .5 - (hash22(id) - .5) * .7; c += stars * step(.86, h) * smoothstep(.09, .0, length(o)) * (.5 + .5 * sin(TIME * (1. + h * 3.) + h * 40.)) * smoothstep(.04, .3, y) * vec3(.85, .9, 1.); }
	if (aurora > 0. && y > .02) { float x = atan(d.x, d.z) * 3.; float b = fbm2(vec2(x * 1.4 + TIME * .05, TIME * .07)); float a = smoothstep(.18, .0, abs(y - .2 - b * .26)) * (.5 + .5 * vnoise(vec2(x * 14., TIME * .4))); c += aurora * a * mix(vec3(.15, .8, .6), vec3(.45, .35, .95), b) * .5; }
	// disc: flat shape with a soft halo, no glare
	float disc = front * (1. - smoothstep(.97, 1.02, l)); vec3 dc = disc_color; if (is_moon > 0.) dc *= .82 + .18 * smoothstep(.35, .6, fbm2(q * 2.2 + 5.)); c = mix(c, dc, disc); c += front * disc_color * .16 * exp(-max(0., l - 1.) * 1.3) * (1. - disc) * (1. - eclipse);
	if (eclipse > 0.) {
		vec2 k = q - vec2((1. - eclipse) * 2.6, (1. - eclipse) * .9); float b = length(k), ang = atan(k.y, k.x), dark = front * (1. - smoothstep(.98, 1.03, b));
		float full = smoothstep(.8, 1., eclipse), rays = fbm2(vec2(ang * 3.5, TIME * .35)) * .6 + fbm2(vec2(ang * 9., b * 1.2 - TIME * .8)) * .5; float cor = front * exp(-max(0., b - 1.) * (2.6 - 1.6 * rays)) * full; c = mix(c, c * .25 + vec3(.01, .0, .03), full * .75);
		c += corona * cor * (1.1 + rays) + vec3(1.) * front * smoothstep(.06, .0, abs(b - 1.02)) * full * .9; c = mix(c, vec3(.004, .002, .012), dark);
	}
	if (clouds > 0. && y > -.02) {
		vec2 p = d.xz / (y + .22) * (1.1 + storm * .6) + TIME * vec2(.006, .002) * (1. + storm * 9.); float n = fbm(p * 1.5 + fbm2(p * 2.) * .7), m = smoothstep(.56 - clouds * .18 - storm * .2, .74 - storm * .16, n) * smoothstep(-.01, .12, y); float lit = smoothstep(.0, .16, n - fbm(p * 1.5 + sd.xz * .16 + fbm2(p * 2.) * .7) + .05);
		vec3 cc = mix(cloud_dark, cloud_lit, lit); cc = mix(cc, vec3(.05, .05, .09) + .12 * lit, storm * .85); cc += bolt * vec3(.75, .65, 1.) * smoothstep(.45, .7, fbm2(p * 3. + 4.)); c = mix(c, cc, m * mix(.8, 1., storm) * (1. - disc * .3 * (1. - storm)));
	}
	COLOR = c + bolt * .05;
}
