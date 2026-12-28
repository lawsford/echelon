"""Generates the 2020s Valdoria Leopard 2A7-class Main Battle Tank (.glb + _wreck.glb).

Outputs:
- assets/generated/models/vld_mbt_leopard2a7.glb        (Intact: Hull, Turret, Barrel, Tracks)
- assets/generated/models/vld_mbt_leopard2a7_wreck.glb  (Destroyed charred wreck variant)
- Optional QA isometric preview PNG via --preview <path>
"""

import argparse
import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(SCRIPT_DIR))
import blender_common as bc


def build_leopard_mbt(wreck: bool = False):
    bc.reset_scene()

    if wreck:
        mat_armor = bc.make_material("WreckArmor", (0.12, 0.11, 0.10, 1.0), roughness=0.96, metallic=0.10)
        mat_accent = bc.make_material("WreckAccent", (0.08, 0.07, 0.07, 1.0), roughness=0.98, metallic=0.08)
        mat_track = bc.make_material("WreckTrack", (0.06, 0.06, 0.06, 1.0), roughness=0.98, metallic=0.05)
        mat_gun = bc.make_material("WreckGun", (0.14, 0.13, 0.12, 1.0), roughness=0.92, metallic=0.20)
        mat_optic = bc.make_material("WreckOptic", (0.04, 0.04, 0.04, 1.0), roughness=0.90, metallic=0.05)
    else:
        mat_armor = bc.make_material("VldNatoOlive", (0.29, 0.34, 0.25, 1.0), roughness=0.72, metallic=0.14)
        mat_accent = bc.make_material("VldArmorTrim", (0.22, 0.26, 0.20, 1.0), roughness=0.78, metallic=0.18)
        mat_track = bc.make_material("TankTrackRubber", (0.11, 0.11, 0.12, 1.0), roughness=0.92, metallic=0.08)
        mat_gun = bc.make_material("GunmetalBarrel", (0.18, 0.20, 0.19, 1.0), roughness=0.48, metallic=0.55)
        mat_optic = bc.make_material("OpticGlass", (0.12, 0.45, 0.65, 1.0), roughness=0.15, metallic=0.30)

    # Root empty so all transforms stay clean at world (0,0,0)
    root = bpy.data.objects.new("VldMbtLeopard2A7", None)
    bpy.context.collection.objects.link(root)

    # 1. HULL (7.7m long x 3.7m wide, ground clearance ~0.45m, hull top at Z = 1.65m)
    bm_hull = bmesh.new()
    # Main lower & upper armored chassis with sloped front glacis
    bc.add_tapered_prism(bm_hull, bottom_x=7.2, bottom_y=2.65, top_x=6.8, top_y=2.55,
                         height=0.95, center=(-0.1, 0.0, 0.98), top_offset_x=-0.35)
    # Sloped upper glacis nose extension (+X front)
    bc.add_tapered_prism(bm_hull, bottom_x=1.4, bottom_y=2.55, top_x=0.6, top_y=2.45,
                         height=0.65, center=(3.35, 0.0, 1.05), top_offset_x=-0.35)
    # Heavy composite side skirts (left & right)
    bc.add_box(bm_hull, (7.4, 0.22, 0.88), center=(0.0, -1.72, 1.08), bevel=0.04)
    bc.add_box(bm_hull, (7.4, 0.22, 0.88), center=(0.0, +1.72, 1.08), bevel=0.04)
    # Rear engine deck housing
    bc.add_box(bm_hull, (2.4, 2.35, 0.24), center=(-2.35, 0.0, 1.54), bevel=0.03)
    hull_obj = bc.create_mesh_object("Hull", bm_hull, mat_armor, parent=root)

    # Tracks & 7 roadwheels per side (classic Leopard 2 profile)
    bm_tracks = bmesh.new()
    for side in (-1.0, 1.0):
        ty = side * 1.45
        bc.add_box(bm_tracks, (6.8, 0.56, 0.86), center=(0.0, ty, 0.43), bevel=0.08)
        for w in range(7):
            wx = -2.75 + w * 0.92
            bc.add_cylinder(bm_tracks, radius=0.34, depth=0.62, segments=10,
                            center=(wx, ty, 0.36), rot_deg=(90.0, 0.0, 0.0))
    bc.create_mesh_object("Tracks", bm_tracks, mat_track, parent=hull_obj)

    # Rear engine grille & mudguards
    bm_trim = bmesh.new()
    bc.add_box(bm_trim, (1.6, 1.9, 0.08), center=(-2.45, 0.0, 1.67))
    bc.add_box(bm_trim, (0.5, 3.4, 0.16), center=(3.75, 0.0, 1.25), rot_deg=(0.0, 18.0, 0.0))
    bc.create_mesh_object("HullDetails", bm_trim, mat_accent, parent=hull_obj)

    # 2. TURRET (Pivoted cleanly at turret ring center (0.25, 0.0, 1.55) for independent C# yaw!)
    turret_loc = (0.15, 0.18, 1.48) if wreck else (0.25, 0.0, 1.55)
    bm_turret = bmesh.new()
    # Main turret core + long rear ammo bustle
    bc.add_tapered_prism(bm_turret, bottom_x=4.4, bottom_y=2.85, top_x=3.9, top_y=2.45,
                         height=0.88, center=(-0.45, 0.0, 0.46), top_offset_x=-0.1)
    # Signature Leopard 2A7 arrowhead composite wedge cheeks (+X front)
    bc.add_tapered_prism(bm_turret, bottom_x=1.45, bottom_y=2.65, top_x=0.35, top_y=1.10,
                         height=0.84, center=(2.05, 0.0, 0.45), top_offset_x=-0.45)
    # Rear bustle stowage rack
    bc.add_box(bm_turret, (0.65, 2.25, 0.48), center=(-2.85, 0.0, 0.56), bevel=0.03)
    # Commander & loader cupolas
    bc.add_cylinder(bm_turret, radius=0.42, depth=0.18, segments=10, center=(-0.25, -0.58, 0.96))
    bc.add_cylinder(bm_turret, radius=0.38, depth=0.15, segments=10, center=(-0.35, +0.58, 0.95))
    turret_obj = bc.create_mesh_object("Turret", bm_turret, mat_armor, parent=hull_obj, location=turret_loc)
    if wreck:
        turret_obj.rotation_euler = (math.radians(9.0), math.radians(-14.0), math.radians(38.0))

    # Gunner thermal sight & Commander PERI R17 panoramic sight
    bm_opt = bmesh.new()
    bc.add_box(bm_opt, (0.55, 0.48, 0.36), center=(1.15, -0.78, 0.86), bevel=0.02)
    bc.add_cylinder(bm_opt, radius=0.19, depth=0.42, segments=8, center=(0.35, -0.62, 1.12))
    bc.create_mesh_object("TurretOptics", bm_opt, mat_optic, parent=turret_obj)

    # 3. BARREL (120mm L/55 smoothbore, pivoted at mantlet trunnion (1.85, 0.0, 0.46) for independent C# recoil/pitch!)
    bm_barrel = bmesh.new()
    # Armored mantlet collar
    bc.add_box(bm_barrel, (0.65, 0.85, 0.52), center=(0.10, 0.0, 0.0), bevel=0.04)
    # Main smoothbore gun tube extending +5.3m forward along +X
    bc.add_cylinder(bm_barrel, radius=0.115, depth=5.30, segments=10,
                    center=(2.65, 0.0, 0.0), rot_deg=(0.0, 90.0, 0.0))
    # Signature mid-barrel fume extractor (bore evacuator)
    bc.add_cylinder(bm_barrel, radius=0.185, depth=0.85, segments=10,
                    center=(2.35, 0.0, 0.0), rot_deg=(0.0, 90.0, 0.0))
    # Muzzle reference sensor collar
    bc.add_cylinder(bm_barrel, radius=0.135, depth=0.22, segments=10,
                    center=(5.25, 0.0, 0.0), rot_deg=(0.0, 90.0, 0.0))
    barrel_obj = bc.create_mesh_object("Barrel", bm_barrel, mat_gun, parent=turret_obj, location=(1.85, 0.0, 0.46))
    if wreck:
        barrel_obj.rotation_euler = (0.0, math.radians(16.0), 0.0)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--preview-dir", default="")
    args = parser.parse_args(argv)

    intact_glb = os.path.join(args.out_dir, "vld_mbt_leopard2a7.glb")
    wreck_glb = os.path.join(args.out_dir, "vld_mbt_leopard2a7_wreck.glb")

    build_leopard_mbt(wreck=False)
    bc.export_glb(intact_glb)
    if args.preview_dir:
        bc.render_isometric_preview(os.path.join(args.preview_dir, "vld_mbt_leopard2a7_preview.png"),
                                    target_center=(1.1, 0.0, 1.3), ortho_scale=13.5)

    build_leopard_mbt(wreck=True)
    bc.export_glb(wreck_glb)
    if args.preview_dir:
        bc.render_isometric_preview(os.path.join(args.preview_dir, "vld_mbt_leopard2a7_wreck_preview.png"),
                                    target_center=(1.1, 0.0, 1.3), ortho_scale=13.5)

    print(f"[ASSET-GEN] Built {intact_glb} and {wreck_glb}")


if __name__ == "__main__":
    main()
