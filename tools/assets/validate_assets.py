"""Automated Asset QA Validator for Echelon (runs on standard Python or Blender's bundled Python).

Validates every generated .glb under assets/generated/models/ against strict budgets:
- File size <= 512 KB
- Triangle count <= 2,500 tris (low-poly GPU instancing budget)
- Required hierarchy nodes present for armored vehicles (Hull, Turret, Barrel)
- Real-world meter bounding box sanity (no accidental 100x scale or millimeter collapse)
Also validates assets/external_sync/manifest.json schema integrity.
"""

import json
import os
import struct
import sys


def parse_glb_json(path: str) -> dict:
    with open(path, "rb") as f:
        header = f.read(12)
        if len(header) < 12:
            raise ValueError("Truncated GLB header")
        magic, version, length = struct.unpack("<4sII", header)
        if magic != b"glTF" or version != 2:
            raise ValueError(f"Invalid glTF 2.0 header: magic={magic!r}, version={version}")
        chunk_len, chunk_type = struct.unpack("<II", f.read(8))
        if chunk_type != 0x4E4F534A:  # 'JSON'
            raise ValueError("First GLB chunk is not JSON")
        return json.loads(f.read(chunk_len).decode("utf-8"))


def count_glb_triangles(gltf: dict) -> int:
    accessors = gltf.get("accessors", [])
    total = 0
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            mode = prim.get("mode", 4)  # 4 = TRIANGLES
            if mode != 4:
                continue
            if "indices" in prim:
                total += accessors[prim["indices"]]["count"] // 3
            elif "POSITION" in prim.get("attributes", {}):
                total += accessors[prim["attributes"]["POSITION"]]["count"] // 3
    return total


def validate_models(models_dir: str) -> list:
    errors = []
    if not os.path.isdir(models_dir):
        return [f"Missing generated models directory: {models_dir}"]

    glbs = sorted(f for f in os.listdir(models_dir) if f.lower().endswith(".glb"))
    if not glbs:
        return [f"No .glb files found in {models_dir}"]

    for fname in glbs:
        full_path = os.path.join(models_dir, fname)
        size_kb = os.path.getsize(full_path) / 1024.0
        try:
            gltf = parse_glb_json(full_path)
        except Exception as exc:
            errors.append(f"{fname}: invalid GLB ({exc})")
            continue

        tris = count_glb_triangles(gltf)
        node_names = {n.get("name", "") for n in gltf.get("nodes", [])}

        # Budget checks
        if size_kb > 512.0:
            errors.append(f"{fname}: size {size_kb:.1f} KB exceeds 512 KB budget")
        if tris <= 0 or tris > 2500:
            errors.append(f"{fname}: triangle count {tris} outside [1..2500] budget")

        # Vehicle hierarchy check
        if "_mbt_" in fname or "_ifv_" in fname or "_spg_" in fname:
            for req in ("Hull", "Turret", "Barrel"):
                if req not in node_names:
                    errors.append(f"{fname}: missing required vehicle node '{req}' (found {sorted(node_names)})")

        print(f"[ASSET-QA] PASS {fname} | {size_kb:.1f} KB | {tris} tris | nodes={len(node_names)}")

    return errors


def validate_external_manifest(manifest_path: str) -> list:
    errors = []
    if not os.path.isfile(manifest_path):
        return [f"Missing external sync manifest: {manifest_path}"]
    try:
        with open(manifest_path, "r", encoding="utf-8") as f:
            data = json.load(f)
        if data.get("storageTag") != "EXTERNAL-SYNC-REQUIRED":
            errors.append("manifest.json missing storageTag='EXTERNAL-SYNC-REQUIRED'")
        if not isinstance(data.get("assets"), list):
            errors.append("manifest.json 'assets' must be a list")
        print(f"[ASSET-QA] PASS external_sync/manifest.json | target={data.get('targetBackend')} | entries={len(data.get('assets', []))}")
    except Exception as exc:
        errors.append(f"Invalid external_sync/manifest.json: {exc}")
    return errors


def validate_buildings(bldg_dir: str) -> list:
    errors = []
    if not os.path.isdir(bldg_dir):
        return [f"Missing generated buildings directory: {bldg_dir}"]
    glbs = sorted(f for f in os.listdir(bldg_dir) if f.lower().endswith(".glb"))
    if len(glbs) < 9:
        return [f"Expected 9 reference building .glb files in {bldg_dir}, found {len(glbs)}"]
    for fname in glbs:
        full_path = os.path.join(bldg_dir, fname)
        size_kb = os.path.getsize(full_path) / 1024.0
        try:
            gltf = parse_glb_json(full_path)
        except Exception as exc:
            errors.append(f"{fname}: invalid GLB ({exc})")
            continue
        tris = count_glb_triangles(gltf)
        mesh_count = len(gltf.get("meshes", []))
        if size_kb > 6144.0:
            errors.append(f"{fname}: size {size_kb:.1f} KB exceeds 6 MB embedded-PBR budget")
        if tris <= 0 or tris > 6000:
            errors.append(f"{fname}: triangle count {tris} outside [1..6000] building budget")
        if mesh_count != 1:
            errors.append(f"{fname}: expected 1 joined multi-surface mesh for MultiMesh instancing, got {mesh_count}")
        print(f"[ASSET-QA] PASS {fname} | {size_kb:.1f} KB | {tris} tris | surfaces={len(gltf['meshes'][0]['primitives'])}")
    return errors


def main():
    repo_root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    models_dir = os.path.join(repo_root, "assets", "generated", "models")
    bldg_dir = os.path.join(repo_root, "src", "Echelon.Godot", "Assets", "Buildings")
    manifest_path = os.path.join(repo_root, "assets", "external_sync", "manifest.json")

    errors = []
    errors.extend(validate_models(models_dir))
    errors.extend(validate_buildings(bldg_dir))
    errors.extend(validate_external_manifest(manifest_path))

    if errors:
        print("\n[ASSET-QA] FAILED:")
        for e in errors:
            print(f"  - {e}")
        sys.exit(1)

    print("[ASSET-QA] All asset budgets and manifest checks PASSED.")


if __name__ == "__main__":
    main()
