shader_type canvas_item;

uniform vec4 shadow_color : source_color = vec4(0.05, 0.03, 0.02, 1.0);
uniform float shadow_opacity : hint_range(0.0, 1.0) = 0.38;
uniform float softness : hint_range(0.0, 4.0) = 1.2;

void fragment() {
    vec2 px = TEXTURE_PIXEL_SIZE * softness;
    float a = texture(TEXTURE, UV).a * 0.40;
    a += texture(TEXTURE, UV + vec2(px.x, 0.0)).a * 0.15;
    a += texture(TEXTURE, UV - vec2(px.x, 0.0)).a * 0.15;
    a += texture(TEXTURE, UV + vec2(0.0, px.y)).a * 0.15;
    a += texture(TEXTURE, UV - vec2(0.0, px.y)).a * 0.15;
    COLOR = vec4(shadow_color.rgb, clamp(a, 0.0, 1.0) * shadow_opacity);
}
