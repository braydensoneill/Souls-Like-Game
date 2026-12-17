"""Run in a fresh background Blender process. Unity imports the unmodified FBX."""
from pathlib import Path
import re
import bpy

folder = Path(__file__).resolve().parent
source = folder.parent / 'Assets/MotionPrototype/DualWield_Combo.fbx'
dest = folder / 'DualWield_Combo.blend'
if not bpy.app.background or dest.exists():
    raise RuntimeError('Use a new background session and preserve the existing master')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 60
bpy.ops.import_scene.fbx(filepath=str(source), anim_offset=0, use_anim=True)
arm = next(o for o in scene.objects if o.type == 'ARMATURE')
original = arm.animation_data.action
original.name = 'DualWield_Combo'
original.use_fake_user = True
arm.show_in_front = True
arm.data.display_type = 'OCTAHEDRAL'
scene.frame_start, scene.frame_end = map(round, original.frame_range)
meta = source.with_suffix('.fbx.meta').read_text()
parts = re.split(r'(?m)^    - serializedVersion: 16\s*$', meta)
for take in parts:
    m = re.search(r'name: (DualWield_Attack_\d+_[RL])\s', take)
    if not m or 'mirror: 0' not in take:
        continue
    start,end = [int(re.search(rf'{key}Frame: (\d+)',take)[1]) for key in ('first','last')]
    action = original.copy()
    action.name = m[1]
    action.use_fake_user = True
    action.use_frame_range = True
    action.frame_start,action.frame_end = start,end
    action.asset_mark()
    scene.timeline_markers.new(action.name,frame=start)
    for phase,event in re.findall(r'- time: ([\d.]+)\s+functionName: (OpenDamageCollider|CloseDamageCollider|EnableCombo)',take):
        frame = start + round(float(phase)*(end-start))
        action.pose_markers.new(event).frame = frame
    print(action.name,start,end)
assert len(bpy.data.actions)==4
scene.frame_set(35)
bpy.ops.wm.save_as_mainfile(filepath=str(dest))