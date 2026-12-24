using UnityEngine;

namespace Core
{
    /// <summary>
    /// Guarda se o jogador já concluiu (ou pulou) o tutorial guiado do laboratório.
    /// </summary>
    public static class TutorialProgress
    {
        private const string Key = "molz.tutorial.lab.completed.v1";

        public static bool IsCompleted => PlayerPrefs.GetInt(Key, 0) == 1;

        public static void MarkCompleted()
        {
            PlayerPrefs.SetInt(Key, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Faz o tutorial voltar a abrir sozinho na próxima entrada no laboratório (útil para testes).</summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
