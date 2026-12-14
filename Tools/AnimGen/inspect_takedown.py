import unreal
P='/Game/Expcor/Characters/Player/MainCharacter/Animations/StealthTakeDown/MainPlayer_StealthTakedown'
G='/Game/Expcor/Characters/Enemies/Guard/Animation/StealthTakedown/Guard_StealthTakedown'
AL=unreal.AnimationLibrary
for path in (P,G):
    a=unreal.load_asset(path)
    names=AL.get_animation_track_names(a)
    unreal.log('[TD] %s tracks=%d first=%s'%(path,len(names),[str(n) for n in names[:4]]))
    n=AL.get_num_frames(a)
    for f in (0,30,60,90,120,150,180,200,226):
        if f>=n: continue
        for b in ('hips','head','leftfoot'):
            if b in [str(x) for x in names]:
                t=AL.get_bone_pose_for_frame(a,b,f,False) if b=='hips' else None
                if t is None: continue
                l=t.translation; r=t.rotation.rotator()
                unreal.log('[TD] %s f%d %s loc=(%.1f,%.1f,%.1f) rot=(p%.1f y%.1f r%.1f)'%(path.split('/')[-1],f,b,l.x,l.y,l.z,r.pitch,r.yaw,r.roll))
for path in (P,G):
    a=unreal.load_asset(path)
    sk=a.get_editor_property('skeleton')
    unreal.log('[TD] %s skel=%s'%(path.split('/')[-1],sk.get_path_name()))
