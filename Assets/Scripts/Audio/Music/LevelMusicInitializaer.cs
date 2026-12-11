using UnityEngine;

namespace Audio.Music
{
    public class LevelMusicInitializaer : MonoBehaviour
    {
        [SerializeField, Tooltip("This planet's theme: plays on load and is what the music falls back to when there's nothing left to resume (leaving the kitchen, a minigame, the pause menu...).")]
        private AudioClip levelTheme;

        private void Start()
        {
            MusicEvents.SetLevelMusic(levelTheme);
        }
    }
}
