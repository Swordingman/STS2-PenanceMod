@tool
extends AnimatedSprite2D
## Pure 2D playback of the converted barrier. Position at the character's feet.
@export var start_visible: bool = true
@export_enum("普通", "强化") var barrier_level: int = 0

func _ready() -> void:
    animation_finished.connect(_finished)
    if start_visible:
        play(_loop_name())
    else:
        hide()

func play_start() -> void:
    show()
    play("start")
    set_frame_and_progress(0, 0.0)

func play_hit() -> void:
    if visible and animation != "break":
        play("hit")
        set_frame_and_progress(0, 0.0)

func play_break() -> void:
    if visible:
        play("break")
        set_frame_and_progress(0, 0.0)

func _finished() -> void:
    if animation == "break":
        hide()
    else:
        play(_loop_name())

func _loop_name() -> String:
    return "loop_high" if barrier_level > 0 else "loop"

func set_level(level: int) -> void:
    barrier_level = clampi(level, 0, 1)
    if animation == "loop" or animation == "loop_high":
        play(_loop_name())
