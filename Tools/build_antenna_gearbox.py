"""Build the upper-deck antenna gearbox. Run with Blender --background --factory-startup --python."""
import math
from pathlib import Path

import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[1]
output = root / "Assets/Game/Art/TechnicalBay/Antenna gearbox.fbx"
if not bpy.app.background or bpy.data.filepath:
    raise RuntimeError("Run a fresh background Blender with --factory-startup")

groups = {}
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()

def finish(obj, group, bevel=0):
    if bevel:
        modifier = obj.modifiers.new("Casting edge", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    groups.setdefault(group, []).append(obj)
    return obj

def block(name, position, size, group, edge=.008):
    bpy.ops.mesh.primitive_cube_add(size=1, location=position)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, group, edge)

def drum(name, a, b, radius, group, sides=24, edge=.003):
    axis = Vector(b) - Vector(a)
    bpy.ops.mesh.primitive_cylinder_add(vertices=sides, radius=radius, depth=axis.length,
                                        location=(Vector(a) + Vector(b)) / 2)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_euler = axis.to_track_quat("Z", "Y").to_euler()
    return finish(obj, group, edge)

def casting(profile, y1, y2, group, edge):
    n = len(profile)
    verts = [(x, y, z) for y in (y1,y2) for x,z in profile]
    faces = [tuple(range(n)), tuple(reversed(range(n, 2*n)))]
    faces += [((i+1)%n,i,i+n,(i+1)%n+n) for i in range(n)]
    mesh = bpy.data.meshes.new(group)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(group, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj,group,edge)

# Raised bearing shoulders and the bolted cover follow the same foundry pattern.
profile = [(-.28,.08),(.27,.08),(.34,.18),(.34,.48),(.23,.61),
           (.17,.68),(-.18,.68),(-.33,.51),(-.36,.26)]
casting(profile,-.17,.21,"Enamel",.019)
casting(profile,-.202,-.168,"Machined",.006)
casting([(x*.95,.37+(z-.37)*.94) for x,z in profile],-.227,-.201,"Enamel",.008)
for radius, near, far, group in [(.215,-.224,-.248,"Machined"),(.181,-.246,-.272,"Graphite"),
                                  (.125,-.272,-.285,"Machined"),(.102,-.284,-.295,"Enamel")]:
    drum("Bearing cover",(0,near,.365),(0,far,.365),radius,group,32)
for i in range(8):
    angle = i*math.tau/8
    x,z=.195*math.cos(angle),.365+.195*math.sin(angle)
    drum("Flange bolt",(x,-.247,z),(x,-.260,z),.014,"Graphite",6,.001)
for x,z in [(-.265,.16),(.245,.16),(.275,.48),(.13,.61),(-.14,.61),(-.28,.47)]:
    drum("Cover screw",(x,-.226,z),(x,-.237,z),.014,"Machined",6,.001)
# Side motor, finned stator and separate terminal enclosure.
drum("Motor bell",(.28,.035,.36),(.41,.035,.36),.165,"Machined")
drum("Stator",(.40,.035,.36),(.68,.035,.36),.132,"Graphite")
for i in range(14):
    angle=i*math.tau/14
    fin=block("Cooling fin",(.545,.035+.14*math.sin(angle),.36+.14*math.cos(angle)),(.24,.015,.032),"Enamel",.003)
    fin.rotation_euler.x=-angle
drum("End bell",(.675,.035,.36),(.72,.035,.36),.142,"Enamel")
block("Terminal box",(.54,.03,.525),(.18,.16,.105),"Enamel")
block("Terminal gasket",(.54,.03,.58),(.19,.17,.012),"Graphite",.003)
block("Terminal cover",(.54,.03,.595),(.20,.18,.021),"Machined",.005)
for x in [-.245,.235]:
    block("Mounting foot",(x,.015,.062),(.14,.49,.105),"Graphite")
    for y in [-.185,.20]:
        drum("Anchor",(x,y,.114),(x,y,.129),.023,"Machined",6)
for z1,z2,r,g in [(.67,.706,.18,"Machined"),(.706,.78,.136,"Graphite"),(.78,.806,.162,"Machined")]:
    drum("Output gland",(0,.015,z1),(0,.015,z2),r,g)

for name,objects in groups.items():
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.object.join()
    obj=bpy.context.object
    obj.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    mesh=obj.data
    uv=mesh.uv_layers.active or mesh.uv_layers.new()
    for poly in mesh.polygons:
        axis=max(range(3),key=lambda a:abs(poly.normal[a]))
        for index in poly.loop_indices:
            p=mesh.vertices[mesh.loops[index].vertex_index].co
            uv.data[index].uv=[(p.y,p.z),(p.x,p.z),(p.x,p.y)][axis]
    mesh.calc_loop_triangles()
    print(name, len(mesh.loop_triangles), "triangles")
bpy.ops.export_scene.fbx(filepath=str(output),object_types={"MESH"},apply_unit_scale=True,
                         bake_space_transform=True,axis_forward="-Z",axis_up="Y",add_leaf_bones=False)
