using System.Collections;
using ReDesign.Graybox;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ReDesign
{
    public sealed class GameNavigation : MonoBehaviour
    {
        [SerializeField] private GrayboxOrderBoard board;
        [SerializeField] private GameObject pauseChoices;
        [SerializeField] private GameObject confirmation;
        [SerializeField] private Text question;
        [SerializeField] private Button pauseMenu;
        [SerializeField] private Button pauseQuit;
        [SerializeField] private Button confirm;
        [SerializeField] private Button cancel;
        [SerializeField] private Button summaryMenu;
        [SerializeField] private Button summaryQuit;

        private bool wantsQuit;
        private bool leaving;
        private bool closingConfirmation;

        private void Start()
        {
            pauseMenu.onClick.AddListener(() => RequestExit(false));
            pauseQuit.onClick.AddListener(() => RequestExit(true));
            confirm.onClick.AddListener(() => Leave(wantsQuit));
            cancel.onClick.AddListener(CloseConfirmation);
            summaryMenu.onClick.AddListener(() => Leave(false));
            summaryQuit.onClick.AddListener(() => Leave(true));
            confirmation.SetActive(false);
        }

        private void RequestExit(bool quit)
        {
            if (board.CurrentPhase != GrayboxOrderBoard.Phase.Paused) return;
            wantsQuit = quit;
            question.text = quit ? "Выйти из игры?\nТекущая сессия завершится." :
                "Вернуться в главное меню?\nТекущая сессия завершится.";
            pauseChoices.SetActive(false);
            confirmation.SetActive(true);
            InterfaceMotion.Emit(confirmation, quit ? 9 : 13);
        }

        private void CloseConfirmation()
        {
            if (closingConfirmation || leaving) return;
            closingConfirmation = true;
            InterfaceMotion.Emit(confirmation, wantsQuit ? 10 : 14);
            StartCoroutine(CloseConfirmationAfterFeedback());
        }

        private IEnumerator CloseConfirmationAfterFeedback()
        {
            yield return new WaitForSecondsRealtime(.18f);
            confirmation.SetActive(false);
            pauseChoices.SetActive(true);
            closingConfirmation = false;
        }

        private void Leave(bool quit)
        {
            if (leaving || closingConfirmation) return;
            leaving = true;
            if (quit) MainMenuController.Quit();
            else SceneManager.LoadSceneAsync("MainMenu");
        }
    }
}