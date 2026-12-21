// Music tracks the MusicManager crossfades between
using UnityEngine;

namespace AudioStudio
{
    [CreateAssetMenu(menuName = "Audio Studio/Music Library", fileName = "MusicLibrary", order = 25)]
    public class MusicLibrary : SfxLibrary
    {
        [LoopingSlot] [SerializeField] private SoundEvent titleTrack;

        [Tooltip("Plays somewhere safe such as the cottage the run starts in.")]
        [LoopingSlot] [SerializeField] private SoundEvent homeTrack;

        [Tooltip("Plays once when a level starts or restarts, then hands straight over to the explore music. Must not loop. Leave empty for no intro.")]
        [OptionalSlot] [SerializeField] private SoundEvent levelIntro;

        [Tooltip("Plays in a level while no enemy is close.")]
        [LoopingSlot] [SerializeField] private SoundEvent levelExplore;

        [Tooltip("Plays in a level while an enemy is within fight range.")]
        [LoopingSlot] [SerializeField] private SoundEvent levelFight;

        public SoundEvent TitleTrack => titleTrack;
        public SoundEvent HomeTrack => homeTrack;
        public SoundEvent LevelExplore => levelExplore;
        public SoundEvent LevelFight => levelFight;
        public SoundEvent LevelIntro => levelIntro;

#if UNITY_EDITOR
        public void EditorSetTracks(SoundEvent title, SoundEvent explore, SoundEvent fight)
        {
            titleTrack = title;
            levelExplore = explore;
            levelFight = fight;
        }

        public void EditorSetIntro(SoundEvent intro)
        {
            levelIntro = intro;
        }
#endif
    }
}
