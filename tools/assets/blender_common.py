"""Shared headless Blender Python (bpy) utilities for Echelon procedural 3D assets.

Coordinate convention:
- Build models in Blender with +X = Forward (East in Echelon), Z = Up (ground plane at Z = 0).
- glTF 2.0 export converts Blender (X, Y, Z) -> Godot (X, Z, -Y), so +X stays Forward and Y = 0 is ground.
"""

import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name: str, rgba: tuple, roughness: float = 0.72, metallic: float = 0.15):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
    mat.diffuse_color = rgba
    return mat


def create_mesh_object(name: str, bm: bmesh.types.BMesh, mat=None, parent=None, location=(0.0, 0.0, 0.0)):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    # Keep crisp stylized tactical diorama facets
    mesh.polygons.foreach_set("use_smooth", [False] * len(mesh.polygons))
    mesh.update()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = Vector(location)
    if mat is not None:
        obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    return obj


def add_box(bm: bmesh.types.BMesh, size: tuple, center: tuple = (0.0, 0.0, 0.0), rot_deg: tuple = (0.0, 0.0, 0.0), bevel: float = 0.0):
    mat = Matrix.Translation(Vector(center)) @ Euler([math.radians(a) for a in rot_deg], 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    if bevel > 0.0:
        verts = ret["verts"]
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
    return ret["verts"]


def add_cylinder(bm: bmesh.types.BMesh, radius: float, depth: float, segments: int = 12,
                 center: tuple = (0.0, 0.0, 0.0), rot_deg: tuple = (0.0, 0.0, 0.0)):
    mat = Matrix.Translation(Vector(center)) @ Euler([math.radians(a) for a in rot_deg], 'XYZ').to_matrix().to_4x4()
    ret = bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius,
        radius2=radius,
        depth=depth,
        matrix=mat,
    )
    return ret["verts"]


def add_tapered_prism(bm: bmesh.types.BMesh, bottom_x: float, bottom_y: float, top_x: float, top_y: float,
                      height: float, center: tuple = (0.0, 0.0, 0.0), top_offset_x: float = 0.0):
    """Creates a clean armored sloped-hull or wedge-turret frustum."""
    cx, cy, cz = center
    hz = height * 0.5
    bx, by = bottom_x * 0.5, bottom_y * 0.5
    tx, ty = top_x * 0.5, top_y * 0.5

    v = [
        bm.verts.new((cx - bx, cy - by, cz - hz)),
        bm.verts.new((cx + bx, cy - by, cz - hz)),
        bm.verts.new((cx + bx, cy + by, cz - hz)),
        bm.verts.new((cx - bx, cy + by, cz - hz)),
        bm.verts.new((cx - tx + top_offset_x, cy - ty, cz + hz)),
        bm.verts.new((cx + tx + top_offset_x, cy - ty, cz + hz)),
        bm.verts.new((cx + tx + top_offset_x, cy + ty, cz + hz)),
        bm.verts.new((cx - tx + top_offset_x, cy + ty, cz + hz)),
    ]
    faces = [
        (0, 3, 2, 1),  # bottom
        (4, 5, 6, 7),  # top
        (0, 1, 5, 4),  # -Y side
        (2, 3, 7, 6),  # +Y side
        (1, 2, 6, 5),  # +X front
        (3, 0, 4, 7),  # -X rear
    ]
    for f in faces:
        bm.faces.new([v[i] for i in f])
    return v


def export_glb(out_path: str):
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    # Select only MESH / EMPTY objects so QA cameras/lights are never exported
    bpy.ops.object.select_all(action='DESELECT')
    for obj in bpy.context.scene.objects:
        if obj.type in ('MESH', 'EMPTY'):
            obj.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_materials='EXPORT',
    )


def render_isometric_preview(out_png: str, target_center=(0.0, 0.0, 1.4), ortho_scale: float = 13.0):
    """Renders a fast headless isometric QA preview PNG using Blender Workbench (no GPU cycles needed)."""
    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 960
    scene.render.resolution_y = 640
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = out_png

    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'MATERIAL'
    scene.display.shading.show_cavity = True
    scene.display.shading.show_shadows = True

    world = bpy.data.worlds.new("QAWorld")
    world.color = (0.09, 0.11, 0.14)
    scene.world = world

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = ortho_scale
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    bpy.context.collection.objects.link(cam_obj)

    # Classic isometric 3/4 view matching Echelon's locked orthographic angle
    target = Vector(target_center)
    cam_pos = target + Vector((16.0, -16.0, 13.0))
    cam_obj.location = cam_pos
    direction = target - cam_pos
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam_obj

    bpy.ops.render.render(write_still=True)

    # Clean up preview camera & world
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)
    bpy.data.worlds.remove(world, do_unlink=True)
