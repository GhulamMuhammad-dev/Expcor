import unreal, math
AL=unreal.AnimationLibrary
CH={'leftupleg':'hips','rightupleg':'hips','leftleg':'leftupleg','rightleg':'rightupleg','leftfoot':'leftleg','rightfoot':'rightleg',
    'spine':'hips','spine1':'spine','spine2':'spine1','neck':'spine2','head':'neck','leftshoulder':'spine2','rightshoulder':'spine2',
    'leftarm':'leftshoulder','rightarm':'rightshoulder','leftforearm':'leftarm','rightforearm':'rightarm','lefthand':'leftforearm','righthand':'rightforearm'}
def cs(a,b,f,c):
    if b in c: return c[b]
    t=AL.get_bone_pose_for_frame(a,b,f,False)
    if b!='hips': t=t*cs(a,CH[b],f,c)
    c[b]=t; return t
P=unreal.load_asset('/Game/Expcor/Characters/Player/MainCharacter/Animations/StealthTakeDown/MainPlayer_StealthTakedown')
G=unreal.load_asset('/Game/Expcor/Characters/Enemies/Guard/Animation/StealthTakedown/Guard_StealthTakedown')
n=AL.get_num_frames(P)
prev=None
for f in range(n):
    cp={}; cg={}
    pl=cs(P,'leftfoot',f,cp).translation; pr=cs(P,'rightfoot',f,cp).translation
    ph=cs(P,'righthand',f,cp).translation; plh=cs(P,'lefthand',f,cp).translation
    gh=cs(G,'head',f,cg).translation; gn=cs(G,'neck',f,cg).translation
    gl=cs(G,'leftfoot',f,cg).translation; gr=cs(G,'rightfoot',f,cg).translation
    gp=cs(G,'hips',f,cg).translation
    gsp=cs(G,'spine2',f,cg).translation
    hr=AL.get_bone_pose_for_frame(G,'head',f,False).rotation; nr=AL.get_bone_pose_for_frame(G,'neck',f,False).rotation
    d=lambda a,b: math.sqrt((a.x-b.x)**2+(a.y-b.y)**2+(a.z-b.z)**2)
    hand=min(d(ph,gn),d(plh,gn))
    ang=0.0
    if prev:
        ang=hr.angular_distance(prev[0])+nr.angular_distance(prev[1])
    prev=(hr,nr)
    unreal.log('[EV] f%03d t%.2f pLF%.0f pRF%.0f hand-neck%.0f gHipZ%.0f gChestZ%.0f gHeadZ%.0f gLF%.0f gRF%.0f neckRot%.1f'%(f,f/30.0,pl.z,pr.z,hand,gp.z,gsp.z,gh.z,gl.z,gr.z,math.degrees(ang)))
