import unreal
AL=unreal.AnimationLibrary
for path in ('/Game/Expcor/Characters/Player/MainCharacter/Animations/MainCharacter_SimpleIdel','/Game/Expcor/Characters/Enemies/Guard/Animation/Guard_Rifle_Idel'):
    a=unreal.load_asset(path)
    t=AL.get_bone_pose_for_frame(a,'hips',0,False)
    l=t.translation; r=t.rotation.rotator()
    unreal.log('[TD] %s hips loc=(%.1f,%.1f,%.1f) rot=(p%.1f y%.1f r%.1f)'%(path.split('/')[-1],l.x,l.y,l.z,r.pitch,r.yaw,r.roll))
    # forward axis of hips in mesh space
    q=t.rotation
    for nm,v in (('X',unreal.Vector(1,0,0)),('Y',unreal.Vector(0,1,0)),('Z',unreal.Vector(0,0,1))):
        w=q.rotate_vector(v); unreal.log('[TD]   hips %s -> (%.2f,%.2f,%.2f)'%(nm,w.x,w.y,w.z))
for path,f in (('/Game/Expcor/Characters/Player/MainCharacter/Animations/StealthTakeDown/MainPlayer_StealthTakedown',0),('/Game/Expcor/Characters/Enemies/Guard/Animation/StealthTakedown/Guard_StealthTakedown',0)):
    a=unreal.load_asset(path); t=AL.get_bone_pose_for_frame(a,'hips',f,False); q=t.rotation
    for nm,v in (('X',unreal.Vector(1,0,0)),('Y',unreal.Vector(0,1,0)),('Z',unreal.Vector(0,0,1))):
        w=q.rotate_vector(v); unreal.log('[TD] %s f%d hips %s -> (%.2f,%.2f,%.2f)'%(path.split('/')[-1],f,nm,w.x,w.y,w.z))
