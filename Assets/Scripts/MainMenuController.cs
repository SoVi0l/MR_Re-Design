using System.Collections;
using ReDesign.Orders;
using ReDesign.MixedReality;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ReDesign
{
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Canvas canvas;
        [SerializeField] private GameObject questRig;
        [SerializeField] private GameObject questInput;
        [SerializeField] private GameObject editorInput;
        [SerializeField] private GameObject editorCamera;
        [SerializeField] private Transform questHead;
        [SerializeField] private GameObject home;
        [SerializeField] private GameObject instructions;
        [SerializeField] private Text record;
        [SerializeField] private Button start;
        [SerializeField] private Button help;
        [SerializeField] private Button settings;
        [SerializeField] private Button back;
        [SerializeField] private Button quit;
        private bool loading;
#if !UNITY_EDITOR
        private HeadFollowingPanel panelFollow;
#endif

        private void Start()
        {
#if UNITY_EDITOR
            questRig.SetActive(false);
            questInput.SetActive(false);
            foreach (Transform child in canvas.transform)
                if (child.name.StartsWith("ISDK_"))
                    child.gameObject.SetActive(false);
            editorCamera.SetActive(true);
            editorInput.SetActive(true);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().enabled = true;
#else
            editorInput.SetActive(false);
            editorCamera.SetActive(false);
            foreach (var source in questInput.GetComponentsInChildren<FromOVRHandDataSource>(true))
                source.ProcessLateUpdates = true;
            panelFollow = new HeadFollowingPanel(canvas.transform, questHead, .525f);
#endif
            QuestTouchButton.Install(canvas.gameObject);
            record.text = $"Рекорд  {SessionRecord.BestScore}";
            help.onClick.AddListener(() => ShowHelp(true));
            back.onClick.AddListener(() => ShowHelp(false));
            start.onClick.AddListener(EnterGame);
            quit.onClick.AddListener(() => StartTransition(true));
            home.SetActive(true);
            instructions.SetActive(false);
        }

        private void LateUpdate()
        {
#if !UNITY_EDITOR
            if (!loading) panelFollow?.Tick();
#endif
        }

        private void ShowHelp(bool show)
        {
            home.SetActive(!show);
            instructions.SetActive(show);
            InterfaceMotion.Emit(canvas.gameObject, show ? 2 : 3);
        }

        private void EnterGame() => StartTransition(false);

        private void StartTransition(bool exit)
        {
            if (loading) return;
            loading = true;
            start.interactable = help.interactable = settings.interactable = quit.interactable = false;
            InterfaceMotion.Emit(canvas.gameObject, exit ? 4 : 5);
            StartCoroutine(FinishTransition(exit));
        }

        private IEnumerator FinishTransition(bool exit)
        {
            yield return new WaitForSecondsRealtime(.18f);
            if (exit) Quit();
            else SceneManager.LoadSceneAsync("Game");
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}