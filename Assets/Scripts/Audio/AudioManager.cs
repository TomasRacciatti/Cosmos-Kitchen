using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using Audio.Music;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    [Header("Funcionalidad")] public Sound[] sounds;
    public static AudioManager instance;

    [SerializeField] AudioSource _sfxSource;
    [SerializeField] AudioSource musicSource;

    [SerializeField] private PlayerPrefAudioStore_SO store;
    [SerializeField] private AudioMixerApplier_SO applier;

    [Header("Music Management")]
    [SerializeField] private SoMusicBank musicBank;
    [SerializeField] private float musicFadeDuration = 0.2f;

    private Dictionary<string, Sound> _byName;
    
    private Stack<AudioClip> _musicStack = new Stack<AudioClip>();
    private Coroutine _currentMusicTransition;
    private float _targetMusicVolume = 1f;
    private AudioClip _targetMusicClip;
    private AudioClip _levelMusic;

    public AudioSource SFXSource => _sfxSource;
    public AudioMixerApplier_SO MixerApplier => applier;
    
    
    void Awake()
    {
        if (instance == null)
            instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        _byName = new Dictionary<string, Sound>(StringComparer.Ordinal);
        foreach (var s in sounds) _byName[s.name] = s;
        
        PreloadMusicClips();

        applier.ApplyAll(store.Master, store.Music, store.Sfx);
        
        StartCoroutine(DelayedApplySavedVolumes());
    }

    private void Start()
    {
        _targetMusicVolume = musicSource.volume;
    }

    private void OnEnable()
    {
        MusicEvents.OnMusicChangeRequest += HandleMusicChange;
        MusicEvents.OnMusicResumeRequested += HandleMusicResume;
        MusicEvents.OnLevelMusicSet += HandleLevelMusicSet;
    }

    private void OnDisable()
    {
        MusicEvents.OnMusicChangeRequest -= HandleMusicChange;
        MusicEvents.OnMusicResumeRequested -= HandleMusicResume;
        MusicEvents.OnLevelMusicSet -= HandleLevelMusicSet;
    }

    private IEnumerator DelayedApplySavedVolumes()
    {
        yield return null;
        
        applier.ApplyAll(store.Master, store.Music, store.Sfx);
    }

    public void SetAmbiance(AudioClip background)
    {
        musicSource.clip = background;
        musicSource.loop = true;
        musicSource.Play();
    }

    public void Play(string name)
    {
        if (!_byName.TryGetValue(name, out var s))
        {
            Debug.LogWarning($"Audio: {name} not found.");
            return;
        }

        // apply per-sound pitch momentarily, then restore
        float prevPitch = _sfxSource.pitch;
        _sfxSource.pitch = s.pitch;
        _sfxSource.PlayOneShot(s.clip, s.volume);
        _sfxSource.pitch = prevPitch;
    }

    public void PlaySFX(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        float prevPitch = _sfxSource.pitch;
        _sfxSource.pitch = pitch;
        _sfxSource.PlayOneShot(clip, volume);
        _sfxSource.pitch = prevPitch;
    }

    public void StopAllSFX()
    {
        _sfxSource.Stop();
    }
    
    
    // ======== MUSIC ========
    private void HandleMusicChange(MusicEvents.MusicType musicType)
    {
        AudioClip newClip = GetMusicClip(musicType);
        if (newClip == null) return;
        
        AudioClip currentlyPlaying = _targetMusicClip != null ? _targetMusicClip : musicSource.clip;
    
        if (currentlyPlaying != null && currentlyPlaying != newClip && musicSource.isPlaying)
        {
            _musicStack.Push(currentlyPlaying);
        }

        bool instant = (musicType == MusicEvents.MusicType.Pause);
        PlayMusic(newClip, instant);
    }

    private void HandleLevelMusicSet(AudioClip levelMusic)
    {
        _levelMusic = levelMusic;
        if (levelMusic == null) return;

        levelMusic.LoadAudioData();
        if (_targetMusicClip == null)
            PlayMusic(levelMusic);
    }

    private void HandleMusicResume()
    {
        if (_musicStack.Count == 0)
        {
            if (_levelMusic != null) PlayMusic(_levelMusic);
            return;
        }
        
        AudioClip previousClip = _musicStack.Pop();
        PlayMusic(previousClip);
    }

    private AudioClip GetMusicClip(MusicEvents.MusicType musicType)
    {
        switch (musicType)
        {
            case MusicEvents.MusicType.Pause:
                return musicBank.PauseMusic;
            case MusicEvents.MusicType.Kitchen:
                return musicBank.KitchenMusic;
            case MusicEvents.MusicType.Minigame:
                return musicBank.GetRandomMiniGameMusic();
            default:
                Debug.LogWarning($"Unknown music type: {musicType}");
                return null;
        }
    }

    private void PlayMusic(AudioClip clip, bool instant = false)
    {
        if (clip == _targetMusicClip && musicSource.isPlaying)
            return; 
        
        _targetMusicClip = clip;
    
        if (_currentMusicTransition != null)
        {
            StopCoroutine(_currentMusicTransition);
        }

        if (instant)
        {
            musicSource.clip = clip;
            musicSource.Play();
        }
        else
        {
            _currentMusicTransition = StartCoroutine(CrossFadeMusic(clip));
        }
    }

    private IEnumerator CrossFadeMusic(AudioClip newClip)
    {
        float timer = 0f;
        float currentVolume = musicSource.volume;
    
        // Fade out
        while (timer < musicFadeDuration)
        {
            timer += Time.deltaTime;
            musicSource.volume = Mathf.Lerp(currentVolume, 0, timer / musicFadeDuration);
            yield return null;
        }
    
        // Switch de clip
        musicSource.clip = newClip;
        musicSource.Play();
    
        // Fade in
        timer = 0f;
        while (timer < musicFadeDuration)
        {
            timer += Time.deltaTime;
            musicSource.volume = Mathf.Lerp(0, _targetMusicVolume, timer / musicFadeDuration);
            yield return null;
        }
    
        musicSource.volume = _targetMusicVolume;
        _currentMusicTransition = null;
    }

    private void PreloadMusicClips()
    {
        if (musicBank == null)
            return;

        if (musicBank.KitchenMusic != null) musicBank.KitchenMusic.LoadAudioData();
        if (musicBank.PauseMusic != null) musicBank.PauseMusic.LoadAudioData();

        var minigameMusic = musicBank.GetAllMinigameMusic();
        if (minigameMusic != null)
        {
            foreach (var clip in minigameMusic)
            {
                if (clip != null) clip.LoadAudioData();
            }
        }
    }
}