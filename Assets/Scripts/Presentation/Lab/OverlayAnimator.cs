using System;
using System.Collections;
using UnityEngine;

namespace Presentation.Common
{
    /// <summary>
    /// Generic helper for animating UI overlay panels using LeanTween.
    /// Por padrão as animações ignoram o Time.timeScale: pausar o jogo no meio de
    /// uma abertura/fechamento não pode congelar o painel.
    /// </summary>
    public sealed class OverlayAnimator : MonoBehaviour
    {
        public static OverlayAnimator Instance { get; private set; }

        public static class Config
        {
            public static float Duration = 0.25f;
            public static float OpenScale = 1f;
            public static float ClosedScale = 0.85f;
            public static LeanTweenType ShowEase = LeanTweenType.easeOutBack;
            public static LeanTweenType HideEase = LeanTweenType.easeInBack;
            public static bool AnimateFade = true;
            public static int MaxSimultaneousTweens = 1200;
            public static int MaxSimultaneousSequences = 200;
        }

        private static bool s_LeanTweenInitialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            Warmup();
        }

        /// <summary>
        /// Explicitly pre-warms LeanTween.
        /// Call from a persistent singleton in the initial scene.
        /// </summary>
        public static void Warmup()
        {
            EnsureLeanTweenInitialized();
        }

        public static void Show(
            GameObject panel,
            Action onComplete = null,
            bool ignoreTimeScale = true
        )
        {
            if (panel == null)
            {
                return;
            }

            Warmup();
            CancelTweens(panel);

            panel.SetActive(true);

            var rt = panel.GetComponent<RectTransform>() ?? panel.transform as RectTransform;
            if (rt != null)
            {
                rt.localScale = Vector3.one * Config.ClosedScale;
            }

            if (Config.AnimateFade)
            {
                var cg = GetOrAddCanvasGroup(panel);
                if (cg != null)
                {
                    cg.alpha = 0f;
                    cg.blocksRaycasts = true;
                    cg.interactable = true;
                }
            }

            if (Instance != null)
            {
                Instance.StartCoroutine(ShowNextFrame(panel, onComplete, ignoreTimeScale));
            }
            else
            {
                // fallback seguro caso o singleton ainda não exista por algum motivo
                StartShowTween(panel, onComplete, ignoreTimeScale);
            }
        }

        private static IEnumerator ShowNextFrame(
            GameObject panel,
            Action onComplete,
            bool ignoreTimeScale
        )
        {
            yield return null;

            if (panel == null || !panel.activeInHierarchy)
            {
                yield break;
            }

            Canvas.ForceUpdateCanvases();
            StartShowTween(panel, onComplete, ignoreTimeScale);
        }

        private static void StartShowTween(
            GameObject panel,
            Action onComplete,
            bool ignoreTimeScale
        )
        {
            if (panel == null)
            {
                return;
            }

            LeanTween
                .scale(panel, Vector3.one * Config.OpenScale, Config.Duration)
                .setEase(Config.ShowEase)
                .setIgnoreTimeScale(ignoreTimeScale)
                .setOnComplete(() =>
                {
                    if (Config.AnimateFade)
                    {
                        var cg = GetOrAddCanvasGroup(panel);
                        if (cg != null)
                        {
                            cg.alpha = 1f;
                            cg.blocksRaycasts = true;
                            cg.interactable = true;
                        }
                    }

                    onComplete?.Invoke();
                });

            if (Config.AnimateFade)
            {
                var cg = GetOrAddCanvasGroup(panel);
                if (cg != null)
                {
                    LeanTween
                        .value(panel, 0f, 1f, Config.Duration)
                        .setEase(Config.ShowEase)
                        .setIgnoreTimeScale(ignoreTimeScale)
                        .setOnUpdate((float a) => cg.alpha = a);
                }
            }
        }

        public static void Hide(
            GameObject panel,
            Action onComplete = null,
            bool ignoreTimeScale = true
        )
        {
            if (panel == null)
            {
                return;
            }

            Warmup();

            if (!panel.activeSelf)
            {
                return;
            }

            CancelTweens(panel);

            if (Config.AnimateFade)
            {
                var cg = GetOrAddCanvasGroup(panel);
                if (cg != null)
                {
                    cg.blocksRaycasts = false;
                    cg.interactable = false;
                }
            }

            LeanTween
                .scale(panel, Vector3.one * Config.ClosedScale, Config.Duration)
                .setEase(Config.HideEase)
                .setIgnoreTimeScale(ignoreTimeScale)
                .setOnComplete(() =>
                {
                    if (panel != null)
                    {
                        panel.SetActive(false);
                    }

                    onComplete?.Invoke();
                });

            if (Config.AnimateFade)
            {
                var cg = GetOrAddCanvasGroup(panel);
                if (cg != null)
                {
                    LeanTween
                        .value(panel, cg.alpha, 0f, Config.Duration)
                        .setEase(Config.HideEase)
                        .setIgnoreTimeScale(ignoreTimeScale)
                        .setOnUpdate((float a) => cg.alpha = a);
                }
            }
        }

        public static void ShowImmediate(GameObject panel)
        {
            if (panel == null)
            {
                return;
            }

            Warmup();

            CancelTweens(panel);
            panel.SetActive(true);
            panel.transform.localScale = Vector3.one * Config.OpenScale;

            if (Config.AnimateFade)
            {
                var cg = GetOrAddCanvasGroup(panel);
                if (cg != null)
                {
                    cg.alpha = 1f;
                    cg.blocksRaycasts = true;
                    cg.interactable = true;
                }
            }
        }

        public static void HideImmediate(GameObject panel)
        {
            if (panel == null)
            {
                return;
            }

            Warmup();

            CancelTweens(panel);
            panel.transform.localScale = Vector3.one * Config.ClosedScale;

            if (Config.AnimateFade)
            {
                var cg = GetOrAddCanvasGroup(panel);
                if (cg != null)
                {
                    cg.alpha = 0f;
                    cg.blocksRaycasts = false;
                    cg.interactable = false;
                }
            }

            panel.SetActive(false);
        }

        /// <summary>
        /// Escurece o fundo dos overlays (só fade, sem escala). Bloqueia os toques desde o
        /// primeiro frame e cancela um fechamento em andamento.
        /// </summary>
        public static void ShowBackdrop(GameObject backdrop)
        {
            if (backdrop == null) return;

            Warmup();
            CancelTweens(backdrop);

            var cg = GetOrAddCanvasGroup(backdrop);
            if (!backdrop.activeSelf) cg.alpha = 0f;
            cg.blocksRaycasts = true;
            backdrop.SetActive(true);
            FadeBackdrop(backdrop, cg, 1f);
        }

        /// <summary>
        /// Clareia o fundo junto com a saída do overlay. Os toques continuam bloqueados
        /// até o fim, para nada atrás dele ser acionado com o painel ainda na tela.
        /// </summary>
        public static void HideBackdrop(GameObject backdrop)
        {
            if (backdrop == null || !backdrop.activeSelf) return;

            Warmup();
            CancelTweens(backdrop);
            FadeBackdrop(backdrop, GetOrAddCanvasGroup(backdrop), 0f)
                .setOnComplete(() =>
                {
                    if (backdrop != null) backdrop.SetActive(false);
                });
        }

        public static void HideBackdropImmediate(GameObject backdrop)
        {
            if (backdrop == null) return;

            Warmup();
            CancelTweens(backdrop);
            backdrop.SetActive(false);
        }

        private static LTDescr FadeBackdrop(GameObject backdrop, CanvasGroup cg, float to)
        {
            return LeanTween
                .value(backdrop, cg.alpha, to, Config.Duration)
                .setIgnoreTimeScale(true)
                .setOnUpdate((float a) => { if (cg != null) cg.alpha = a; });
        }

        private static void CancelTweens(GameObject panel)
        {
            LeanTween.cancel(panel);
        }

        private static void EnsureLeanTweenInitialized()
        {
            if (s_LeanTweenInitialized)
            {
                return;
            }

            LeanTween.init(Config.MaxSimultaneousTweens, Config.MaxSimultaneousSequences);
            s_LeanTweenInitialized = true;
        }

        private static CanvasGroup GetOrAddCanvasGroup(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = go.AddComponent<CanvasGroup>();
            }

            return cg;
        }
    }
}