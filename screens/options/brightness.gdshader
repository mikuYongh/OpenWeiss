shader_type canvas_item;
render_mode unshaded, blend_disabled;
uniform sampler2D scene_color : hint_screen_texture, repeat_disable, filter_nearest;
uniform float exponent = 1.0;
void fragment() {
    vec4 scene = texture(scene_color, SCREEN_UV);
    COLOR = vec4(pow(max(scene.rgb, vec3(0.0)), vec3(exponent)), scene.a);
}
