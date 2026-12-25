using System.Collections;
using UnityEngine;
using Core.Audio;

namespace Core.Audio
{
    public enum SfxId
    {
        ButtonClick,
        TreeClick,
        HistoryClick,
        Mix,
        Correct,
        Wrong,
        Win,
        Lose,
        BottleFill,
        GlossaryOpen,
        GlossaryClose,
        GlossaryTab,
        GlossaryPage
    }

    [RequireComponent(typeof(AudioSource))]
    public class SfxManager : MonoBehaviour
    {
        private const string SfxEnabledKey = "sfx_enabled";

        public static SfxManager Instance { get; private set; }

        [Header("Default Volume")]
        [SerializeField, Range(0f, 1f)] private float defaultVolume = 0.85f;

        [Header("Optional preload from Inspector")]
        [SerializeField] private AudioClip buttonClick;
        [SerializeField] private AudioClip treeClick;
        [SerializeField] private AudioClip historyClick;
        [SerializeField] private AudioClip mix;
        [SerializeField] private AudioClip correct;
        [SerializeField] private AudioClip wrong;
        [SerializeField] private AudioClip win;
        [SerializeField] private AudioClip lose;
        [SerializeField] private AudioClip bottleFill;
        [SerializeField] private AudioClip glossaryOpen;
        [SerializeField] private AudioClip glossaryClose;
        [SerializeField] private AudioClip glossaryTab;
        [SerializeField] private AudioClip glossaryPage;

        private AudioSource _audioSource;
        private bool _isSfxEnabled = true;

        public bool IsSfxEnabled() => _isSfxEnabled;

        private void Awake()
        {
            
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            _audioSource = GetComponent<AudioSource>();
            ConfigureAudioSource();
            LoadPreferences();
            LoadDefaultClipsIfNeeded();
            
        }

        private void ConfigureAudioSource()
        {
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();

            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.volume = defaultVolume;
        }

        private void LoadDefaultClipsIfNeeded()
        {
            if (buttonClick == null) buttonClick = Resources.Load<AudioClip>("Audio/SFX/botao_click");
            if (treeClick == null) treeClick = Resources.Load<AudioClip>("Audio/SFX/arvore_click");
            if (historyClick == null) historyClick = Resources.Load<AudioClip>("Audio/SFX/historico_click");
            if (mix == null) mix = Resources.Load<AudioClip>("Audio/SFX/mistura");
            if (correct == null) correct = Resources.Load<AudioClip>("Audio/SFX/acertou");
            if (bottleFill == null) bottleFill = Resources.Load<AudioClip>("Audio/SFX/garrafa_enchendo");
            if (glossaryOpen == null) glossaryOpen = Resources.Load<AudioClip>("Audio/SFX/glossario_click");
            if (glossaryClose == null) glossaryClose = Resources.Load<AudioClip>("Audio/SFX/glossario_close");
            if (glossaryTab == null) glossaryTab = Resources.Load<AudioClip>("Audio/SFX/marcador_flip");
            if (glossaryPage == null) glossaryPage = Resources.Load<AudioClip>("Audio/SFX/pagina_flip");
            //Futuros
            if (wrong == null) wrong = Resources.Load<AudioClip>("Audio/SFX/quiz_erro");
            if (win == null) win = Resources.Load<AudioClip>("Audio/SFX/ganhou");
            if (lose == null) lose = Resources.Load<AudioClip>("Audio/SFX/perdeu");
        }

        public void EnableSfx()
        {
            _isSfxEnabled = true;
            SavePreferences();
        }

        public void DisableSfx()
        {
            _isSfxEnabled = false;
            SavePreferences();
        }

        public void ToggleSfx()
        {
            if (_isSfxEnabled) DisableSfx();
            else EnableSfx();
        }

        public void SetVolume(float volume)
        {
            defaultVolume = Mathf.Clamp01(volume);
            if (_audioSource != null)
                _audioSource.volume = defaultVolume;
        }

        public void Play(SfxId sfxId, float volumeScale = 1f)
        {
            
            if (!_isSfxEnabled)
            {
                return;
            }
            
            if (_audioSource == null)
            {
                return;
            }

            AudioClip clip = GetClip(sfxId);
            if (clip == null)
            {
                return;
            }

            _audioSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        }

        public void PlayButtonClick() 
        {
            if (!_isSfxEnabled) 
            {
                return;
            }
            
            Play(SfxId.ButtonClick);
        }
        
        public void PlayTreeClick() => Play(SfxId.TreeClick);
        public void PlayHistoryClick() => Play(SfxId.HistoryClick);
        public void PlayMix() => Play(SfxId.Mix);
        public void PlayCorrect() => Play(SfxId.Correct);
        public void PlayWrong() => Play(SfxId.Wrong);
        public void PlayWin() => Play(SfxId.Win);
        public void PlayLose() => Play(SfxId.Lose);
        public void PlayBottleFill() => Play(SfxId.BottleFill);
        public void PlayGlossaryOpen() => Play(SfxId.GlossaryOpen);
        public void PlayGlossaryClose() => Play(SfxId.GlossaryClose);
        public void PlayGlossaryTab() => Play(SfxId.GlossaryTab);
        public void PlayGlossaryPage() => Play(SfxId.GlossaryPage);

        private AudioClip GetClip(SfxId sfxId)
        {
            return sfxId switch
            {
                SfxId.ButtonClick => buttonClick,
                SfxId.TreeClick => treeClick,
                SfxId.HistoryClick => historyClick,
                SfxId.Mix => mix,
                SfxId.Correct => correct,
                SfxId.Wrong => wrong,
                SfxId.Win => win,
                SfxId.Lose => lose,
                SfxId.BottleFill => bottleFill,
                SfxId.GlossaryOpen => glossaryOpen,
                SfxId.GlossaryClose => glossaryClose,
                SfxId.GlossaryTab => glossaryTab,
                SfxId.GlossaryPage => glossaryPage,
                _ => null
            };
        }

        private void LoadPreferences()
        {
            _isSfxEnabled = PlayerPrefs.GetInt(SfxEnabledKey, 1) == 1;
        }

        private void SavePreferences()
        {
            PlayerPrefs.SetInt(SfxEnabledKey, _isSfxEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}