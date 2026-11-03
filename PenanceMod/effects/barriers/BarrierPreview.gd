extends Node2D
## F6: three skins side by side. Buttons apply to all three shields.
var shields: Array = []

func _ready() -> void:
    var background = ColorRect.new()
    background.color = Color(0.075, 0.085, 0.11)
    background.size = Vector2(1200, 650)
    add_child(background)
    for i in range(3):
        var shield = load("res://PenanceMod/effects/barriers/Barrier" + ["Default", "Epoque", "Snow"][i] + "2D.tscn").instantiate()
        shield.position = Vector2(200 + i * 400, 470)
        add_child(shield)
        shields.append(shield)
        var label = Label.new()
        label.text = ["默认", "记叙", "偶尔醉陶"][i]
        label.position = Vector2(160 + i * 400, 80)
        label.add_theme_font_size_override("font_size",24)
        add_child(label)
    for i in range(3):
        var button = Button.new()
        button.text = ["展开", "受击", "破碎"][i]
        button.position = Vector2(380 + i * 150, 550)
        button.size = Vector2(120, 45)
        var method = ["play_start", "play_hit", "play_break"][i]
        button.pressed.connect(func():
            for shield in shields: shield.call(method))
        add_child(button)
    var tier = Button.new()
    tier.text = "强化屏障"
    tier.toggle_mode = true
    tier.position = Vector2(850, 550)
    tier.size = Vector2(140, 45)
    tier.toggled.connect(func(enabled: bool):
        for shield in shields: shield.set_level(1 if enabled else 0))
    add_child(tier)
