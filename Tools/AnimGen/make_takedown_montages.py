"""Creates the stealth-takedown montages (DefaultSlot) for player + guard.
Run headless:
UnrealEditor-Cmd.exe Expcor.uproject -run=pythonscript -script=<proj>/Tools/AnimGen/make_takedown_montages.py -unattended -nosplash -nullrhi -nop4
"""
import unreal
at=unreal.AssetToolsHelpers.get_asset_tools()
EAL=unreal.EditorAssetLibrary
JOBS=[
 ('/Game/Expcor/Characters/Player/MainCharacter/Animations/StealthTakeDown/MainPlayer_StealthTakedown',
  '/Game/Expcor/Characters/Player/MainCharacter/Animations/StealthTakeDown','AM_MainPlayer_StealthTakedown',0.2,0.3,False),
 ('/Game/Expcor/Characters/Enemies/Guard/Animation/StealthTakedown/Guard_StealthTakedown',
  '/Game/Expcor/Characters/Enemies/Guard/Animation/StealthTakedown','AM_Guard_StealthTakedown',0.2,0.3,False),
]
for seq_path,folder,name,bin_,bout,autoblend in JOBS:
    seq=unreal.load_asset(seq_path)
    full=folder+'/'+name
    if EAL.does_asset_exist(full):
        m=unreal.load_asset(full)
    else:
        f=unreal.AnimMontageFactory()
        f.set_editor_property('source_animation',seq)
        f.set_editor_property('target_skeleton',seq.get_editor_property('skeleton'))
        m=at.create_asset(name,folder,unreal.AnimMontage,f)
    bi=m.get_editor_property('blend_in'); bi.set_editor_property('blend_time',bin_); m.set_editor_property('blend_in',bi)
    bo=m.get_editor_property('blend_out'); bo.set_editor_property('blend_time',bout); m.set_editor_property('blend_out',bo)
    m.set_editor_property('enable_auto_blend_out',autoblend)
    EAL.save_loaded_asset(m)
    unreal.log('[TDM] %s len=%.3f autoblend=%s slot=%s'%(full,m.get_play_length(),autoblend,[str(t.get_editor_property('slot_name')) for t in m.get_editor_property('slot_anim_tracks')]))
