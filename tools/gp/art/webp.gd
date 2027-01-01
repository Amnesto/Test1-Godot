# 只借 Godot 自带的 WebP 编解码，无需图形窗口。
extends SceneTree

func _initialize():
    var args = OS.get_cmdline_user_args()
    var folder = args[0]
    var work = args[1]
    var decode = args[2] == "decode"
    var kinds = JSON.parse_string(FileAccess.get_file_as_string(work + "/plan.json"))
    var seen = {}
    # 只移植共用布局的局部图集。底色和法线取同一套部件。
    var patches = {"eb_spr":["ag_husc",[Rect2i(0,0,505,317), Rect2i(0,354,505,78)]]}
    patches["pl_hus"] = ["mi_cav",[Rect2i(1024,0,1024,1024)]]
    for j in ["jn_sam", "jn_cav", "jn_gen"]:
        patches[j] = ["jn_yumi",[Rect2i(564,423,196,129)]]
    var sources = kinds.values()
    if "hk_ha" in kinds: sources.append("jn_yumi")
    if "pl_hus" in kinds: sources.append("mi_cav")
    if "eb_spr" in kinds: sources.append("ag_husc")
    for item in (sources if decode else kinds.keys()):
        var n = str(item if decode else kinds[item])
        var id = kinds.find_key(n) if decode else item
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
                if key != "c" and not (key == "n" and (id in ["ri_pra","ri_mar"] or n in ["jn_sam","jn_cav","jn_gen","jn_yumi","nm_spear","ag_husc","es_lance","mi_cav"])): continue
                var im = Image.new()
                if im.load_webp_from_buffer(data) != OK: push_error(n); quit(1); return
                if key == "n":
                    im.save_png(work + "/" + (id if id in ["ri_pra","ri_mar"] else n) + ".png")
                    continue
                im.convert(Image.FORMAT_RGBA8)
                FileAccess.open(work + "/" + n + ".rgba", FileAccess.WRITE).store_buffer(im.get_data())
                found = true
            if not found: push_error(n); quit(1); return
        else:
            var rgba = FileAccess.get_file_as_bytes(work + "/" + id + ".out")
            if rgba.size() != h.size[0]*h.size[1]*4: push_error(id); quit(1); return
            var src = Image.create_from_data(h.size[0], h.size[1], false, Image.FORMAT_RGBA8, rgba)
            var patch = patches.get(id, patches.get(n))
            if patch:
                var dst = Image.load_from_file(work+"/"+n+".png")
                var donor = Image.load_from_file(work+"/"+patch[0]+".png")
                if not dst or not donor: quit(1); return
                dst.convert(Image.FORMAT_RGBA8)
                donor.convert(Image.FORMAT_RGBA8)
                var cloth = Image.create_from_data(donor.get_width(),donor.get_height(),false,Image.FORMAT_RGBA8,
                    FileAccess.get_file_as_bytes(work+"/"+patch[0]+".rgba"))
                for area in patch[1]:
                    dst.blit_rect(donor,area,area.position)
                    src.blit_rect(cloth,area,area.position)
                FileAccess.open(work+"/"+id+".n",FileAccess.WRITE).store_buffer(dst.save_webp_to_buffer(true))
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
