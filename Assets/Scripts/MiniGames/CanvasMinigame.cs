using Managers;
using UnityEngine;

namespace MiniGames
{
    public abstract class CanvasMinigame : Minigame
    {
        public override void StartMinigame()
        {
            GameManager.Player.SetInputActive(false);
            GameManager.Canvas.InvManager.gameObject.SetActive(false);
            GameManager.Canvas.SetBookIconVisible(false);
            base.StartMinigame();
        }

        protected override void OnExitMinigame()
        {
            GameManager.Player.SetInputActive(true);
            GameManager.Canvas.InvManager.gameObject.SetActive(true);
            GameManager.Canvas.SetBookIconVisible(true);
            base.OnExitMinigame();
        }

        protected virtual void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Lose();
                ExitMinigame();
            }
        }
    }
}