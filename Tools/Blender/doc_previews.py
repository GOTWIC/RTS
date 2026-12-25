"""Shrinks present.py renders into docs/art: doc_previews.py -- <folder with <Asset>_close.jpg files>"""
import bpy, sys, os, glob
src = sys.argv[sys.argv.index("--") + 1]; out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "docs", "art")
for f in sorted(glob.glob(os.path.join(src, "*_close.jpg"))):
    im = bpy.data.images.load(f); im.scale(800, 500); im.file_format = "PNG"
    im.filepath_raw = os.path.abspath(os.path.join(out, os.path.basename(f).replace("_close.jpg", ".png"))); im.save()
    print("wrote", os.path.basename(im.filepath_raw), os.path.getsize(im.filepath_raw) // 1024, "KB")
