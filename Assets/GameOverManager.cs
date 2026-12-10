using UnityEngine;
using UnityEngine.SceneManagement;

public class GameOverManager : MonoBehaviour
{
    public GameEventSO healthSO;
    public GameObject gameOverPanel;

    private bool gameOver = false;

    private void Start()
    {
        Time.timeScale = 1f;
        healthSO.ResetHealth();
        gameOverPanel.SetActive(false);
    }

    private void Update()
    {
        if (healthSO.IsGameOver && !gameOver)
        {
            gameOver = true;
            gameOverPanel.SetActive(true);
            Time.timeScale = 0f;
        }
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}

