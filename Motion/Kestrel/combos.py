"""Fivefold. Pose offsets in metres; all actions share the gameplay link at 64% → 15%."""


def lengths():
    return {f'K_{style}_{hand}{i}':frames for style,beats in
            [('DW',(78,82,88,95,106)),('OH',(84,89,94,102,114))]
            for hand in 'RL' for i,frames in enumerate(beats,1)}


# Wrist path: compact sweep, rising return, high diagonal, low wrap, high finish.
# Keyed independently so the shield-side arm can remain in front on one-hand actions.
PATHS = {
    'DW': [((.49,.14,1.28),(.48,.31,1.24),(.15,.49,1.18)),
           ((.45,.11,1.02),(.43,.33,1.12),(.13,.49,1.37)),
           ((.43,.08,1.57),(.49,.28,1.49),(.12,.47,1.23)),
           ((.52,.07,1.13),(.55,.26,1.18),(.19,.5,1.29)),
           ((.31,.05,1.73),(.36,.32,1.62),(.1,.51,1.17))],
    'OH': [((.46,.12,1.42),(.47,.32,1.35),(.12,.48,1.21)),
           ((-.14,.36,1.11),(.04,.49,1.22),(.45,.33,1.41)),
           ((.48,.025,1.55),(.49,.29,1.43),(.127,.513,1.16)),
           ((-.15,.36,1.35),(.07,.527,1.43),(.5,.318,1.23)),
           ((.242,.053,1.769),(.275,.345,1.63),(.147,.519,1.102))]}


def pose(api,name,duration):
    side,sign=api['SIDES'][int(name[-2]=='L')]
    other,opp=api['SIDES'][int(sign<0)]
    style=name.split('_')[1]
    dual=style=='DW'
    i=int(name[-1])-1
    reverse=not dual and i in (1,3)
    direction=opp*(-1 if reverse else 1)
    reach=(.48,.57,.68,.81,1.03)[i]*(.94 if dual else 1)
    power=(18,21,25,28,32)[i]
    wind,arc,cut=PATHS[style][i]
    for hand,s in api['SIDES']:
        for digit in ('Index','Middle','Ring','Little'):
            for j,curl in enumerate((53,74,43),1): api['rotate'](hand+'Hand'+digit+str(j),1,y=s*curl)
        api['rotate'](hand+'HandThumb1',1,z=s*27)

    def palm(f,hand,s,p,roll,bend,travel):
        x,d,h=p
        api['arm'](f,hand,s,(x,d,h,.69,roll,bend))
        api['place']('CTL_'+hand+'Palm',f,(s*x,-travel-d,h))
        api['place']('CTL_'+hand+'Elbow',f,(s*(.59+max(0,x)*.44),.37-travel,.61))

    # Both feet regain the same stance before the link. The passing foot
    # catches up under the recovery, not at the moment of the next input.
    for pct,travel,lead,trail,lift,catch,z,yaw,lean in [
            (0,0,0,0,0,0,.942,0,5),(15,0,0,0,0,0,.922,-16,6),
            (26,.025,.04,0,.033,0,.905-.007*i,-power,5),
            (35,.162,.37,0,.104,.024,.941,-power*.74,5),
            (43,.443,.76,.21,.078,.084,.942,1,7),
            (51,.76,1,.55,0,.087,.893-.006*i,power*.73,9+i),
            (57,.931,1,.867,0,.052,.89,power,9),
            (64,1,1,1,0,0,.922,16,6),(73,1,1,1,0,0,.929,17,6),
            (87,1,1,1,0,0,.945,6,5),(100,1,1,1,0,0,.942,0,5)]:
        f=1+round(duration*pct/100)
        d=travel*reach
        shift=direction*yaw*.0014
        api['weight'](f,shift,z,direction*yaw,-direction*yaw*.11,lean,0)
        api['place']('Hips',f,(shift,-d,z))
        for hand,s in api['SIDES']:
            front=s==-direction
            sole=(lead if front else trail)*reach
            height=lift if front else catch
            api['plant'](f,hand,s,.151,-sole,.089+height,(-75 if front else 185)*height,8)
            api['place']('CTL_'+hand+'Knee',f,(s*.25,-d-.72,.46))
        # Endpoints are shared by opposing hands (dual) or the return stroke
        # of the same hand (one hand). The last beat comes back to ready.
        loaded=(.421,.171,1.284)
        across=(-.045,.405,1.164)
        close=(.32,.238,1.08)
        shield=(.283,.351,1.251)
        start=across if reverse else loaded
        end=loaded if reverse else across
        if i==4 and not dual: end=loaded
        wrist={0:close,15:start,26:wind,35:arc,43:tuple((a+b)*.5 for a,b in zip(arc,cut)),51:cut,
               57:tuple((a+b)*.5 for a,b in zip(cut,end)),64:end,73:end,87:(.194,.343,1.112),100:close}[pct]
        curls={0:-53,15:-24 if reverse else -88,26:-17 if reverse else -111,
               35:-44 if reverse else -114,43:-71 if reverse else -82,51:-98 if reverse else -46,
               57:-96 if reverse else -21,64:-88 if end==loaded else -24,73:-81 if end==loaded else -23,87:-38,100:-53}
        palm(f,side,sign,wrist,curls[pct],24 if 35<=pct<=57 else 13,d)
        if dual:
            counter={0:close,15:across,26:(.154,.353,1.183),35:(.29,.274,1.106),43:(.397,.118,1.034),
                     51:(.44,.071,1.057),57:(.471,.083,1.181),64:loaded,73:loaded,87:(.39,.192,1.167),100:close}[pct]
            palm(f,other,opp,counter,{15:-24,26:-38,35:-54,43:-75,51:-99,57:-103,64:-88,73:-88}.get(pct,-53),13,d)
        else:
            retract={26:.045,35:.08,43:.124,51:.162,57:.107}.get(pct,0)
            palm(f,other,opp,(shield[0]+retract,shield[1]-retract,shield[2]-retract*.6),-56,12,d)