"""Lays the Impreza over the photos it was measured from, through the same cameras. Run with Blender, after build and paint scripts:
     blender -b --factory-startup -P tools/match_impreza.py -- <folder>
Writes for each photo <name>_outline.png (the car's edges in red on the photo) and <name>_pair.png (photo above, car below).
The photos are in reference/impreza/photos, which stays on this computer, and so must the pictures made here.
The cameras come from about 35 points of the car seen in the photos and the drawing, solved together with the places of the points.
"""
import bpy, math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import ROOT
from mathutils import Matrix, Vector as V
import build_impreza

# place, then yaw, pitch and roll in degrees, focal length in pixels of the photo, the part of the photo that shows the car, scale
CAMERAS = {
    "w_mcraec_aus_97": ((-2.7180, 1.9148, -31.9788), 175.3955, -2.6161, 1.4986, 8327.7, (225, 80, 765, 515), 2.5),
    "evo_rear": ((-5.6235, 2.4574, 7.9651), 40.6370, -9.5850, 0.1011, 6146.6, (930, 1100, 3640, 2500), 0.6),
    "evo_front": ((-5.7283, 1.0078, -6.7049), 142.9015, -1.9565, 0.3214, 4603.0, (360, 450, 2080, 1210), 1.0),
}

def main(folder):
    os.makedirs(folder, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    build_impreza.body().build("Car"); tarmac, gravel = build_impreza.wheel().build("Tarmac", 25), build_impreza.wheel(.645).build("Gravel", 25)
    livery = bpy.data.images.load(os.path.join(ROOT, "game", "models", "livery_555.png"))
    for name in ("paint", "lens", "taillens"):
        t = bpy.data.materials[name].node_tree; n = t.nodes.new("ShaderNodeTexImage"); n.image = livery; t.nodes.active = n; t.links.new(n.outputs[0], t.nodes["Principled BSDF"].inputs["Base Color"])
    bpy.data.materials["rim"].diffuse_color = (.72, .45, .12, 1); bpy.data.materials["seam"].diffuse_color = (.01, .015, .05, 1)
    def wheels(ob, drop, w, r, track):
        out = []; ob.hide_render = True
        for z in (0, 2.52):
            for s in (-1, 1): o = bpy.data.objects.new("w", ob.data); sc.collection.objects.link(o); o.scale = (w, r, r); o.location = (s * track / 2, -z, .325 - drop); o.rotation_euler.z = 0 if s > 0 else math.pi; out.append(o)
        return out
    standing, flying = wheels(tarmac, 0, .225, .325, 1.53), wheels(gravel, .12, .19, .32, 1.50)
    sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_backface_culling = True; sh.show_cavity = True; sc.view_settings.view_transform = "Standard"; sc.render.film_transparent = True
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 200; cam.data.sensor_width = 36
    def pixels(path):
        im = bpy.data.images.load(path, check_existing=False); w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)[::-1]
    def save(a, path):
        h, w = a.shape[:2]; im = bpy.data.images.new("out", w, h); q = np.ones((h, w, 4), np.float32); q[..., :3] = a[::-1, :, :3]; im.pixels.foreach_set(q.ravel()); im.filepath_raw = path; im.file_format = "PNG"; im.save()
    for name, (at, yaw, pitch, roll, focal, box, scale) in CAMERAS.items():
        photo = pixels(os.path.join(ROOT, "reference", "impreza", "photos", name + ".jpg")); H, W = photo.shape[:2]
        ya, pi, ro = (math.radians(v) for v in (yaw, pitch, roll)); f = V((math.sin(ya) * math.cos(pi), math.sin(pi), -math.cos(ya) * math.cos(pi))); r = f.cross(V((0, 1, 0))).normalized(); u = r.cross(f); r, u = r * math.cos(ro) + u * math.sin(ro), u * math.cos(ro) - r * math.sin(ro)
        turn = lambda p: V((p[0], -p[2], p[1])); m = Matrix((turn(r), turn(u), -turn(f))).transposed().to_4x4(); m.translation = turn(at); cam.matrix_world = m; cam.data.lens = focal * 36 / W
        for o in standing: o.hide_render = name.startswith("w_")
        for o in flying: o.hide_render = not name.startswith("w_")
        sc.render.resolution_x, sc.render.resolution_y = int(W * scale), int(H * scale); sc.render.filepath = os.path.join(folder, name + "_car.png"); bpy.ops.render.render(write_still=True)
        car = pixels(sc.render.filepath); h, w = car.shape[:2]; big = photo[(np.arange(h) / scale).astype(int).clip(0, H - 1)][:, (np.arange(w) / scale).astype(int).clip(0, W - 1)]
        x0, y0, x1, y1 = (int(v * scale) for v in box); car, big = car[y0:y1, x0:x1], big[y0:y1, x0:x1]; car = car[..., :3] * car[..., 3:] + .47 * (1 - car[..., 3:])
        step = np.maximum(np.abs(np.diff(car, axis=0, prepend=car[:1])).max(2), np.abs(np.diff(car, axis=1, prepend=car[:, :1])).max(2)); drawn = big[..., :3] * .85; drawn[step > .1] = (1, .16, .16)
        save(drawn, os.path.join(folder, name + "_outline.png")); save(np.concatenate([big[..., :3], car]), os.path.join(folder, name + "_pair.png")); os.remove(sc.render.filepath); print("MATCHED", name)

if __name__ == "__main__": main(os.path.abspath(sys.argv[sys.argv.index("--") + 1]))
