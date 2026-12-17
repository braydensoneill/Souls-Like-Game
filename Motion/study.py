"""Blender 5.3 background script: -- create | export | review. Run from repo root."""
import sys
from math import radians, atan2
from pathlib import Path
import bpy
from mathutils import Quaternion, Vector

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / 'DualFlow.blend'
OUT = ROOT.parent / 'Assets/MotionPrototype'
scene = bpy.context.scene
P = 'mixamorig:'
SWINGS = ('DW_Right','DW_Left','DW_Right_02','DW_Left_02')
TAKES = {'DW_Idle': 240, 'DW_Walk': 100, **dict(zip(SWINGS, (91,91,96,96)))}
SIDES = [('Right', -1), ('Left', 1)]


def update():
    bpy.context.view_layer.update()


def build():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete()
    bpy.ops.import_scene.fbx(filepath=str(ROOT.parent / 'Assets/Data/Characters/Player/Art_Player.fbx'), use_anim=False)
    rig = bpy.data.objects['Armature']
    bpy.context.view_layer.objects.active = rig
    rig.animation_data_create()
    scene.render.fps = 100
    scene.render.fps_base = 1
    bpy.ops.object.mode_set(mode='EDIT')
    controls = rig.data.collections.new('IK • targets and poles')
    for side, sign in SIDES:
        # Imported FBX display tails point along local Y, not necessarily at the next pivot.
        for parent, child in [('Arm','ForeArm'), ('ForeArm','Hand'), ('UpLeg','Leg'), ('Leg','Foot')]:
            bones = rig.data.edit_bones
            bones[P+side+parent].tail = bones[P+side+child].head
        for suffix in ('Wrist', 'Elbow', 'Ankle', 'Knee'):
            b = rig.data.edit_bones.new(side + suffix)
            b.head = (sign * 20, 0, 0)
            b.tail = b.head + Vector((0, 9, 0))
            b.use_deform = False
            controls.assign(b)
    bpy.ops.object.mode_set(mode='OBJECT')
    rig.data.display_type = 'STICK'
    rig.show_in_front = True
    for side, sign in SIDES:
        # One-metre clearance proxy. Bone parenting is relative to the hand tail.
        hand = rig.pose.bones[P+side+'Hand']
        bpy.ops.mesh.primitive_cube_add(size=1)
        ref = bpy.context.object
        ref.name = side+' grip envelope (reference only)'
        ref.dimensions = (.033, .97, .018)
        ref.location = rig.matrix_world @ hand.head + Vector((sign*.09,-.38,0))
        update()
        world = ref.matrix_world.copy()
        ref.parent, ref.parent_type, ref.parent_bone = rig, 'BONE', hand.name
        update()
        ref.matrix_world = world
        for link, goal, pole in [('ForeArm', 'Wrist', 'Elbow'), ('Leg', 'Ankle', 'Knee')]:
            bone = rig.pose.bones[P + side + link]
            c = bone.constraints.new('IK')
            c.target = c.pole_target = rig
            c.subtarget, c.pole_subtarget = side + goal, side + pole
            c.chain_count = 2
            c.use_stretch = False
            # Set influence to zero to work in FK; match the pose before keying a switch.
            for name in (goal, pole):
                rig.data.bones[side + name].color.palette = 'THEME04' if sign > 0 else 'THEME03'
        rig.data.bones[P + side + 'Foot'].use_inherit_rotation = False
    bpy.context.view_layer.objects.active = rig
    return rig


def target(name, xyz, t):
    b = rig.pose.bones[name]
    b.location = inv @ Vector(xyz) - b.bone.head_local
    b.keyframe_insert('location', frame=t, group=name)


def turn(name, t, **axes):
    b = rig.pose.bones[P + name]
    basis = (rig.matrix_world @ b.bone.matrix_local).to_quaternion()
    q = Quaternion()
    for axis, angle in axes.items():
        q @= Quaternion({'X': (1,0,0), 'Y': (0,1,0), 'Z': (0,0,1)}[axis], radians(angle))
    b.rotation_quaternion = basis.inverted() @ q @ basis
    b.keyframe_insert('rotation_quaternion', frame=t, group=name)


def calibrate():
    # Align each joint's projected bend with its pole, independent of FBX bone roll.
    update()
    for side, _ in SIDES:
        for link in ('Leg', 'ForeArm'):
            b = rig.pose.bones[P + side + link]
            c = b.constraints[0]
            axis = (b.tail - b.parent.head).normalized()
            def project(v):
                return (v - axis * axis.dot(v)).normalized()
            start = project(b.head - b.parent.head)
            goal = project(rig.pose.bones[c.pole_subtarget].head - b.parent.head)
            angle = atan2(axis.dot(start.cross(goal)), start.dot(goal))
            c.pole_angle = angle
            update()
            if project(b.head - b.parent.head).dot(goal) < .99:
                c.pole_angle = -angle
                update()


def body(t, x, height, yaw, tilt, pitch, gaze):
    b = rig.pose.bones[P + 'Hips']
    b.location = b.bone.matrix_local.inverted() @ (inv @ Vector((x, 0, height)))
    b.keyframe_insert('location', frame=t, group='Hips')
    turn('Hips', t, Z=yaw * .18, Y=tilt)
    turn('Spine', t, X=pitch * .45, Z=yaw * .21)
    turn('Spine1', t, X=pitch * .35, Z=yaw * .27, Y=-tilt * .5)
    turn('Spine2', t, X=pitch * .2, Z=yaw * .34)
    turn('Neck', t, Z=(gaze-yaw)*.42, X=-pitch*.35)
    turn('Head', t, Z=(gaze-yaw)*.58, X=-pitch*.48, Y=-tilt*.4)


def reach(t, side, sign, pose, free_wrist=False):
    x, depth, z, wing, flex = pose
    target(side+'Wrist', (sign*x, -depth, z), t)
    target(side+'Elbow', (sign*wing, .48, .76), t)
    turn(side+'Shoulder', t, Z=-sign*(depth*24-3), Y=-sign*(z-1.1)*12)
    if not free_wrist:
        turn(side+'Hand', t, X=-46, Z=sign*(22-flex), Y=sign*4)


def feet(t, side, sign, y, lift=0, roll=0, width=.155):
    target(side+'Ankle', (sign*width, y, .104+lift), t)
    target(side+'Knee', (sign*width*1.55, -.75, .51), t)
    turn(side+'Foot', t, X=roll, Z=sign*(10 if width>.12 else 4))
    turn(side+'ToeBase', t, X=-max(0, roll)*.72)


# Coordinates in metres. Reach poses: outward, forward, height, elbow spread, wrist break.
LOW = (.315,.216,1.071,.63,4)
LEAD = (.305,.34,1.15,.53,1)

# Each delivery ends at the next one's load. Values are authored in the
# active hand's half-space: outward, forward, height, elbow spread, wrist.
LOADS = [(.49,.15,1.44,.84,0), (.51,.16,1.10,.78,0),
         (.45,.19,1.54,.73,0), (.53,.12,1.32,.86,0)]
FINISHES = [(-.065,.40,1.06,.55,0), (-.04,.39,1.41,.57,0),
            (.015,.37,1.01,.63,0), (-.08,.405,1.24,.54,0)]


def swing(name, length):
    i = SWINGS.index(name)
    right = i % 2 == 0
    side, sign = SIDES[i % 2]
    other, opposite = SIDES[1-i % 2]
    low, lead = (LOW, LEAD) if right else (LEAD, LOW)
    # Entry trims 15%; blending ends near 27%. At 67% the previous action
    # can release. Follow-through therefore holds the same silhouette until 76%.
    def frame(progress): return 1 + round(length*progress/100)
    for pct,yaw,lean,look in [(0,-9,5,1),(15,-23,6,0),(26,-25,5,4),(33,-20,5,6),
                              (42,-4,6,5),(52,15,7,2),(67,23,6,0),(74,25,5,-4),
                              (85,12,5,-2),(100,-9,5,1)]:
        k = 1 if pct in (0,100) else -sign
        body(frame(pct),-.018,.954,yaw*k,-1,lean,look*k)
    load = LOADS[i]
    finish = FINISHES[i]
    high = [1.44,1.09,1.53,1.32][i]
    middle = [1.26,1.22,1.34,1.29][i]
    poses = [
        (0,low,lead), (15,load,FINISHES[i-1]),
        (26,(load[0]+.018,load[1]-.02,high+.015,.79,0),(.005,.395,FINISHES[i-1][2],.56,0)),
        (34,(.535,.195,high,.84,0),(.12,.365,1.15,.58,0)),
        (41,(.455,.352,high*.65+middle*.35,.79,0),(.26,.305,1.09,.59,0)),
        (49,(.245,.49,middle,.72,0),(.365,.20,1.065,.68,0)),
        (57,(.053,.465,(middle+finish[2])*.5,.62,0),(.425,.13,1.13,.72,0)),
        (67,finish,LOADS[(i+1)%4]), (75,finish,LOADS[(i+1)%4]),
        (87,(.138,.34,1.105,.53,0),(.373,.242,1.20,.63,0)), (100,low,lead)]
    for pct,active,passive in poses:
        t = frame(pct)
        reach(t,side,sign,active,True)
        reach(t,other,opposite,passive,True)
    # Roll about the forearm separately from radial wrist bend. Match both
    # hands across each link rather than returning the passive arm to idle.
    starts = [(-107,11),(-93,14),(-112,9),(-100,12)]
    ends = [(7,16),(-8,15),(14,19),(5,17)]
    for pct,active,passive in [
            (0,(-46,22-low[4]),(-46,22-lead[4])), (15,starts[i],ends[i-1]),
            (26,starts[i],ends[i-1]), (37,(-115,24),(-33,24)),
            (47,(-93,34),(-58,18)), (55,(-32,29),(-79,14)),
            (67,ends[i],starts[(i+1)%4]), (75,ends[i],starts[(i+1)%4]),
            (87,(-22,21),(-65,16)), (100,(-46,22-low[4]),(-46,22-lead[4]))]:
        for hand,s,(roll,bend) in [(side,sign,active),(other,opposite,passive)]:
            turn(hand+'Hand',frame(pct),X=roll,Z=s*bend,Y=s*4)


def author(name, length):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data.action = action
    for side, s in SIDES:
        # Break the perfectly collinear T-pose before solving two-link arms.
        turn(side+'ForeArm', 1, Z=-s*32)
        for finger in ('Index','Middle','Ring','Pinky'):
            for i, curl in enumerate((55,72,48),1):
                turn(side+'Hand'+finger+str(i), 1, Y=s*curl)
        turn(side+'HandThumb1', 1, Z=s*29)
    if name == 'DW_Walk':
        for t,x,z,yaw,tilt in [(1,0,.959,-9,0),(12,.022,.942,-7,2),(27,.042,.982,1,3),(40,.026,.992,7,2),(51,0,.959,9,0),(62,-.022,.942,7,-2),(77,-.042,.982,-1,-3),(90,-.026,.992,-8,-2),(101,0,.959,-9,0)]:
            body(t,-x,z-.023,yaw,-tilt,5,1)
        for side,s in SIDES:
            for phase,y,h,r in [(0,-.225,.022,-10),(8,-.145,0,0),(27,.045,0,0),(43,.205,.016,8),(53,.29,.074,26),(65,.22,.116,32),(79,-.007,.081,9),(91,-.17,.046,-6),(100,-.225,.022,-10)]:
                # Offset left by half a stride; include exact seam samples on both sides.
                t = (phase + (50 if s>0 else 0)) % 100 + 1
                feet(t,side,s,y,h,r,.098)
                if t==1: feet(101,side,s,y,h,r,.098)
                if s>0 and phase in (27,43,53,65):
                    feet(t+(100 if phase>50 else -100),side,s,y,h,r,.098)
            for t,d,z in [(1,.23,1.06),(10,.19,1.04),(36,.30,1.10),(57,.37,1.16),(83,.29,1.10),(101,.23,1.06)]:
                reach(t,side,s,(.305,d if s<0 else .56-d,z+.035 if s<0 else 2.235-z,.61,3))
    else:
        for side,s in SIDES: feet(1,side,s,-s*.105)
        if name=='DW_Idle':
            for t,x,z,y,p,g in [(1,-.018,.954,-9,5,1),(53,-.008,.962,-7,4,0),(111,.014,.951,-6,5,-3),(164,.006,.959,-8,4,-1),(216,-.016,.953,-10,5,2),(241,-.018,.954,-9,5,1)]:
                body(t,x,z,y,-1,p,g)
            for t,r,l in [(1,LOW,LEAD),(62,(.35,.24,1.025,.65,2),(.31,.35,1.17,.55,0)),(127,(.337,.23,1.003,.64,5),(.30,.33,1.14,.54,3)),(177,(.35,.235,1.02,.64,3),(.31,.34,1.16,.53,2)),(241,LOW,LEAD)]:
                reach(t,'Right',-1,r); reach(t,'Left',1,l)
            calibrate()
        else:
            swing(name,length)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 1, length+1
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for curve in bag.fcurves:
                    for key in curve.keyframe_points:
                        key.interpolation = 'BEZIER'
                        key.handle_left_type = key.handle_right_type = 'AUTO_CLAMPED'
    action.asset_mark()


def select(name):
    rig.animation_data.action = bpy.data.actions[name]
    scene.frame_start, scene.frame_end = 1, TAKES[name]+1
    scene.frame_set(1)


def export():
    OUT.mkdir(exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    for name in TAKES:
        select(name)
        bpy.ops.export_scene.fbx(filepath=str(OUT / (name+'.fbx')), use_selection=True,
            object_types={'ARMATURE'}, add_leaf_bones=False, use_armature_deform_only=True,
            bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_simplify_factor=0)


def review():
    folder = ROOT/'Review'
    folder.mkdir(exist_ok=True)
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'SINGLE'
    scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 300, 360
    scene.render.resolution_percentage = 100
    bpy.ops.object.camera_add()
    cam = scene.camera = bpy.context.object
    cam.data.type, cam.data.ortho_scale = 'ORTHO', 2.22
    for name, length in TAKES.items():
        select(name)
        for view, pos in enumerate([(0,-4,1),(-4,0,1),(0,4,1.4),(2.8,3,1.7)]):
            cam.location = pos
            cam.rotation_euler = (Vector((0,0,.94))-cam.location).to_track_quat('-Z','Y').to_euler()
            for i,percent in enumerate([0,27,41,51,66,82]):
                scene.frame_set(1+round(length*percent/100))
                scene.render.filepath = str(folder / f'{name}-{view*6+i:02}.png')
                bpy.ops.render.render(write_still=True)


mode = sys.argv[-1]
if mode == 'create':
    if SOURCE.exists(): raise FileExistsError('Keep existing edits; create a separate study directory')
    rig = build()
    inv = rig.matrix_world.inverted()
    for name,length in TAKES.items(): author(name,length)
    select('DW_Idle')
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
else:
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE))
    scene = bpy.context.scene
    rig = bpy.data.objects['Armature']
    {'export':export, 'review':review}[mode]()