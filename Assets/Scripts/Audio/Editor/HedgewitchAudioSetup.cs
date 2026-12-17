// Sets up Audio Studio for Hedgewitch and adds the witch, weapon and enemy sound libraries, safe to rerun
using System;
using UnityEditor;
using UnityEngine.Audio;
using AudioStudio;
using AudioStudio.EditorTools;

namespace Hedgewitch.Audio.EditorTools
{
    public static class HedgewitchAudioSetup
    {
        // Library asset then each serialized field and the event it gets
        private static readonly (Type type, string asset, (string field, SoundEventSpec spec)[] slots)[] Libraries =
        {
            (typeof(PlayerSfx), "PlayerSfx", new[]
            {
                ("footsteps", new SoundEventSpec("Player_Footsteps", "Player", 1f, 3, 0.08f).Varied(1f, 0.15f)),
                ("dash", new SoundEventSpec("Player_Dash", "Player", 1f, 2, 0.1f).Varied(0.5f, 0f)),
                ("openInventory", new SoundEventSpec("Player_OpenInventory", "UI", 0f, 1, 0.1f)),
                ("hurt", new SoundEventSpec("Player_Hurt", "Player", 1f, 2, 0.1f).Varied(1f, 0f)),
                ("death", new SoundEventSpec("Player_Death", "Player", 1f, 1, 0.5f))
            }),
            (typeof(BroomSfxProfile), "BroomSfx", new[]
            {
                ("equip", new SoundEventSpec("Broom_Equip", "Weapons", 1f, 1, 0.05f)),
                ("attack", new SoundEventSpec("Broom_Attack", "Weapons", 1f, 3, 0.05f).Varied(1.5f, 0.1f)),
                ("hit", new SoundEventSpec("Broom_Hit", "Weapons", 1f, 4, 0.03f).Varied(1f, 0.1f)),
                ("dashRide", new SoundEventSpec("Broom_DashRide", "Weapons", 1f, 2, 0.1f).Varied(0.5f, 0f)),
                ("dashSweep", new SoundEventSpec("Broom_DashSweep", "Weapons", 1f, 2, 0.1f).Varied(0.5f, 0f))
            }),
            (typeof(GunSfxProfile), "GunSfx", new[]
            {
                ("equip", new SoundEventSpec("Gun_Equip", "Weapons", 1f, 1, 0.05f)),
                ("reload", new SoundEventSpec("Gun_Reload", "Weapons", 1f, 1, 0.1f)),
                ("shoot", new SoundEventSpec("Gun_Shoot", "Weapons", 1f, 2, 0.05f).Varied(0.5f, 0.05f)),
                ("empty", new SoundEventSpec("Gun_Empty", "Weapons", 1f, 1, 0.1f).Shifted(5f))
            }),
            (typeof(VacuumSfxProfile), "VacuumSfx", new[]
            {
                ("switchClick", new SoundEventSpec("Vacuum_SwitchClick", "Weapons", 1f, 2, 0.03f)),
                ("powerOn", new SoundEventSpec("Vacuum_PowerOn", "Weapons", 1f, 1, 0.05f)),
                ("runningLoop", new SoundEventSpec("Vacuum_RunningLoop", "Weapons", 1f, 1, 0f, true)),
                ("suckUpObject", new SoundEventSpec("Vacuum_SuckUpObject", "Weapons", 1f, 6, 0.03f).Varied(2f, 0.1f)),
                ("powerOff", new SoundEventSpec("Vacuum_PowerOff", "Weapons", 1f, 1, 0.05f))
            }),
            (typeof(EnemySfxProfile), "EnemySfx_Basic", new[]
            {
                ("footsteps", new SoundEventSpec("Enemy_Basic_Footsteps", "Enemies", 1f, 6, 0.05f).Varied(1f, 0.15f)),
                ("attack", new SoundEventSpec("Enemy_Basic_Attack", "Enemies", 1f, 4, 0.1f).Varied(1f, 0f)),
                ("hurt", new SoundEventSpec("Enemy_Basic_Hurt", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f)),
                ("death", new SoundEventSpec("Enemy_Basic_Death", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f))
            }),
            (typeof(EnemySfxProfile), "EnemySfx_Bruiser", new[]
            {
                ("footsteps", new SoundEventSpec("Enemy_Bruiser_Footsteps", "Enemies", 1f, 6, 0.05f).Varied(1f, 0.15f)),
                ("attack", new SoundEventSpec("Enemy_Bruiser_Attack", "Enemies", 1f, 4, 0.1f).Varied(1f, 0f)),
                ("hurt", new SoundEventSpec("Enemy_Bruiser_Hurt", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f)),
                ("death", new SoundEventSpec("Enemy_Bruiser_Death", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f)),
                ("impact", new SoundEventSpec("Enemy_Bruiser_Slam", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f))
            }),
            (typeof(EnemySfxProfile), "EnemySfx_Wolfman", new[]
            {
                ("footsteps", new SoundEventSpec("Enemy_Wolfman_Footsteps", "Enemies", 1f, 6, 0.05f).Varied(1f, 0.15f)),
                ("windUp", new SoundEventSpec("Enemy_Wolfman_WindUp", "Enemies", 1f, 3, 0.15f).Varied(1f, 0f)),
                ("attack", new SoundEventSpec("Enemy_Wolfman_Attack", "Enemies", 1f, 4, 0.1f).Varied(1f, 0f)),
                ("hurt", new SoundEventSpec("Enemy_Wolfman_Hurt", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f)),
                ("death", new SoundEventSpec("Enemy_Wolfman_Death", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f))
            }),
            (typeof(EnemySfxProfile), "EnemySfx_Clerk", new[]
            {
                ("footsteps", new SoundEventSpec("Enemy_Clerk_Footsteps", "Enemies", 1f, 4, 0.05f).Varied(1f, 0.15f)),
                ("windUp", new SoundEventSpec("Enemy_Clerk_WindUp", "Enemies", 1f, 3, 0.2f).Varied(1f, 0f)),
                ("attack", new SoundEventSpec("Enemy_Clerk_Attack", "Enemies", 1f, 4, 0.1f).Varied(1f, 0f)),
                ("hurt", new SoundEventSpec("Enemy_Clerk_Hurt", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f)),
                ("death", new SoundEventSpec("Enemy_Clerk_Death", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f)),
                ("impact", new SoundEventSpec("Enemy_Clerk_AcidSplat", "Enemies", 1f, 4, 0.05f).Varied(1f, 0f))
            })
        };

        public static void SetUpAll()
        {
            AudioStudioSetup.SetUpAll();
            AudioMixer mixer = AudioStudioSetup.EnsureMixer();
            foreach ((Type type, string asset, (string field, SoundEventSpec spec)[] slots) in Libraries)
            {
                AudioStudioSetup.EnsureLibrary(type, asset, slots, mixer);
            }

            // The low health warning is listed with the witch's other sounds so the engineer finds it
            PlayerSfx player = AudioStudioSetup.LoadLibrary<PlayerSfx>("PlayerSfx");
            SoundEvent heartbeat = AssetDatabase.LoadAssetAtPath<SoundEvent>(AudioEffectsSetup.HeartbeatPath);
            if (player != null && heartbeat != null && !player.HasSlot("LowHealthWarning"))
            {
                player.AddExtraSound("LowHealthWarning", heartbeat);
                EditorUtility.SetDirty(player);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
