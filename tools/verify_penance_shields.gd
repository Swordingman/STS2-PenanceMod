extends SceneTree
func _initialize():
    call_deferred("run")
func run():
    root.size = Vector2i(1200,650)
    var preview = load("res://PenanceMod/effects/barriers/BarrierPreview.tscn").instantiate()
    root.add_child(preview)
    for i in range(70): await process_frame
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png("res://preview_2d.png")
    for s in preview.shields: s.play_start()
    for i in range(50): await process_frame
    for s in preview.shields:
        assert(s.animation == "loop" and s.visible)
        s.play_hit()
    for i in range(35): await process_frame
    for s in preview.shields:
        assert(s.animation == "loop")
        s.play_break()
    for i in range(50): await process_frame
    for s in preview.shields:
        assert(not s.visible)
        s.play_start()
    for i in range(50): await process_frame
    for s in preview.shields: assert(s.visible and s.animation == "loop")
    print("ALL_3_SKINS_4_ANIMATIONS_OK")
    quit()
