// Music tracks the MusicManager crossfades between
using UnityEngine;

namespace AudioStudio
{
    [CreateAssetMenu(menuName = "Audio Studio/Music Library", fileName = "MusicLibrary", order = 25)]
    public class MusicLibrary : SfxLibrary
    {
        [LoopingSlot] [SerializeField] private SoundEvent titleTrack;

        [Tooltip("Plays in a level while no enemy is close.")]
        [LoopingSlot] [SerializeField] private SoundEvent levelExplore;

        [Tooltip("Plays in a level while an enemy is within fight range.")]
        [LoopingSlot] [SerializeField] private SoundEvent levelFight;

        public SoundEvent TitleTrack => titleTrack;
        public SoundEvent LevelExplore => levelExplore;
        public SoundEvent LevelFight => levelFight;

#if UNITY_EDITOR
        public void EditorSetTracks(SoundEvent title, SoundEvent explore, SoundEvent fight)
        {
            titleTrack = title;
            levelExplore = explore;
            levelFight = fight;
        }
#endif
    }
}
