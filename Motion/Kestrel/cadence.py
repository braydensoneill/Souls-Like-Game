"""Cadence: second full-body pass. Positions in metres, angles in degrees."""
from pathlib import Path
import runpy

# Only the clip IDs and durations carry over from the previous action bank.
lengths = runpy.run_path(str(Path(__file__).with_name('combos.py')))['lengths']

# Wrist landmarks: outward, forward, height, roll, hand break, elbow spread.
# Each outgoing pose is also the following action's entry. Dual entries are
# expressed relative to the next active hand. OH entries keep the shield side.
DUAL = [
    ((.448,.052,1.364,-103,13,.75),(.103,.397,1.123,-27,18,.57)),
    ((.432,.064,.992,-102,10,.64),(-.119,.415,1.036,-6,23,.50)),
    ((.405,.088,1.494,-93,10,.79),(-.102,.429,1.414,-24,14,.58)),
    ((.509,.027,1.174,-108,5,.83),(-.134,.371,.972,2,24,.48)),
    ((.364,.151,1.573,-91,12,.72),(-.108,.441,1.293,-19,20,.54))]
SINGLE = [
    ((.405,.116,1.354,-102,14,.69),(.256,.395,1.243,-54,11,.54)),
    ((-.149,.431,1.021,-6,22,.46),(.414,.106,1.167,-70,11,.68)),
    ((.508,.008,1.387,-113,11,.87),(.195,.419,1.306,-49,13,.55)),
    ((-.188,.361,1.181,-3,18,.43),(.438,.087,1.112,-78,5,.73)),
    ((.411,.056,1.566,-107,7,.82),(.186,.369,1.367,-52,16,.56))]

# Load, leading elbow, crossing, overshoot. Opposite arcs are authored
# separately, not produced by reversing the previous action's time.
ARCS = {
    'DW': [
        ((.474,-.048,1.477,-119,4,.91),(.592,.217,1.391,-129,14,.95),(.24,.544,1.242,-74,38,.68),(-.111,.464,1.024,-12,31,.52)),
        ((.401,-.026,.941,-113,4,.72),(.531,.208,.998,-121,21,.78),(.276,.506,1.143,-80,37,.65),(-.093,.468,1.473,-22,24,.59)),
        ((.361,.005,1.648,-121,3,.84),(.504,.256,1.589,-122,18,.91),(.211,.565,1.277,-65,34,.69),(-.111,.395,.958,-3,26,.54)),
        ((.562,-.069,1.114,-137,3,.96),(.639,.134,1.157,-128,10,.94),(.302,.549,1.213,-84,38,.78),(-.159,.43,1.339,-19,28,.47)),
        ((.273,.065,1.701,-118,4,.75),(.29,.336,1.652,-102,18,.68),(.127,.554,1.243,-48,36,.51),(-.052,.371,.879,3,18,.41))],
    'OH': [
        ((.446,-.089,1.446,-118,3,.85),(.566,.247,1.454,-125,19,.88),(.159,.569,1.219,-68,39,.66),(-.173,.428,1.006,-3,27,.49)),
        ((-.188,.35,.994,8,11,.39),(-.122,.425,1.104,-11,23,.47),(.219,.406,1.332,-74,37,.67),(.538,.059,1.426,-117,12,.94)),
        ((.463,-.087,1.574,-125,5,.85),(.545,.23,1.482,-137,16,.85),(.191,.581,1.268,-72,37,.72),(-.219,.395,1.121,11,20,.47)),
        ((-.198,.313,1.294,6,10,.44),(-.113,.457,1.383,-21,23,.49),(.243,.326,1.388,-77,36,.75),(.495,.102,1.432,-118,14,.85)),
        ((.235,.091,1.692,-117,0,.69),(.226,.341,1.643,-99,20,.74),(.119,.56,1.282,-48,37,.67),(.029,.386,.901,-14,31,.52))]}

# Per-beat rhythm: travel, low point, footfall, crossing, rotation peak, depth.
RHYTHM = [(.441,24,39,45,42,.891),(.495,26,41,46,46,.872),
          (.555,29,42,47,51,.858),(.614,25,39,44,55,.85),(.679,32,44,49,48,.816)]


def pose(api,name,duration):
    style=name.split('_')[1]
    dual=style=='DW'
    i=int(name[-1])-1
    j=(i+1)%5
    active,sign=api['SIDES'][int(name[-2]=='L')]
    other,mirror=api['SIDES'][int(sign<0)]
    turns=mirror if dual or i%2==0 else sign
    # Last single-hand beat retracts to the same shoulder for a new opener.
    outgoing=-turns if i==4 and not dual else turns
    # Keep the fifth OH beat over the same planted foot; don't reverse the
    # whole torso between impact and the loop boundary.
    finish=not dual and i==4
    follow=outgoing if finish else turns
    entry=(DUAL if dual else SINGLE)[i]
    exit_pose=DUAL[j][::-1] if dual else SINGLE[j]
    dist,load,land,cross,power,low=RHYTHM[i]
    if not dual: dist*=1.045
    width=.175 if dual else .158
    stance=.111
    def frame(p): return 1+round(duration*p/100)
    put,rot=api['place'],api['rotate']
    for hand,s in api['SIDES']:
        for digit in ('Index','Middle','Ring','Little'):
            for joint,curl in enumerate((55,68,48),1):rot(hand+'Hand'+digit+str(joint),1,y=s*curl)
        rot(hand+'HandThumb1',1,z=s*27)

    # Root advances early enough to carry the front foot. Its travel eases
    # out before the trailing foot closes. Sample the same root for all IK keys.
    travel=[(0,0),(15,0),(load,.032),(land,.54),(cross,.71),(55,.918),(64,1),(100,1)]
    def depth(p):
        for (a,x),(b,y) in zip(travel,travel[1:]):
            if p<=b: return dist*(x+(y-x)*(p-a)/(b-a))
        return dist
    for p,x,z in [(0,0,.939),(15,.047*turns,.891),(load,.081*turns,low),
                  (land,.006,.887-.009*i),(cross,-.048*turns,.86),(55,-.075*turns,low+.012),
                  (64,-.047*outgoing,.891),(73,-.039*outgoing,.898),(87,0,.934),(100,0,.939)]:
        put('Hips',frame(p),(x,-depth(p),z))
    # Pelvis initiates; ribs, shoulder line and gaze arrive on different frames.
    for p,yaw,bank in [(0,0,0),(15,-15*turns,-2*turns),(load-3,-21*turns,-5*turns),
                       (land-3,5*turns,1*turns),(cross,(7 if finish else 19)*turns,5*turns),
                       (55,(4 if finish else 22)*follow,3*follow),(64,15*outgoing,2*outgoing),(82,8*outgoing,1*outgoing),(100,0,0)]:
        rot('Hips',frame(p),0,bank,yaw)
    for p,twist,lean,tilt in [(0,0,6,0),(15,-17*turns,8,1*turns),(load+2,-(power-18)*turns,10,-4*turns),
                              (land,-13*turns,6,-5*turns),(cross+1,14*turns,9,3*turns),
                              (56,(3 if finish else power-16)*turns,12+i,6*turns),(64,17*outgoing,8,-outgoing),
                              (74,16*outgoing,8,-outgoing),(89,3*outgoing,6,0),(100,0,6,0)]:
        for bone,fraction in [('Spine',.22),('Chest',.46),('UpperChest',.32)]:
            rot(bone,frame(p),lean*fraction,tilt*fraction,twist*fraction)
    for p,look,nod in [(0,0,-4),(15,31*turns,-6),(load,37*turns,-7),(land,11*turns,-5),
                       (cross+2,(-17 if finish else -29)*turns,-7),(55,0 if finish else -41*turns,-10),(64,-31*outgoing,-6),
                       (77,-24*outgoing,-6),(93,0,-4),(100,0,-4)]:
        rot('Neck',frame(p),nod*.48,0,look*.54)
        rot('Head',frame(p),nod*.52,0,look*.46)

    for hand,s in api['SIDES']:
        front=s==-turns
        start=stance*s*turns
        end=dist-stance*s*outgoing
        if front:
            contacts=[(0,start,0,0),(15,start,0,0),(load-4,start,0,0),
                      (load+2,start+.12*(end-start),.058,14),
                      (land-5,start+.73*(end-start),.082,-3),(land,end,.014,-6),
                      (land+3,end,0,0),(64,end,0,0),(100,end,0,0)]
        else:
            contacts=[(0,start,0,0),(15,start,0,0),(land+3,start,0,0),
                      (cross+2,start+.025,.042,17),(54,start+.56*(end-start),.094,22),
                      (61,end,.015,5),(64,end,0,0),(100,end,0,0)]
        for p,d,lift,roll in contacts:
            api['plant'](frame(p),hand,s,width,-d,.089+lift,roll,12)
            put('CTL_'+hand+'Knee',frame(p),(s*.286,-depth(p)-.69,.47))

    def wrist(hand,s,p,key):
        x,d,h,roll,bend,fan=key
        f=frame(p)
        put('CTL_'+hand+'Palm',f,(s*x,-depth(p)-d,h))
        put('CTL_'+hand+'Elbow',f,(s*fan,.28-depth(p),.68 if h>1.24 else .49))
        rot(hand+'Shoulder',f,0,-s*17*(h-1.15),-s*(d*27-3))
        rot(hand+'Hand',f,roll,s*4,s*bend)
    home=(.314,.263,1.086,-54,11,.6)
    guard=(.258,.352,1.24,-56,13,.58)
    for p,pose_pair in [(0,(home,home if dual else guard)),(15,entry),(64,exit_pose),
                        (100,(home,home if dual else guard))]:
        wrist(active,sign,p,pose_pair[0]);wrist(other,mirror,p,pose_pair[1])
    for p,key in zip((load+2,land-1,cross+1,56),ARCS[style][i]):
        if finish and p==56: key=(.216,.373,.974,-39,24,.59)
        wrist(active,sign,p,key)
    wrist(active,sign,76,(.061,.337,1.123,-32,17,.53) if outgoing==mirror else (.415,.212,1.282,-78,19,.75))
    counter = ([(load,(.237,.329,1.286,-44,14,.51)),(land,(.368,.226,1.093,-68,7,.67)),
                (cross+3,(.436,-.018,1.029,-94,5,.83)),(56,(.473,-.047,1.17,-109,6,.86)),
                (79,(.392,.143,1.193,-76,13,.68))] if dual else
               [(load,(.225,.306 if i%2 else .388,1.316,-52,12,.51)),(land,(.343,.268,1.238,-67,15,.61)),
                (cross+3,(.475,.038,1.127,-87,14,.84)),(57,(.432,.113,1.149,-76,13,.72)),(81,guard)])
    for p,key in counter:wrist(other,mirror,p,key)