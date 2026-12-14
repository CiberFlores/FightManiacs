# Genera 3 fragmentos de suelo originales (malla baja, irregulares) para los efectos de aterrizaje de Fight Maniacs.
# Uso: blender.exe -b --factory-startup --python Tools/blender/make_floor_shards.py -- <salida.fbx>
# Sin texturas ni dependencias externas: es una geometría provisional que se puede sustituir por otra con el mismo nombre.
import bpy, bmesh, random, sys

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)

def shard(name, seed, size, flat):
    rnd = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    for v in bm.verts:
        v.co.x *= size * (0.7 + 0.6 * rnd.random())
        v.co.y *= size * (0.7 + 0.6 * rnd.random())
        v.co.z *= size * flat * (0.6 + 0.8 * rnd.random())
    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for p in mesh.polygons:
        p.use_smooth = False
    return obj

shard("Shard_A", 11, 0.05, 0.45)
shard("Shard_B", 23, 0.04, 0.60)
shard("Shard_C", 37, 0.07, 0.35)

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                         object_types={"MESH"}, mesh_smooth_type="FACE", add_leaf_bones=False, axis_forward="-Z", axis_up="Y")
print("OK", out)
