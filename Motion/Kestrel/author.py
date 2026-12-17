"""Blender 5.3: -- build | review | export. No model, rig or motion input."""
import sys
from math import radians, atan2
from pathlib import Path
import bpy
from mathutils import Vector, Quaternion, Matrix

HERE = Path(__file__).resolve().parent
MASTER = HERE / 'KestrelRig.blend'
OUTPUT = HERE.parents[1] / 'Assets/MotionPrototype'
SWINGS = ('DW_Right', 'DW_Left', 'DW_Right_02', 'DW_Left_02')
LENGTH = dict(DW_Idle=240, DW_Walk=100, Backstep=93, **dict(zip(SWINGS, (91,91,96,96))))
SIDES = [('Right',-1), ('Left',1)]
V = Vector


def update():
    bpy.context.view_layer.update()


def skeleton():
    data = bpy.data.armatures.new('Kestrel · deformation')
    obj = bpy.data.objects.new('Kestrel', data)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    obj.show_in_front = True
    data.display_type = 'STICK'
    bpy.ops.object.mode_set(mode='EDIT')
    controls = data.collections.new('IK handles')
    def joint(name, start, end, parent=None):
        bone = data.edit_bones.new(name)
        bone.head, bone.tail = start, end
        if parent:
            bone.parent = data.edit_bones[parent]
        if name.startswith('CTL'):
            bone.use_deform = False
            controls.assign(bone)
        elif abs((bone.tail-bone.head).normalized().z)<.95:
            bone.align_roll(V((0,0,1)))
        return name
    axis = [(0,0,.995),(0,0,1.095),(0,.018,1.218),(0,.028,1.345),
            (0,.013,1.49),(0,-.012,1.592),(0,-.022,1.791)]
    parent = None
    for index,name in enumerate(('Hips','Spine','Chest','UpperChest','Neck','Head')):
        parent = joint(name,axis[index],axis[index+1],parent)
    for side,s in SIDES:
        def chain(parent,names,points):
            for name,a,b in zip(names,points,points[1:]):
                parent = joint(side+name,(s*a[0],*a[1:]),(s*b[0],*b[1:]),parent)
        chain('UpperChest',('Shoulder','UpperArm','LowerArm','Hand'),
              [(.045,.012,1.429),(.183,.012,1.431),(.458,.027,1.431),(.738,.012,1.431),(.84,.012,1.431)])
        chain('Hips',('UpperLeg','LowerLeg','Foot','Toes'),
              [(.094,0,.935),(.094,-.024,.514),(.094,.012,.089),(.094,-.126,.034),(.094,-.213,.028)])
        for digit,y,span in [('Index',-.022,.079),('Middle',0,.087),('Ring',.022,.081),('Little',.043,.064)]:
            chain(side+'Hand', ['Hand'+digit+j for j in ('1','2','3')],
                  [(.83+f*span,y,1.431) for f in (0,.44,.76,1)])
        chain(side+'Hand',('HandThumb1','HandThumb2','HandThumb3'),
              [(.766,-.009,1.421),(.797,-.04,1.414),(.82,-.056,1.408),(.842,-.07,1.406)])
        for part in ('Palm','Heel','Elbow','Knee'):
            joint('CTL_'+side+part,(0,0,0),(0,.081,0))
    bpy.ops.object.mode_set(mode='OBJECT')
    for side,s in SIDES:
        for link,goal,pole in [('LowerArm','Palm','Elbow'),('LowerLeg','Heel','Knee')]:
            ik = obj.pose.bones[side+link].constraints.new('IK')
            ik.target = ik.pole_target = obj
            ik.subtarget = 'CTL_'+side+goal
            ik.pole_subtarget = 'CTL_'+side+pole
            ik.chain_count, ik.use_stretch = 2,False
            for key in (goal,pole):
                data.bones['CTL_'+side+key].color.palette = 'THEME03' if s<0 else 'THEME04'
        data.bones[side+'Foot'].use_inherit_rotation = False
    obj.animation_data_create()
    return obj


def mannequin():
    # Rigid volumes in rest space, attached to the new bone frames, not exported.
    def volume(bone,center,radii,color,tilt=0):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=1)
        part = bpy.context.object
        part.name = 'Form.'+bone
        part.color = (*color,1)
        part.parent,part.parent_type,part.parent_bone = rig,'BONE',bone
        rest = rig.data.bones[bone]
        rest_tail = rest.matrix_local @ Matrix.Translation((0,rest.length,0))
        part.matrix_basis = rest_tail.inverted() @ Matrix.LocRotScale(V(center),Quaternion((0,1,0),tilt),V(radii))
    ink,linen,brass = (.07,.12,.19),(.57,.64,.63),(.92,.42,.12)
    volume('Hips',(0,0,.969),(.17,.11,.123),ink)
    volume('Spine',(0,0,1.124),(.138,.1,.17),ink)
    volume('Chest',(0,0,1.293),(.179,.122,.187),linen)
    volume('UpperChest',(0,.015,1.4),(.222,.115,.108),ink)
    volume('Neck',(0,0,1.53),(.066,.068,.097),brass)
    volume('Head',(0,-.018,1.66),(.095,.106,.138),linen)
    volume('Head',(0,-.108,1.679),(.089,.033,.032),ink)
    for side,s in SIDES:
        accent = brass if s<0 else (.14,.51,.52)
        for part,size,tint in [('UpperArm',.059,linen),('LowerArm',.049,accent),('Hand',.045,ink),
                              ('UpperLeg',.081,ink),('LowerLeg',.066,linen)]:
            bone = rig.data.bones[side+part]
            mid = (bone.head_local+bone.tail_local)/2
            extent = bone.length*.59
            radii = (size,size,extent) if 'Leg' in part else (extent,size,size)
            volume(bone.name,mid,radii,tint)
        volume(side+'Foot',(s*.094,-.046,.061),(.064,.14,.06),ink)
        volume(side+'Toes',(s*.094,-.155,.038),(.066,.07,.038),accent)
        volume(side+'Hand',(s*.8,-.344,1.431),(.015,.49,.021),accent)
    bpy.context.view_layer.objects.active = rig


def rotate(bone,frame,x=0,y=0,z=0):
    b = rig.pose.bones[bone]
    basis = b.bone.matrix_local.to_quaternion()
    q = Quaternion((0,0,1),radians(z)) @ Quaternion((1,0,0),radians(x)) @ Quaternion((0,1,0),radians(y))
    b.rotation_quaternion = basis.inverted() @ q @ basis
    b.keyframe_insert('rotation_quaternion',frame=frame,group=bone)


def place(bone,frame,point):
    b = rig.pose.bones[bone]
    b.location = b.bone.matrix_local.inverted() @ V(point)
    b.keyframe_insert('location',frame=frame,group=bone)


def poles():
    update()
    for side,_ in SIDES:
        for part in ('LowerArm','LowerLeg'):
            bone = rig.pose.bones[side+part]
            ik = bone.constraints[0]
            axis = (bone.tail-bone.parent.head).normalized()
            def across(v): return (v-axis*v.dot(axis)).normalized()
            desired = across(rig.pose.bones[ik.pole_subtarget].head-bone.parent.head)
            current = across(bone.head-bone.parent.head)
            ik.pole_angle = atan2(axis.dot(current.cross(desired)),current.dot(desired))
            update()
            if desired.dot(across(bone.head-bone.parent.head)) < .99:
                ik.pole_angle *= -1
                update()


def weight(f,shift,height,turn,bank,nod,focus):
    place('Hips',f,(shift,0,height))
    rotate('Hips',f,0,bank,turn*.12)
    rotate('Spine',f,nod*.27,-bank*.3,turn*.22)
    rotate('Chest',f,nod*.42,-bank*.42,turn*.38)
    rotate('UpperChest',f,nod*.31,-bank*.25,turn*.28)
    rotate('Neck',f,-nod*.38,0,(focus-turn)*.53)
    rotate('Head',f,-nod*.43,0,(focus-turn)*.47)


def plant(f,side,s,x,y,z,roll,toe):
    place('CTL_'+side+'Heel',f,(s*x,y,z))
    place('CTL_'+side+'Knee',f,(s*(x+.13),-.74,.49))
    rotate(side+'Foot',f,roll,0,s*toe)
    rotate(side+'Toes',f,-max(0,roll)*.75)


# Palm offsets (out, forward, level), elbow fan, forearm roll and hand break.
TRAIL = (.318,.163,.984,.57,-65,6)
BEACON = (.342,.371,1.304,.53,-69,16)


def arm(f,side,s,key):
    x,d,h,fan,roll,bend = key
    place('CTL_'+side+'Palm',f,(s*x,-d,h))
    place('CTL_'+side+'Elbow',f,(s*fan,.47 if h<1.16 else .31,.54))
    rotate(side+'Shoulder',f,0,-s*(h-1.2)*15,-s*(d*27-2))
    rotate(side+'Hand',f,roll,s*6,s*bend)


def ready():
    for f,shift,z,yaw,bank,nod,focus in [(1,-.032,.929,13,-3,6,-3),(37,-.041,.924,16,-4,7,-1),
            (97,-.016,.944,11,-1,4,5),(139,.012,.94,7,2,5,3),(196,-.008,.932,10,0,6,-6),(241,-.032,.929,13,-3,6,-3)]:
        weight(f,shift,z,yaw,bank,nod,focus)
    for f,key in [(1,TRAIL),(51,(.341,.146,.977,.62,-72,5)),(121,(.307,.182,1.027,.55,-60,9)),
                  (169,(.324,.179,1.009,.58,-64,4)),(241,TRAIL)]: arm(f,'Right',-1,key)
    for f,key in [(1,BEACON),(68,(.322,.366,1.291,.56,-63,16)),(127,(.361,.385,1.343,.56,-74,19)),
                  (177,(.35,.369,1.321,.58,-71,19)),(241,BEACON)]: arm(f,'Left',1,key)


def stride():
    # Two unequal passing poses; the support foot moves backwards at 1 m/s.
    for args in [(1,.006,.953,-11,0,6,-1),(11,-.026,.933,-8,-2,7,0),(26,-.045,.964,2,-3,5,2),
                 (41,-.021,.966,9,-1,4,2),(51,.006,.953,12,1,5,1),(63,.033,.939,8,3,7,-1),
                 (77,.043,.97,-3,3,5,-2),(89,.027,.963,-9,2,5,-1),(101,.006,.953,-11,0,6,-1)]: weight(*args)
    for side,s in SIDES:
        for p,y,z,angle in [(0,-.238,.106,-14),(7,-.168,.089,0),(23,-.008,.089,0),(39,.152,.089,0),
                            (50,.262,.143,23),(59,.287,.187,32),(73,.082,.161,19),(85,-.114,.127,1),(94,-.215,.118,-11)]:
            phase=(p+(50 if s>0 else 0))%100
            for tick in (phase-100,phase,phase+100):
                if -25<=tick<=125: plant(tick+1,side,s,.092,y,z,angle,5)
    for f,r,l in [(1,(.342,.069,.986,.58,-73,4),BEACON),(16,(.361,.061,.994,.61,-81,3),(.32,.391,1.326,.53,-62,18)),
                  (34,(.38,.092,1.043,.78,-61,10),(.325,.263,1.202,.61,-70,12)),(53,(.3,.33,1.188,.67,-39,23),(.41,.017,1.095,.86,-91,3)),
                  (67,(.328,.295,1.154,.64,-45,20),(.388,.033,1.088,.81,-86,6)),(84,(.396,.051,1.038,.81,-69,9),(.307,.289,1.209,.63,-64,16)),
                  (101,(.342,.069,.986,.58,-73,4),BEACON)]:
        arm(f,'Right',-1,r); arm(f,'Left',1,l)


# Alternating silhouettes: low scoop, high fold, shoulder fan, rising return.
# A link is shared by its outgoing and incoming actions (absolute R/L order).
LINK = [(-19,-3,6,(.478,.134,1.026,.68,-109,7),(.153,.401,1.318,.54,-31,25)),
    (26,4,4,(-.076,.436,1.317,.57,-9,26),(.49,.168,1.509,.74,-95,11)),
        (-28,2,8,(.557,.086,1.363,.94,-126,11),(-.054,.354,1.003,.52,-9,19)),
        (18,-4,6,(.023,.438,1.181,.59,-18,23),(.435,.121,1.002,.68,-104,6))]
BREAKS = [
    [(.514,.17,1.048,.71,-119,13),(.426,.385,1.147,.77,-101,31),(.169,.514,1.31,.65,-64,34),(-.034,.466,1.378,.55,-30,28)],
    [(.482,.133,1.634,.86,-119,13),(.404,.36,1.535,.87,-97,29),(.174,.492,1.321,.7,-62,35),(-.02,.42,1.098,.54,-29,28)],
    [(.615,.178,1.372,.99,-131,8),(.492,.368,1.383,.92,-110,26),(.263,.492,1.292,.8,-79,34),(.097,.478,1.208,.66,-37,31)],
    [(.502,.114,.995,.91,-121,13),(.472,.307,1.064,.86,-99,25),(.317,.446,1.208,.75,-63,29),(.157,.437,1.34,.61,-32,24)]]


def passage(index,length):
    def stamp(p): return 1+round(p*length/100)
    def link(p,pose):
        yaw,bank,nod,r,l = pose
        f = stamp(p)
        weight(f,-.032 if p in (0,100) else yaw*.0013,.929,yaw,bank,nod,0)
        arm(f,'Right',-1,r); arm(f,'Left',1,l)
    first,last = LINK[index],LINK[(index+1)%4]
    rest = (13,-3,6,TRAIL,BEACON)
    link(0,rest); link(15,first); link(67,last); link(100,rest)
    active,s = SIDES[index%2]
    passive,k = SIDES[1-index%2]
    for p,yaw,bank,nod,gaze in [(24,-29,-3,6,4),(36,-14,-2,7,7),(46,4,1,7,6),(58,19,3,6,2),(74,23,1,5,-4),(87,9,-1,6,-3)]:
        weight(stamp(p),yaw*k*.0013,.92 if p in (24,58) else .936,yaw*k,bank*k,nod,gaze*k)
    for p,key in zip((29,40,50,59),BREAKS[index]): arm(stamp(p),active,s,key)
    # The resting hand peels away before the centre crossing, then leads the next pose.
    for p,key in [(27,(.207,.332,1.202,.54,-43,17)),(39,(.374,.179,1.056,.68,-74,8)),
                  (48,(.379,.101,1.039,.63,-87,2)),(56,(.421,.061,1.179,.71,-102,4))]:
        arm(stamp(p),passive,k,key)
    arm(stamp(79),active,s,(.066,.342,1.206,.53,-34,21))
    arm(stamp(82),passive,k,(.422,.103,1.215,.79,-82,12))


def backstep():
    # World-space foot contacts; +Y is back. Keep the head over the guard.
    # frame, travel, height, yaw, lean, rear and lead foot (Y, ankle height, toe roll)
    for f,y,z,yaw,lean,rear,lead in [
        (1,0,.935,10,6,(.14,.089,0),(-.14,.089,0)),
        (9,.012,.857,14,12,(.14,.089,0),(-.14,.089,0)),
        (15,.117,.897,13,9,(.29,.161,9),(-.14,.092,2)),
        (20,.326,.993,8,5,(.544,.214,5),(.045,.178,29)),
        (29,.881,1.074,2,2,(1.148,.218,-8),(.707,.246,24)),
        (36,1.302,1.003,-3,4,(1.62,.175,-12),(1.18,.202,14)),
        (41,1.568,.928,-6,7,(1.823,.106,-6),(1.422,.148,10)),
        (46,1.722,.831,-8,14,(1.823,.089,0),(1.507,.115,11)),
        (51,1.756,.845,-4,12,(1.823,.089,0),(1.531,.089,0)),
        (63,1.714,.921,6,7,(1.823,.089,0),(1.531,.089,0)),
        (76,1.692,.937,10,5,(1.823,.089,0),(1.531,.089,0)),
        (94,1.692,.935,10,6,(1.823,.089,0),(1.531,.089,0))]:
        weight(f,0,z,yaw,0,lean,0)
        place('Hips',f,(0,y,z))
        for side,s in SIDES:
            plant(f,side,s,.146,*(rear if s<0 else lead),9)
            place('CTL_'+side+'Knee',f,(s*.26,y-.72,.49))
            # Draw the arms in on lift; open slightly on contact for balance.
            tuck = {9:.045,15:.038,20:.015,29:.075,36:.052,41:-.012,46:-.036,51:-.018}.get(f,0)
            x,d,h = (.322,.239,1.195) if s<0 else (.25,.366,1.31)
            arm(f,side,s,(x-tuck,d-tuck,h+z-.935,.61,-58,15))
            place('CTL_'+side+'Palm',f,(s*(x-tuck),y-d+tuck,h+z-.935))
            place('CTL_'+side+'Elbow',f,(s*.61,y+.31,z-.39))


def animate(name):
    action = bpy.data.actions.new(name)
    rig.animation_data.action = action
    action.use_fake_user = True
    for side,s in SIDES:
        for digit in ('Index','Middle','Ring','Little'):
            for j,curl in enumerate((53,74,43),1): rotate(side+'Hand'+digit+str(j),1,y=s*curl)
        rotate(side+'HandThumb1',1,z=s*27)
        if name!='DW_Walk': plant(1,side,s,.171,-s*.161,.089,0,13)
    if name=='DW_Idle': ready()
    elif name=='DW_Walk': stride()
    elif name=='Backstep': backstep()
    else: passage(SWINGS.index(name),LENGTH[name])
    action.use_frame_range = True
    action.frame_start,action.frame_end = 1,LENGTH[name]+1
    for curve in action.layers[0].strips[0].channelbags[0].fcurves:
        curve.auto_smoothing = 'CONT_ACCEL'
        for key in curve.keyframe_points:
            key.interpolation = 'BEZIER'
            key.handle_left_type = key.handle_right_type = 'AUTO_CLAMPED'
    action.asset_mark()
    select(name)


def select(name):
    rig.animation_data.action = bpy.data.actions[name]
    scene.frame_start,scene.frame_end = 1,LENGTH[name]+1
    scene.frame_set(1)


def review(only=None):
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'OBJECT'
    scene.display.shading.show_cavity = True
    scene.render.resolution_x,scene.render.resolution_y = 320,360
    scene.render.resolution_percentage = 100
    bpy.ops.object.camera_add()
    cam = scene.camera = bpy.context.object
    cam.data.type,cam.data.ortho_scale = 'ORTHO',2.52
    for name,duration in LENGTH.items():
        if only and name != only: continue
        select(name)
        for i,pos in enumerate([(0,-4,1),(-4,0,1),(0,4,1.46),(2.7,3,1.9)]):
            cam.location=pos
            cam.rotation_euler=(V((0,0,1))-cam.location).to_track_quat('-Z','Y').to_euler()
            for j,p in enumerate([9,21,31,44,50,68] if name=='Backstep' else [15,29,40,50,67,84]):
                scene.frame_set(1+round(duration*p/100))
                if name=='Backstep':
                    cam.location=V(pos)+V((0,rig.pose.bones['Hips'].head.y,0))
                if name.startswith('K_'):
                    cam.location=V(pos)+V((0,rig.pose.bones['Hips'].head.y,0))
                scene.render.filepath=str(HERE.parent/'Review'/f'K_{name}_{i*6+j:02}.png')
                bpy.ops.render.render(write_still=True)


def export(only=None):
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    for name in LENGTH:
        if only and name != only: continue
        select(name)
        bpy.ops.export_scene.fbx(filepath=str(OUTPUT/(name+'.fbx')),use_selection=True,
            object_types={'ARMATURE'},add_leaf_bones=False,use_armature_deform_only=True,
            bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_simplify_factor=0)


mode = sys.argv[-1]
if mode.startswith('combo-'):
    import runpy
    bank=runpy.run_path(str(HERE/'cadence.py'))
    dest=HERE/'CadenceMaster.blend'
    create=mode=='combo-build'
    if create and dest.exists(): raise FileExistsError('Protecting Fivefold master')
    bpy.ops.wm.open_mainfile(filepath=str(MASTER if create else dest))
    scene=bpy.context.scene
    rig=bpy.data.objects['Kestrel']
    OUTPUT=OUTPUT/'Fivefold'
    LENGTH=bank['lengths']()
    if create:
        for name,duration in LENGTH.items():
            if name in bpy.data.actions: raise ValueError(name)
            action=bpy.data.actions.new(name)
            rig.animation_data.action=action
            action.use_fake_user=True
            bank['pose'](globals(),name,duration)
            action.use_frame_range=True
            action.frame_start,action.frame_end=1,duration+1
            for curve in action.layers[0].strips[0].channelbags[0].fcurves:
                for key in curve.keyframe_points:
                    key.interpolation='BEZIER'
                    key.handle_left_type=key.handle_right_type='AUTO_CLAMPED'
            action.asset_mark()
        select('K_DW_R1')
        bpy.ops.wm.save_as_mainfile(filepath=str(dest))
    elif mode=='combo-export':
        OUTPUT.mkdir(exist_ok=True)
        export()
    elif mode=='combo-review':
        LENGTH={n:d for n,d in LENGTH.items() if '_R' in n}
        review()
    else: raise ValueError(mode)
elif mode=='build':
    if MASTER.exists(): raise FileExistsError('Protecting editable master: use export or a new version')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.render.fps=100
    rig=skeleton()
    mannequin()
    animate('DW_Idle')
    poles()
    for name in list(LENGTH)[1:]: animate(name)
    select('DW_Idle')
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(MASTER))
else:
    bpy.ops.wm.open_mainfile(filepath=str(MASTER))
    scene=bpy.context.scene
    rig=bpy.data.objects['Kestrel']
    if mode=='add-backstep':
        if bpy.data.actions.get('Backstep'): raise FileExistsError('Backstep already exists')
        animate('Backstep')
        bpy.ops.wm.save_as_mainfile(filepath=str(MASTER))
    elif mode=='backstep':
        export('Backstep')
        review('Backstep')
    else:
        {'review':review,'export':export}[mode]()