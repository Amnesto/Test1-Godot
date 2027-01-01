# 只借 Godot 自带的 WebP 编解码，无需图形窗口。
extends SceneTree

func _initialize():
    var args = OS.get_cmdline_user_args()
    var folder = args[0]
    var work = args[1]
    var decode = args[2] == "decode"
    var only = args[3] if args.size() > 3 else ""
    var spec = "/tools/rr/spec.json" if only == "rr" else "/tools/gp/spec.json"
    var kinds = JSON.parse_string(FileAccess.get_file_as_string(folder + spec)).kinds
    if only != "rr":
        for name in ["gk_hop","gk_arc","gk_ekd","gk_pel","gk_gen"]:
            kinds[name] = {"as": name}
    var seen = {}
    for id in kinds:
        if only == "greek":
            if id.left(2) not in ["gk","gs","gt"] or id.right(4) in ["_cav","_gen"]: continue
        elif only == "generals":
            if id not in ["gk_gen","gs_gen","gt_gen"]: continue
        elif only == "rr":
            if id.left(2) not in ["rc","rh"]: continue
        elif not id.begins_with(only): continue
        var n = kinds[id]["as"]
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
                if key != "c": continue
                var im = Image.new()
                if im.load_webp_from_buffer(data) != OK: push_error(n); quit(1); return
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
    quit()
