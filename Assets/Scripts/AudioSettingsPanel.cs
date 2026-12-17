using ReDesign.Orders;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace ReDesign
{
    public sealed class AudioSettingsPanel : MonoBehaviour
    {
        private static readonly string[] Parameters = { "MasterVolume", "EffectsVolume", "VoiceVolume" };
        private const float ChannelGainDb = 3f;
        private const string PrefsPrefix = "ReDesign.Audio.";

        [SerializeField] private AudioMixer mixer;
        [SerializeField] private GameObject page;
        [SerializeField] private GameObject previous;
        [SerializeField] private Button open;
        [SerializeField] private Button back;
        [SerializeField] private Slider[] volumeSliders;
        [SerializeField] private Text[] percentages;
        [SerializeField] private Button resetRecord;
        [SerializeField] private Text recordDisplay;

        private bool resetPending;
        private Text resetLabel;

        private void Start()
        {
            for (int i = 0; i < Parameters.Length; i++)
            {
                int channel = i;
                float level = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsPrefix + Parameters[i], 1f));
                volumeSliders[i].SetValueWithoutNotify(level);
                Apply(channel, level);
                volumeSliders[i].onValueChanged.AddListener(value =>
                {
                    Apply(channel, value);
                    PlayerPrefs.SetFloat(PrefsPrefix + Parameters[channel], value);
                });
            }

            open.onClick.AddListener(Open);
            back.onClick.AddListener(Close);
            if (resetRecord != null)
            {
                resetLabel = resetRecord.GetComponentInChildren<Text>(true);
                resetRecord.onClick.AddListener(RequestReset);
                ResetPrompt();
            }
        }

        private void Apply(int channel, float level)
        {
            float gain = channel == 0 ? 0f : ChannelGainDb;
            float decibels = level <= 0f ? -80f : Mathf.Max(-80f, gain + 20f * Mathf.Log10(level));
            mixer.SetFloat(Parameters[channel], decibels);
            percentages[channel].text = $"{Mathf.RoundToInt(level * 100f)}%";
        }

        private void Open()
        {
            ResetPrompt();
            previous.SetActive(false);
            page.SetActive(true);
        }

        private void Close()
        {
            PlayerPrefs.Save();
            ResetPrompt();
            page.SetActive(false);
            previous.SetActive(true);
        }

        private void RequestReset()
        {
            if (!resetPending)
            {
                resetPending = true;
                resetLabel.text = "Подтвердить сброс";
                return;
            }

            SessionRecord.Reset();
            recordDisplay.text = "Рекорд  0";
            ResetPrompt();
        }

        private void ResetPrompt()
        {
            resetPending = false;
            if (resetLabel == null) return;
            resetLabel.text = "Сбросить рекорд";
            resetRecord.interactable = SessionRecord.BestScore > 0;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) PlayerPrefs.Save();
        }
    }
}
