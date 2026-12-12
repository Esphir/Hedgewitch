# Changelog

## 1.1.0

- Explore music carries on from where it stopped when fight music ends. Turn off Resume Explore on the MusicManager to start it from the top instead.
- Music libraries have an optional Level Intro slot that plays once when a level starts or restarts, then hands over to the explore music without a gap. Setup makes an empty Music_LevelIntro event for it.

## 1.0.0

- First release as a package, taken out of Hedgewitch.
- Buses are set per project in the mix settings instead of a fixed list, and the Audio Studio's Mixer tab can add new ones.
- Project Settings > Audio Studio sets where each project keeps its audio.
- Library slots that must loop are marked with `[LoopingSlot]`.
- Library slots that may stay empty are marked with `[OptionalSlot]`.
