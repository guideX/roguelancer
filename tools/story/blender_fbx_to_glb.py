"""Headless Blender conversion: one Mixamo FBX (skinned mesh + skeleton + one clip) -> one GLB.

Run through Convert-MixamoFbxToGlb.ps1, or directly:
  blender --background --factory-startup --python blender_fbx_to_glb.py -- <input.fbx> <output.glb> [--no-animation] [--clip-name NAME]

The source FBX is opened read-only; nothing is written next to it. The output keeps Blender's
default glTF conventions (Y-up, metres, +Z forward for Mixamo rigs), which match Roguelancer's
CharacterGltfAsset reader and CharacterModelConfiguration.AdamMixamo. Every file converted from
the same Mixamo character keeps the same node order, which matters because Roguelancer clips bind
to nodes by index (CharacterAnimationCompatibility verifies this by name at load time).
"""
import sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
if len(argv) < 2:
    raise SystemExit("usage: -- <input.fbx> <output.glb> [--no-animation] [--clip-name NAME]")
source, target = argv[0], argv[1]
animate = "--no-animation" not in argv
clip_name = argv[argv.index("--clip-name") + 1] if "--clip-name" in argv else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=source, automatic_bone_orientation=False, use_anim=animate)

# Mixamo FBX files carry one action; name it after the clip so the GLB is self-describing.
actions = list(bpy.data.actions)
if clip_name and actions:
    actions[0].name = clip_name
for image in bpy.data.images:
    if image.packed_file is None and image.source == "FILE":
        try:
            image.pack()
        except RuntimeError:
            pass

bpy.ops.export_scene.gltf(
    filepath=target,
    export_format="GLB",
    export_yup=True,
    export_apply=False,
    export_skins=True,
    export_animations=animate,
    export_animation_mode="ACTIONS",
    export_force_sampling=True,
    export_frame_range=False,
    export_def_bones=False,
    export_morph=False,
    export_image_format="AUTO",
)
print(f"[CONVERT] {source} -> {target}; actions={[a.name for a in actions]}; meshes={len(bpy.data.meshes)}; armatures={len(bpy.data.armatures)}; images={len(bpy.data.images)}")
