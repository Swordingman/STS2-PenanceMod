shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

varying vec4 instance_tint;
void vertex() {
    instance_tint = COLOR;
}
void fragment() {
    // Native capture stores RGB emission plus independent background attenuation.
    // RGB must survive alpha == 0 for the original additive sparks and glow.
    vec4 frame = texture(TEXTURE, UV);
    COLOR = vec4(frame.rgb * instance_tint.rgb * instance_tint.a,
                 frame.a * instance_tint.a);
}
