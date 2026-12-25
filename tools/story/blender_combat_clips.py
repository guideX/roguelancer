"""Headless Blender conversion: Mixamo FBX combat clips -> skeleton-only GLBs (no mesh, no textures).

Run through Build-CombatClips.ps1, or directly:
  blender --background --factory-startup --python blender_combat_clips.py -- <input.fbx> <output.glb> [<input.fbx> <output.glb> ...]

Combat clips are retargeted at load time by bone name (CharacterClipRetargeter), so one file serves
every Mixamo-rigged character and the mesh is not needed. Dropping it turns 15-120 MB files into a
few hundred KB. The skeleton's node transforms are the rest pose, which the retargeter relies on.
Source FBX files are opened read-only. Paths must be absolute.
"""
import os
import sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
if len(argv) < 2 or len(argv) % 2:
    raise SystemExit("usage: -- <input.fbx> <output.glb> [...]")

for source, target in zip(argv[0::2], argv[1::2]):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source, automatic_bone_orientation=False, use_anim=True)
    for obj in [o for o in bpy.data.objects if o.type != "ARMATURE"]:
        bpy.data.objects.remove(obj, do_unlink=True)
    actions = list(bpy.data.actions)
    if len(actions) != 1:
        raise SystemExit(f"{source}: expected exactly one action, found {len(actions)}")
    actions[0].name = os.path.splitext(os.path.basename(target))[0]
    bpy.ops.export_scene.gltf(
        filepath=target,
        export_format="GLB",
        export_yup=True,
        export_apply=False,
        export_skins=True,
        export_animations=True,
        export_animation_mode="ACTIONS",
        export_force_sampling=True,
        export_frame_range=False,
        export_def_bones=False,
        export_rest_position_armature=True,
    )
    print(f"[COMBAT CLIP] {source} -> {target}")
