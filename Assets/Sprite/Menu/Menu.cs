
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] Button playButton;
    [SerializeField] Button quitButton;

    [Header("Scene")]
    [SerializeField] string battleSceneName = "Battle";

    void Awake()
    {
        if (playButton != null)
            playButton.onClick.AddListener(StartGame);

        if (quitButton != null)
            quitButton.onClick.AddListener(QuitGame);
    }

    void OnDestroy()
    {
        if (playButton != null)
            playButton.onClick.RemoveListener(StartGame);

        if (quitButton != null)
            quitButton.onClick.RemoveListener(QuitGame);
    }

    public void StartGame()
    {
        if (!Application.CanStreamedLevelBeLoaded(battleSceneName))
        {
            Debug.LogError(
                $"A cena '{battleSceneName}' não foi encontrada na Build Settings!"
            );
            return;
        }

        Time.timeScale = 1f;

        Debug.Log("Iniciando combate...");

        SceneManager.LoadScene(battleSceneName);
    }

    public void QuitGame()
    {
        Debug.Log("Fechando jogo...");

        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
