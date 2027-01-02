"""Lays a car over the photos it was measured from, through the same cameras. Run with Blender, after build and paint scripts:
     blender -b --factory-startup -P tools/match_photos.py -- impreza|delta|stratos|106|gta|xsara [folder]
Writes for each photo <name>_outline.png (the car's edges in red on the photo) and <name>_pair.png (photo above, car below), by
default into reference/<car>/match. Photos and pictures stay on this computer. The cameras come from points of the car seen in
several photos, solved together with the places of the points: reference/tests/solve.py, with the points in <car>_points.py.
"""
import bpy, importlib, math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import ROOT
from mathutils import Matrix, Vector as V

# Photo: place, then yaw, pitch and roll in degrees, focal length in pixels of the photo, the part that shows the car, scale, and the
# wheels on the car: set, height of the hubs at the front and rear (the car stands still at the height of its wheels, or moves on its springs).
PHOTOS = {
    "impreza": {
        "w_mcraec_aus_97": ((-2.7180, 1.9148, -31.9788), 175.3955, -2.6161, 1.4986, 8327.7, (225, 80, 765, 515), 2.5, "gravel", .205, .205),
        "evo_rear": ((-5.6235, 2.4574, 7.9651), 40.6370, -9.5850, 0.1011, 6146.6, (930, 1100, 3640, 2500), 0.6, "tarmac", .325, .325),
        "evo_front": ((-5.7283, 1.0078, -6.7049), 142.9015, -1.9565, 0.3214, 4603.0, (360, 450, 2080, 1210), 1.0, "tarmac", .325, .325),
    },
    "delta": {
        "153588": ((-13.4086, 1.1795, -0.6022), 98.0009, -0.9404, -2.7259, 2917.3, (60, 215, 955, 585), 2, "tarmac", 0.326, 0.315),
        "153594": ((-13.9081, 0.8232, -23.3649), 149.9270, 0.1465, -2.7219, 5432.5, (240, 215, 895, 540), 2.4, "tarmac", 0.330, 0.350),
        "153593": ((4.3452, 1.3522, -59.0384), 184.3582, -0.6091, -3.6135, 16943.3, (170, 125, 760, 565), 2.6, "tarmac", 0.320, 0.320),
        "153586": ((-22.6096, 2.6134, 37.1891), 32.1402, -2.2896, -5.1398, 8472.0, (195, 210, 895, 545), 2.3, "tarmac", 0.320, 0.317),
    },
    "stratos": {
        "1103382": ((5.4913, 1.2739, 1.7378), -83.3449, -4.0071, 2.6553, 1969.8, (20, 370, 1450, 900), 1.25, "tarmac", 0.310, 0.286),
        "1103816": ((-5.9904, 1.3757, -4.6078), 131.0529, -2.3293, 0.3753, 2612.2, (225, 430, 1460, 900), 1.4, "tarmac", 0.322, 0.307),
        "1103850": ((0.0969, 0.8739, 8.2684), -0.7807, -0.7442, 0.4130, 3160.4, (215, 300, 1360, 980), 1.4, "tarmac", 0.300, 0.300),
        "1103607": ((1.7917, 1.1452, -22.7601), 184.0093, -0.9607, -0.3157, 11315.8, (320, 240, 1310, 860), 1.5, "tarmac", 0.310, 0.300),
    },
    "gta": {                                             # DROP is -.035: these cars stood on low racing tyres, so all heights are lifted with the car. The last two numbers: how far the optical centre lies from the middle of the photo
        "cc02564": ((-27.8287, 0.4011, 0.3123), 91.9773, 0.8172, -0.9835, 15773.2, (110, 520, 2360, 1240), 0.8, "racing", 0.325, 0.325, -0.4, -0.1),
        "cc02366": ((0.1158, 0.2903, -3.7847), 181.9430, 5.5275, -0.0583, 3630.8, (330, 410, 2000, 1380), 1, "racing", 0.325, 0.325, -21.0, -14.4),
        "cc02504": ((-0.0297, 0.2410, 7.7491), -0.4119, 5.2281, -0.1548, 5015.1, (470, 480, 2050, 1540), 1, "racing", 0.325, 0.325, -5.2, 6.8),
        "cc02579": ((-4.0097, 1.9830, -4.0981), 141.1411, -12.1781, 0.8426, 4112.2, (180, 290, 2220, 1370), 0.85, "racing", 0.328, 0.327, -4.9, -28.9),
        "cc02723": ((-6.2767, 0.8116, 8.2757), 42.8229, -1.0162, -1.4739, 5985.0, (80, 460, 2360, 1330), 0.8, "racing", 0.327, 0.321, -3.2, -6.4),
        "b26": ((4.7802, 0.7247, 4.5298), -55.0268, 6.3768, 0.4531, 2193.8, (150, 690, 1660, 1290), 1.1, "racing", 0.303, 0.276, -0.1, -0.7),
        "b27": ((3.3215, -0.6848, -54.5717), 183.1102, 1.6722, -0.5351, 38803.9, (680, 440, 1840, 1280), 1.4, "racing", 0.325, 0.325, 0.0, 0.0),
        "b24": ((3.5242, 0.7199, 16.6298), -12.4369, 0.3896, 1.0337, 10458.6, (110, 370, 1620, 1260), 1.1, "racing", 0.325, 0.311, -0.0, 0.0),
        "cc02509": ((-2.2526, 0.4491, 4.7290), 44.1630, 3.9914, -2.8109, 2365.7, (0, 500, 2020, 1450), 0.85, "racing", 0.325, 0.323, 14.1, 7.6),
    },
    "xsara": {                                           # dl01 is the car at speed, leaning back on its springs; f14149937363 a sister with other wheels
        "dl01": ((-23.2661, 0.9120, -3.6585), 101.3409, 0.0449, 7.9517, 4506.0, (120, 245, 960, 540), 2, "tarmac", 0.334, 0.398),
        "f49204182351": ((3.7081, 1.3273, 1.6250), -86.9855, -9.6911, 1.7988, 723.1, (60, 195, 1005, 560), 1.8, "tarmac", 0.317, 0.314),
        "f49203695258": ((-0.9282, 1.2262, -3.1483), 163.5726, -11.7213, 1.2573, 1052.4, (180, 85, 840, 620), 2.2, "tarmac", 0.317, 0.314),
        "f14149937363": ((-4.7531, 1.4290, -7.1300), 149.4373, -6.0510, 0.8556, 2700.7, (35, 70, 985, 550), 1.8, "tarmac", 0.309, 0.326),
        "f49204395452": ((-2.4250, 0.6667, 4.8572), 40.6292, 1.3046, 1.0507, 839.3, (110, 180, 870, 580), 2.1, "tarmac", 0.317, 0.314),
        "f54738042656": ((-2.5802, 0.8991, 5.1943), 33.8679, -4.9822, 0.1250, 1543.7, (20, 15, 1023, 665), 1.7, "tarmac", 0.317, 0.314),
    },
    "106": {                                             # DROP is .050: these cameras saw road cars, so all heights are lowered with the car
        "1995_Peugeot_106_Rallye": ((-1.9926, 1.4668, -1.7798), 140.2913, -17.4625, -2.5696, 3724.4, (230, 300, 3520, 2560), 0.55, "tarmac", 0.281, 0.247),
        "1995_Peugeot_106_Rallye_2": ((-3.0121, 1.3902, 5.5803), 37.4479, -9.6607, 0.2071, 5273.4, (320, 320, 3480, 2160), 0.55, "tarmac", 0.291, 0.245),
        "Peugeot_106_Rallye_5039181879": ((1.7265, 1.1256, -2.0579), 213.5123, -9.3082, 0.3679, 3664.4, (440, 580, 3580, 2620), 0.55, "tarmac", 0.265, 0.170),
        "Peugeot_106_Rallye_5039182701": ((2.1355, 1.1398, 4.2083), -39.5660, -8.7708, 0.8604, 3611.2, (260, 640, 3420, 2660), 0.55, "tarmac", 0.271, 0.224),
        "Peugeot_106_Dess_Gianclaudio": ((-4.3956, 2.5415, -0.6144), 111.0511, -23.4153, 2.2459, 2267.8, (120, 280, 1830, 1190), 1, "tarmac", 0.281, 0.262),
        "31_Antonello_Nurra_Peugeot_106_Rallye_4": ((-3.5748, 1.2809, 2.9534), 65.1136, -12.3905, -0.3379, 1873.4, (50, 40, 1860, 930), 1, "tarmac", 0.294, 0.217),
    },
}
# Car: script, livery, textured materials, wheel sets (function, arguments, width, radius, track front and rear), wheelbase, colours of the picture,
# then, if it has them, a part laid on the body and another wheel for the back (function, arguments, width)
CARS = {
    "impreza": ("build_impreza", "livery_555.png", ("paint", "lens", "taillens"), dict(tarmac=("wheel", (), .225, .325, 1.53, 1.53), gravel=("wheel", (.645,), .19, .32, 1.50, 1.50)), 2.52, dict(rim=(.72, .45, .12), seam=(.01, .015, .05))),
    "delta": ("build_delta", "livery_martini.png", ("paint", "lens", "taillens"), dict(tarmac=("wheel", (), .235, .315, 1.54, 1.53)), 2.48, dict(rim=(.9, .9, .88))),
    "106": ("build_106", "livery_106.png", ("paint", "lens", "taillens"), dict(tarmac=("wheel", (), .165, .285, 1.415, 1.345)), 2.385, dict(rim=(.92, .92, .90), belt=(.8, .1, .1))),
    "gta": ("build_gta", "livery_gta.png", ("paint", "lens", "taillens", "spot"), dict(racing=("wheel", (.60,), .235, .274, 1.385, 1.36)), 2.35, dict(rim=(.78, .78, .76))),
    "xsara": ("build_xsara", "livery_xsara.png", ("paint", "lens", "taillens"), dict(tarmac=("wheel", (), .22, .322, 1.60, 1.59)), 2.555, dict(rim=(.9, .9, .9), black=(.03, .03, .035), gold=(.9, .7, .1))),
    "stratos": ("build_stratos", "livery_alitalia.png", ("paint", "lens", "taillens"), dict(tarmac=("wheel", (), .225, .304, 1.43, 1.46)), 2.18, {}, "cover", ("wheel", (True,), .285)),
}

def main(car, folder):
    os.makedirs(folder, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    script, livery, textured, sets, base, colours, *more = CARS[car]; script = importlib.import_module(script)
    script.body().build("Car"); more and getattr(script, more[0])().build("Cover"); livery = bpy.data.images.load(os.path.join(ROOT, "game", "models", livery)); wheels = {}
    for name, (make, args, w, r, front, rear) in sets.items():
        mesh = getattr(script, make)(*args).build(name, 25); mesh.hide_render = True; wheels[name] = []
        for z, track in ((0, front), (base, rear)):
            for s in (-1, 1): o = bpy.data.objects.new("w", mesh.data); sc.collection.objects.link(o); o.scale = (w, r, r); o.location = (s * track / 2, -z, r); o.rotation_euler.z = 0 if s > 0 else math.pi; wheels[name].append((o, z == 0))
        if len(more) > 1:                                  # another wheel at the back
            wide = getattr(script, more[1][0])(*more[1][1]).build(name + "Rear", 25); wide.hide_render = True
            for o, ahead in wheels[name]:
                if not ahead: o.data = wide.data; o.scale[0] = more[1][2]
    for name in textured:
        if name not in bpy.data.materials: continue
        t = bpy.data.materials[name].node_tree; n = t.nodes.new("ShaderNodeTexImage"); n.image = livery; t.nodes.active = n; t.links.new(n.outputs[0], t.nodes["Principled BSDF"].inputs["Base Color"])
    for name, c in colours.items():
        if name in bpy.data.materials: bpy.data.materials[name].diffuse_color = (*c, 1)
    sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_backface_culling = True; sh.show_cavity = True; sc.view_settings.view_transform = "Standard"; sc.render.film_transparent = True
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 200; cam.data.sensor_width = 36
    def pixels(path):
        im = bpy.data.images.load(path, check_existing=False); w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)[::-1]
    def save(a, path):
        h, w = a.shape[:2]; im = bpy.data.images.new("out", w, h); q = np.ones((h, w, 4), np.float32); q[..., :3] = a[::-1, :, :3]; im.pixels.foreach_set(q.ravel()); im.filepath_raw = path; im.file_format = "PNG"; im.save()
    for name, (at, yaw, pitch, roll, focal, box, scale, fitted, front, rear, *centre) in PHOTOS[car].items():
        photo = pixels(os.path.join(ROOT, "reference", car, "photos", name + ".jpg")); H, W = photo.shape[:2]
        ya, pi, ro = (math.radians(v) for v in (yaw, pitch, roll)); f = V((math.sin(ya) * math.cos(pi), math.sin(pi), -math.cos(ya) * math.cos(pi))); r = f.cross(V((0, 1, 0))).normalized(); u = r.cross(f); r, u = r * math.cos(ro) + u * math.sin(ro), u * math.cos(ro) - r * math.sin(ro)
        turn = lambda p: V((p[0], -p[2], p[1])); m = Matrix((turn(r), turn(u), -turn(f))).transposed().to_4x4(); m.translation = turn(at); cam.matrix_world = m; cam.data.lens = focal * 36 / W; cam.data.shift_x, cam.data.shift_y = (-centre[0] / W, centre[1] / W) if centre else (0, 0)
        for kind, obs in wheels.items():
            for o, ahead in obs: o.hide_render = kind != fitted; o.location.z = front if ahead else rear
        sc.render.resolution_x, sc.render.resolution_y = int(W * scale), int(H * scale); sc.render.filepath = os.path.join(folder, name + "_car.png"); bpy.ops.render.render(write_still=True)
        car_ = pixels(sc.render.filepath); h, w = car_.shape[:2]; big = photo[(np.arange(h) / scale).astype(int).clip(0, H - 1)][:, (np.arange(w) / scale).astype(int).clip(0, W - 1)]
        x0, y0, x1, y1 = (int(v * scale) for v in box); car_, big = car_[y0:y1, x0:x1], big[y0:y1, x0:x1]; car_ = car_[..., :3] * car_[..., 3:] + .47 * (1 - car_[..., 3:])
        step = np.maximum(np.abs(np.diff(car_, axis=0, prepend=car_[:1])).max(2), np.abs(np.diff(car_, axis=1, prepend=car_[:, :1])).max(2)); drawn = big[..., :3] * .85; drawn[step > .1] = (1, .16, .16)
        save(drawn, os.path.join(folder, name + "_outline.png")); save(np.concatenate([big[..., :3], car_]), os.path.join(folder, name + "_pair.png")); os.remove(sc.render.filepath); print("MATCHED", name)

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]; main(args[0], os.path.abspath(args[1]) if len(args) > 1 else os.path.join(ROOT, "reference", args[0], "match"))
