// Sounds for one enemy type and assigned on that enemy so new types only need a new asset
using UnityEngine;
using AudioStudio;

namespace Hedgewitch.Audio
{
    [CreateAssetMenu(menuName = "Hedgewitch/Audio/Enemy Sfx Profile", fileName = "EnemySfx_NewEnemy", order = 24)]
    public class EnemySfxProfile : SfxLibrary
    {
        [SerializeField] private SoundEvent footsteps;

        [Tooltip("Played as the attack is telegraphed. Leave empty to play Attack then instead.")]
        [OptionalSlot] [SerializeField] private SoundEvent windUp;

        [SerializeField] private SoundEvent attack;
        [SerializeField] private SoundEvent hurt;

        [Tooltip("Also played when the enemy is swallowed by the vacuum.")]
        [SerializeField] private SoundEvent death;

        [Tooltip("Played where the enemy's attack hits the ground, such as the Clerk's acid glob landing or the Bruiser's slam. Leave empty for enemies without one.")]
        [OptionalSlot] [SerializeField] private SoundEvent impact;

        public SoundEvent Footsteps => footsteps;
        public SoundEvent WindUp => windUp;
        public SoundEvent Attack => attack;
        public SoundEvent Hurt => hurt;
        public SoundEvent Death => death;
        public SoundEvent Impact => impact;
    }
}
