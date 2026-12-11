using System;
using UnityEngine;

public static class MusicEvents
{
    public enum MusicType
    {
        Minigame,
        Kitchen,
        Pause
    }

    public static event Action<MusicType> OnMusicChangeRequest;
    public static event Action OnMusicResumeRequested;
    public static event Action<AudioClip> OnLevelMusicSet;

    public static void SetLevelMusic(AudioClip levelMusic)
    {
        OnLevelMusicSet?.Invoke(levelMusic);
    }

    public static void RequestMusicChange(MusicType musicType)
    {
        OnMusicChangeRequest?.Invoke(musicType);
    }

    public static void RequestMusicResume()
    {
        OnMusicResumeRequested?.Invoke();
    }
}
