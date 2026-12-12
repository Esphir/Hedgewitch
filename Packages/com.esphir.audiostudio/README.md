# Audio Studio

A sound system for Unity games and one window to tune all of it while the game plays.

- **Sound events**: each sound is an asset with its clips, volume, pitch, random variation, 3D range, voice limits and mixer bus. Game code asks for an event and never touches a clip.
- **Libraries**: group sounds by area (player, weapons, UI) and find them by name.
- **Mixer**: each project defines its own buses. Each bus has a level in the mix, the player's volume slider, and Mute and Solo for listening.
- **Music**: title, explore and fight tracks with crossfades. Fight music starts when a registered threat comes near, and the explore music carries on from where it stopped when the fight ends. An optional level intro plays once when a level starts and leads straight into the explore music.
- **Low health**: the world muffles and a warning loop such as a heartbeat rises as health falls.
- **Room reverb**: Reverb Areas give caves and rooms their echo, blending in at the edges.
- **Nature ambience**: Ambience Emitters on foliage, water or any object play loops and occasional sounds near the player, with voice limits.
- **Audio Studio window**: sounds, mixer, music, low health, reverb, ambience and a live activity log in one place. Changes made while playing can be kept or undone.
- **Wwise ready**: everything plays through `IAudioBackend`, so a Wwise backend can replace the Unity one without touching game code.

Requires Unity 6000.5 or later.

## Install

Pick one:

- **From git**: Window > Package Manager > + > Add package from git URL, then paste
  `https://github.com/Esphir/Hedgewitch.git?path=/Packages/com.esphir.audiostudio`
  You need access to that repository.
- **From disk**: Window > Package Manager > + > Add package from disk, and pick this folder's `package.json`.
- **Copy**: copy this folder into the new project's `Packages` folder.

## Set up a project

1. Optional: open Project Settings > Audio Studio to change where audio assets live. The defaults are Assets/Settings/Audio for settings, Assets/Audio for clips, and Assets/Prefabs/Audio/AudioSystem.prefab for the system prefab.
2. Run **Tools > Audio Studio > Set Up Audio Studio**. It makes a mixer with Master, Music, SFX, UI, Voice and Ambience buses, plus the mix settings, a music library, the AudioSystem prefab, low health settings, five reverb rooms and starter ambience sounds. It is safe to run again and never overwrites anything already set.
3. Put the **AudioSystem** prefab in your first scene. It survives scene loads.
4. Open **Tools > Audio Studio > Audio Studio** to add buses, sounds and clips.

## Play sounds from code

```csharp
using AudioStudio;

public class Door : MonoBehaviour
{
    [SerializeField] private SoundEvent open;

    public void Open()
    {
        AudioManager.Play(open, transform.position);
    }
}
```

- `AudioManager.Play(sound)` plays a sound flat in 2D. `AudioManager.Play(sound, position)` plays it in the world.
- `AudioManager.PlayLoop(sound, followTransform)` returns an `AudioHandle`. Stop it with `handle.Stop(fadeSeconds)`.
- `handle.SetVolumeScale` and `handle.SetPitchScale` change a sound while it plays.
- `MusicManager.SetState(MusicState.Title)` or `MusicState.Level` picks the music. `MusicThreats.Register(enemyTransform)` makes an enemy count towards fight music. Setting the state to Level again, such as on a level restart, plays the intro again.
- `AudioVolume.Set("Music", 0.5f)` sets a player's volume for a bus from a settings menu. `AudioVolume.Save()` writes it to disk.
- `new LowHealthMix(this).Update(settings, healthFraction, alive, Time.unscaledDeltaTime)` drives the low health effect from any health system.
- `AudioFocus.Set(playerTransform)` puts the listener on the player.

With no code at all, a **Sound Emitter** component plays a sound on start, enable, trigger or collision, or from a UI button.

## Your own libraries

Make a class that extends `SfxLibrary` with `SoundEvent` fields. Each field becomes a named slot that `library.Find("SlotName")` returns. Mark slots that must loop with `[LoopingSlot]` so the validator checks them, and slots that may stay empty with `[OptionalSlot]` so it does not list them as missing. A plain **Sound Library** asset (Assets > Create > Audio Studio > Sound Library) needs no code at all.

## Swapping in Wwise

Write a class that implements `IAudioBackend`, plus `IAudioEffectsBackend` for muffle and reverb if you want those, and call `AudioManager.SetBackend(yourBackend)` at start-up. Sound events keep their Event Name, which is what Wwise would post.
