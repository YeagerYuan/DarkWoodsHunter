"""Convert one self-contained static GLB to a Unity FBX and URP texture set.

blender --background --factory-startup --disable-autoexec --python-exit-code 1 \
    --python Tools/Blender/tripo_prop.py -- input.glb new_directory
"""
import json
from pathlib import Path
import shutil
import struct
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix


def prepare_glb(source, target):
    """Validate before Blender opens anything. Use stable IDs even for unnamed materials."""
    header = struct.Struct("<4sIIII")
    with source.open("rb") as stream:
        magic, version, size, length, kind = header.unpack(stream.read(header.size))
        if (magic, version, kind) != (b"glTF", 2, 0x4E4F534A) or size != source.stat().st_size:
            raise ValueError("需要有效的 GLB 2.0 文件")
        doc = json.loads(stream.read(length))
        for resource in doc.get("buffers", []) + doc.get("images", []):
            uri = resource.get("uri")
            # Blender can resolve malformed data: URIs as relative file paths.
            if uri is not None and not (uri.startswith("data:") and ";base64," in uri):
                raise ValueError("仅接受内嵌资源，禁止外部图片和缓冲区")
        if doc.get("skins") or doc.get("animations") or any("skin" in n for n in doc.get("nodes", [])):
            raise ValueError("静态道具不支持骨骼和动画")

        materials = doc.setdefault("materials", [])
        default = len(materials)
        for mesh in doc.get("meshes", []):
            for primitive in mesh["primitives"]:
                if primitive.get("targets"):
                    raise ValueError("静态道具不支持形态键")
                if "material" not in primitive:
                    if len(materials) == default:
                        materials.append({})
                    primitive["material"] = default
        for index, material in enumerate(materials):
            material["name"] = f"Source{index}"
        for index, image in enumerate(doc.get("images", [])):
            image["name"] = f"Texture{index}"

        data = json.dumps(doc, separators=(",", ":")).encode()
        data += b" " * (-len(data) % 4)
        with target.open("xb") as output:
            output.write(header.pack(magic, version, size - length + len(data), len(data), kind))
            output.write(data)
            shutil.copyfileobj(stream, output)
    return doc


def merge_meshes():
    objects = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.data.polygons]
    if not objects:
        raise ValueError("GLB 没有可导出的三角面")
    bpy.ops.object.select_all(action='DESELECT')
    for obj, matrix in [(o, o.matrix_world.copy()) for o in objects]:
        if obj.data.users > 1:
            obj.data = obj.data.copy()
        mesh = obj.data
        # Preserve split normals even with nonuniform scale or a mirrored parent.
        if matrix != Matrix.Identity(4):
            normals = np.empty((len(mesh.loops), 3), dtype=np.float32)
            mesh.corner_normals.foreach_get("vector", normals.ravel())
            normals = normals @ np.array(matrix.to_3x3().inverted())
            normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
            mesh.transform(matrix)
            if matrix.is_negative:
                mesh.flip_normals()
                normals = normals.reshape(-1, 3, 3)[:, [0, 2, 1]].reshape(-1, 3)
            mesh.normals_split_custom_set(normals)
        obj.parent = None
        obj.matrix_world = Matrix.Identity(4)
        obj.select_set(True)
    prop = bpy.context.view_layer.objects.active = objects[0]
    bpy.context.view_layer.update()
    if len(objects) > 1 and bpy.ops.object.join() != {'FINISHED'}:
        raise ValueError("合并网格失败")
    prop.name = prop.data.name = "Prop"
    return prop


def export_material(doc, source, name, folder):
    pbr = source.get("pbrMetallicRoughness", {})
    metal = pbr.get("metallicFactor", 1.0)
    rough = pbr.get("roughnessFactor", 1.0)

    def texture(info, color_space):
        idx = doc["textures"][info["index"]]["source"]
        image = bpy.data.images[f"Texture{idx}"]
        image.colorspace_settings.name = color_space
        if not image.size[0]:
            raise ValueError(f"{name} 纹理解码失败")
        return image

    def save(image, suffix):
        image.file_format = 'PNG'
        image.save(filepath=str(folder / f"{name}_{suffix}.png"), save_copy=True)

    if "baseColorTexture" in pbr:
        base = texture(pbr["baseColorTexture"], "sRGB")
    else:
        base = bpy.data.images.new("White", 1, 1)
        base.generated_color = (1, 1, 1, 1)
    save(base, "BaseColor")
    normal = source.get("normalTexture")
    if normal:
        save(texture(normal, "Non-Color"), "Normal")

    if "metallicRoughnessTexture" in pbr:
        orm = texture(pbr["metallicRoughnessTexture"], "Non-Color")
        width, height = orm.size
        pixels = np.empty((width * height, 4), dtype=np.float32)
        orm.pixels.foreach_get(pixels.ravel())
        # glTF B/G -> Unity R/A. Both channels are linear, including fully rough pixels.
        pixels[:, 0] = pixels[:, 2] * metal
        pixels[:, 3] = 1 - pixels[:, 1] * rough
        pixels[:, 1:3] = 0
        packed = bpy.data.images.new("MetallicSmoothness", width, height, alpha=True, is_data=True)
        packed.alpha_mode = 'CHANNEL_PACKED'
        packed.pixels.foreach_set(pixels.ravel())
        save(packed, "MetallicSmoothness")
        metal, rough = 1.0, 0.0
    return dict(name=name, color=pbr.get("baseColorFactor", [1, 1, 1, 1]),
                metallic=metal, smoothness=1 - rough, normalScale=(normal or {}).get("scale", 1.0))


def main(source, folder):
    if not bpy.app.background or bpy.data.filepath:
        raise RuntimeError("请在独立的 Blender 后台进程中运行")
    if folder.exists() or folder.is_symlink():
        raise FileExistsError(folder)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with tempfile.TemporaryDirectory() as scratch:
        model = Path(scratch) / "model.glb"
        doc = prepare_glb(source, model)
        if bpy.ops.import_scene.gltf(filepath=str(model), import_shading='NORMALS') != {'FINISHED'}:
            raise ValueError("GLB 导入失败")
        prop = merge_meshes()
        folder.mkdir(parents=True)
        materials = []
        # Keep only clean named slots in the FBX. Unity assigns the external textures.
        for i, slot in enumerate(prop.material_slots):
            source_id = int(slot.material.name.split(".")[0].removeprefix("Source"))
            name = f"M{i:03d}"
            materials.append(export_material(doc, doc["materials"][source_id], name, folder))
            slot.material = bpy.data.materials.new(name)
        result = bpy.ops.export_scene.fbx(
            filepath=str(folder / "Prop.fbx"), use_selection=True, object_types={'MESH'},
            axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
            bake_space_transform=True, use_triangles=True, bake_anim=False, path_mode='STRIP')
        if result != {'FINISHED'}:
            raise ValueError("FBX 导出失败")
        (folder / "manifest.json").write_text(json.dumps({"materials": materials}, indent=2) + "\n")


if __name__ == "__main__":
    main(*(Path(arg).absolute() for arg in sys.argv[sys.argv.index("--") + 1:]))
