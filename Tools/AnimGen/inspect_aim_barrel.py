"""Logs where the rifle barrel (WeaponSocket +X) points in each aiming anim, relative to the character's facing."""
import unreal, math
D='/Game/Expcor/Characters/Player/MainCharacter/Animations/'
APE=unreal.AnimPoseExtensions
SOCK=unreal.Transform(unreal.Vector(0.061082,-0.143521,-0.005549),unreal.Rotator(pitch=1.27582,yaw=-97.01982,roll=95.24106),unreal.Vector(0.008,0.008,0.008))
for n in ('MainCharacter_IdleAiming','MainCharacter_AimingShootingIdel','MainCharacter_AimingWalking','MainCharacter_AimingShootingWalking','MainCharacter_IdleCrouchingAiming','MainCharacter_WalkCrouchingForward'):
    a=unreal.load_asset(D+n)
    c=unreal.AnimationLibrary.get_num_frames(a)
    ys=[];ps=[];loc=None
    for f in range(0,c,max(1,c//12)):
        pose=APE.get_anim_pose_at_frame(a,f,unreal.AnimPoseEvaluationOptions())
        t=APE.get_bone_pose(pose,'RightHand',unreal.AnimPoseSpaces.WORLD)
        q=t.rotation.multiply(SOCK.rotation) if hasattr(t.rotation,'multiply') else t.rotation*SOCK.rotation
        v=q.rotate_vector(unreal.Vector(1,0,0))
        fwd,right,up=v.y,-v.x,v.z
        ys.append(math.degrees(math.atan2(right,fwd))); ps.append(math.degrees(math.asin(max(-1,min(1,up)))))
        loc=t.translation
    unreal.log('[AIM] %s frames=%d yaw %.1f..%.1f pitch %.1f..%.1f hand(fwd %.0f right %.0f up %.0f)'%(n,c,min(ys),max(ys),min(ps),max(ps),loc.y,-loc.x,loc.z))
