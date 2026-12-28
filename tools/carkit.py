"""Checks and preview pictures shared by the car body scripts."""
import bpy, math, os
from meshkit import V

def find_holes(ob, middle=.96):
    """Looks at the car from all round, above and slightly below, as the game does (faces are invisible from behind).
    Follows each ray past invisible backs to what the player really sees. Returns the spots that show the ground or sky
    through the body, or a panel from deep inside it."""
    from mathutils.bvhtree import BVHTree
    me = ob.data; tree = BVHTree.FromPolygons([v.co for v in me.vertices], [tuple(f.vertices) for f in me.polygons])
    found = {}
    for elevation in (-4, 3, 12, 25, 45, 75):
        for turn in range(0, 360, 10):
            e, t = math.radians(elevation), math.radians(turn)
            back = V((math.cos(e) * math.sin(t), math.cos(e) * math.cos(t), math.sin(e))); centre = V((0, -middle, .6))
            u = V((0, 0, 1)).cross(back).normalized(); w = back.cross(u)
            for i in range(-50, 51):
                for j in range(-22, 23):
                    hit, n, index, _ = tree.ray_cast(centre + back * 8 + u * (i * .042) + w * (j * .042), -back)
                    if hit is None or n.dot(back) > -1e-3 or hit.z < .17: continue  # nothing, a proper face, or under the floor
                    name = lambda k: me.materials[me.polygons[k].material_index].name
                    first, seen = hit, None
                    for _ in range(40):
                        hit, n, k, _ = tree.ray_cast(hit - back * 1e-4, -back)
                        if hit is None: break
                        if n.dot(back) > 0: seen = k; break
                    if seen is not None and ((first - hit).length < .03 or name(seen) == "well"): continue  # two-sided part, or dark inside
                    key = ("THROUGH" if seen is None else "inside " + name(seen), round(abs(first.x), 1), round(first.z, 1), round(-first.y, 1), name(index))
                    found[key] = found.get(key, 0) + 1
    return sorted(found.items(), key=lambda kv: -kv[1])


def preview(folder, whl, wheels, shots):
    """Pictures without a game engine. wheels: (z, track, width, radius) per axle; shots: name, camera, target and options."""
    sc = bpy.context.scene
    for z, tr, w, r in wheels:
        for s in (-1, 1):
            o = bpy.data.objects.new("w", whl.data); sc.collection.objects.link(o)
            o.scale = (w, r, r); o.location = (s * tr / 2, -z, r); o.rotation_euler.z = 0 if s > 0 else math.pi
    whl.hide_render = True
    sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "MATERIAL"; sh.show_cavity = False; sh.show_shadows = True; sh.show_backface_culling = True
    sc.view_settings.view_transform = "Standard"; sc.display.render_aa = "8"; sc.render.film_transparent = True
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    def shot(name, pos, target, ortho=None, lens=50, size=(960, 640)):
        P, T = V((pos[0], -pos[2], pos[1])), V((target[0], -target[2], target[1]))
        cam.location = P; cam.rotation_euler = (T - P).to_track_quat("-Z", "Y").to_euler()
        cam.data.type = "ORTHO" if ortho else "PERSP"; cam.data.lens = lens
        if ortho: cam.data.ortho_scale = ortho
        sc.render.resolution_x, sc.render.resolution_y = size
        sc.render.filepath = os.path.join(folder, name + ".png"); bpy.ops.render.render(write_still=True)
    for name, pos, target, more in shots: shot(name, pos, target, **more)


def report(holes):
    print("HOLES", sum(n for _, n in holes), "rays see the inside of the body")
    for (what, x, y, z, m), n in holes[:16]: print(f"  {what}: near x {x} y {y} z {z}, past the back of {m}, {n} rays")
