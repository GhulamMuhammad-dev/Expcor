import unreal, math
AL=unreal.AnimationLibrary
CH={'leftupleg':'hips','rightupleg':'hips','leftleg':'leftupleg','rightleg':'rightupleg','leftfoot':'leftleg','rightfoot':'rightleg',
    'spine':'hips','spine1':'spine','spine2':'spine1','neck':'spine2','head':'neck','leftshoulder':'spine2','rightshoulder':'spine2','leftarm':'leftshoulder','rightarm':'rightshoulder'}
def cs(a,b,f,cache):
    if b in cache: return cache[b]
    t=AL.get_bone_pose_for_frame(a,b,f,False)
    if b!='hips': t=t*cs(a,CH[b],f,cache)
    cache[b]=t; return t
def rep(path,f):
    a=unreal.load_asset(path); c={}
    L=cs(a,'leftarm',f,c).translation; R=cs(a,'rightarm',f,c).translation
    LF=cs(a,'leftupleg',f,c).translation; RF=cs(a,'rightupleg',f,c).translation
    H=cs(a,'head',f,c).translation; P=cs(a,'hips',f,c).translation
    def face(l,r):
        dx,dy=r.x-l.x,r.y-l.y
        # forward = up x (right-left)?  character right = R-L; forward = rotate right by +90 (Z up, left-handed UE): forward=(−dy?,..)
        return math.degrees(math.atan2(dy,dx))
    unreal.log('[TD] %s f%d hips=(%.0f,%.0f,%.0f) head=(%.0f,%.0f,%.0f) L->R shoulders ang=%.0f  L->R hips ang=%.0f'%(path.split('/')[-1],f,P.x,P.y,P.z,H.x,H.y,H.z,face(L,R),face(LF,RF)))
for p in ('/Game/Expcor/Characters/Player/MainCharacter/Animations/MainCharacter_SimpleIdel',):
    rep(p,0)
for f in (0,60,120,180,226):
    rep('/Game/Expcor/Characters/Player/MainCharacter/Animations/StealthTakeDown/MainPlayer_StealthTakedown',f)
    rep('/Game/Expcor/Characters/Enemies/Guard/Animation/StealthTakedown/Guard_StealthTakedown',f)
rep('/Game/Expcor/Characters/Enemies/Guard/Animation/Guard_Rifle_Idel',0)
