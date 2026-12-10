using UnityEngine;
using UnityEngine.SceneManagement;

public class WinZone : MonoBehaviour
{
    [SerializeField] private GameObject victoryPanel;

    private bool hasWon = false;

    private void Start()
    {
        victoryPanel.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasWon)
            return;

        if (other.CompareTag("Player") ||
            other.transform.root.CompareTag("Player"))
        {
            hasWon = true;
            victoryPanel.SetActive(true);
            Time.timeScale = 0f;
        }
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(
            SceneManager.GetActiveScene().buildIndex
        );
    }
}
