using Core;
using Domain;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WinSceneUI_Controller : MonoBehaviour
{
    [SerializeField] private Image[] stars;
    [SerializeField] private Sprite emptyStar;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI summaryText;
    [SerializeField] private TextMeshProUGUI difficultyText;
    [SerializeField] private TextMeshProUGUI modeText;
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private TextMeshProUGUI recordText;

    private void Start()
    {
        var gm = GameManager.Instance;
        var run = gm != null ? gm.RunScore : null;
        bool completed = run != null && run.Completed;
        bool ranked = completed && run.UsesScoring;
        float count = completed ? run.Stars : 0;
        for (int i = 0; stars != null && i < stars.Length; i++)
        {
            if (stars[i] == null) continue;

            stars[i].gameObject.SetActive(ranked && i < 5);
            if (!ranked || i >= 5) continue;

            float fill = Mathf.Clamp01(count - i);
            if (fill < 1f)
            {
                Sprite fullStar = stars[i].sprite;
                if (emptyStar != null) stars[i].sprite = emptyStar;
                else stars[i].color = new Color(1, 1, 1, .2f);
                if (fill > 0f)
                {
                    // Sobrepõe a metade esquerda preenchida ao contorno vazio.
                    var overlay = new GameObject("HalfStarFill", typeof(RectTransform), typeof(Image));
                    overlay.transform.SetParent(stars[i].transform, false);
                    var rect = (RectTransform)overlay.transform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    var image = overlay.GetComponent<Image>();
                    image.sprite = fullStar;
                    image.preserveAspect = stars[i].preserveAspect;
                    image.raycastTarget = false;
                    image.type = Image.Type.Filled;
                    image.fillMethod = Image.FillMethod.Horizontal;
                    image.fillOrigin = (int)Image.OriginHorizontal.Left;
                    image.fillAmount = fill;
                }
            }
        }
        if (titleText != null) titleText.text = completed ? "Fase concluída!" : "Sem classificação";
        UpdateSummary(run);
        if (gm != null && gm.CurrentDifficulty != null)
        {
            if (difficultyText != null) difficultyText.text = gm.CurrentDifficulty.difficultyName;
            if (modeText != null) modeText.text = gm.CurrentDifficulty.ModeLabel;
        }
        if (progressText != null) progressText.text = completed ? "100%" : "—";
        if (recordText != null) recordText.text = ranked ? $"Total: {StarRecords.Total(run.Mode)} estrelas" : "";
    }

    private void UpdateSummary(ScoringRun run)
    {
        if (summaryText == null) return;

        // Centraliza o conteúdo entre o cabeçalho e os botões, com espaço
        // para uma mensagem maior sem reduzir a leitura do resultado.
        summaryText.enableAutoSizing = true;
        summaryText.fontSizeMin = 52;
        summaryText.fontSizeMax = 60;
        summaryText.rectTransform.anchoredPosition = new Vector2(0.8f, 25f);
        summaryText.rectTransform.sizeDelta = new Vector2(780f, 420f);
        summaryText.margin = Vector4.zero;
        summaryText.alignment = TextAlignmentOptions.Center;
        summaryText.fontStyle = FontStyles.Normal;
        summaryText.raycastTarget = false;
        summaryText.text = BuildSummary(run);
    }

    private static string BuildSummary(ScoringRun run)
    {
        if (run == null || !run.Completed)
            return "<size=125%><b>Continue descobrindo!</b></size>\n\n" +
                "Cada tentativa traz uma nova pista.";

        if (!run.UsesScoring)
            return "<size=125%><b>Boa investigação!</b></size>\n" +
                "Continue descobrindo!\n\n" +
                "Estudo Livre concluído\n" +
                "Aprenda no seu ritmo.";

        string starsLabel = run.Stars.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR"));
        return "<size=125%><b>Boa investigação!</b></size>\n" +
            "Continue descobrindo!\n\n" +
            $"<b>{run.Score}/100 pontos</b>\n" +
            $"{starsLabel} de 5 estrelas";
    }

    public void LoadScene(string nomeDaCena)
    {
        if (string.IsNullOrWhiteSpace(nomeDaCena) || GameManager.Instance == null) return;
        if (nomeDaCena == SceneNames.Lab) GameManager.Instance.StartGame();
        else GameManager.Instance.LoadScene(nomeDaCena);
    }
    public void JogarNovamente() => LoadScene(SceneNames.Lab);
    public void VoltarAoMenuInicial() => LoadScene(SceneNames.Menu);
}

