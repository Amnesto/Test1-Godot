# 只借 Godot 自带的 WebP 编解码，无需图形窗口。
extends SceneTree

func _initialize():
    var args = OS.get_cmdline_user_args()
    var folder = args[0]
    var work = args[1]
    var decode = args[2] == "decode"
    var kinds = JSON.parse_string(FileAccess.get_file_as_string(work + "/plan.json"))
    var seen = {}
    for id in kinds:
        var n = kinds[id]
        if decode and seen.has(n): continue
        seen[n] = 1
        var base = folder + "/tools/gp/base/units/" + n + ".u"
        var f = FileAccess.open(base if FileAccess.file_exists(base) else folder + "/data/units/" + n + ".u", FileAccess.READ)
        if f == null: push_error(n); quit(1); return
        f.seek(4)
        var h = JSON.parse_string(f.get_buffer(f.get_32()).get_string_from_utf8())
        if decode:
            var found = false
            for i in f.get_32():
                var key = f.get_buffer(f.get_8()).get_string_from_ascii()
                var data = f.get_buffer(f.get_32())
                if key != "c" and not (key == "n" and id in ["ri_pra","ri_mar"]): continue
                var im = Image.new()
                if im.load_webp_from_buffer(data) != OK: push_error(n); quit(1); return
                if key == "n":
                    im.save_png(work + "/" + id + ".png")
                    continue
                im.convert(Image.FORMAT_RGBA8)
                FileAccess.open(work + "/" + n + ".rgba", FileAccess.WRITE).store_buffer(im.get_data())
                found = true
            if not found: push_error(n); quit(1); return
        else:
            var rgba = FileAccess.get_file_as_bytes(work + "/" + id + ".out")
            if rgba.size() != h.size[0]*h.size[1]*4: push_error(id); quit(1); return
            var src = Image.create_from_data(h.size[0], h.size[1], false, Image.FORMAT_RGBA8, rgba)
            var packed = src.save_webp_to_buffer(true, .96)
            if packed.is_empty(): push_error(id); quit(1); return
            FileAccess.open(work + "/" + id + ".webp", FileAccess.WRITE).store_buffer(packed)
    if not decode and kinds.has("ri_pra"):
        var mail = Image.load_from_file(work + "/ri_mar.png")
        var guard = Image.load_from_file(work + "/ri_pra.png")
        if not mail or not guard or mail.get_size() != guard.get_size(): quit(1); return
        guard.convert(Image.FORMAT_RGBA8)
        mail.convert(Image.FORMAT_RGBA8)
        for area in [Rect2i(0,0,505,319),Rect2i(0,350,505,80),Rect2i(505,611,210,73)]:
            guard.blit_rect(mail, area, area.position)
        FileAccess.open(work+"/ri_pra.n",FileAccess.WRITE).store_buffer(guard.save_webp_to_buffer(true))
    quit()
