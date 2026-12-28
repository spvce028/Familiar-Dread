using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;

namespace FamiliarDread
{
    /// <summary>Gartentor-Trigger: bringt den Spieler zum Win_Panel und stopped die Jagd.</summary>
    public class GardenExitTrigger : MonoBehaviour
    {
        [Header("UI")]
        public GameObject winPanel;
        public TextMeshProUGUI winText;
        public GameObject gameOverPanel;

        [Header("Spiel-Stopp")]
        public ExitEscalation escalation;
        public KillerPatrol killer;

        const string WinMessage = "Y O U   E S C A P E D\n\n<size=22><font=\"LiberationSans SDF\">R - Neustart</font></size>";

        bool won;

        void OnTriggerEnter(Collider other)
        {
            if (won || !other.CompareTag("Player")) return;
            gewonnen();
        }

        public void gewonnen()
        {
            if (won) return;
            won = true;

            // Jagd und GameOver dürfen nach dem Ziel nicht mehr greifen.
            if (escalation != null) escalation.enabled = false;
            if (killer != null) killer.enabled = false;
            if (gameOverPanel != null) gameOverPanel.SetActive(false);

            if (winText != null) winText.text = WinMessage;
            if (winPanel != null) winPanel.SetActive(true);

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            if (!won) return;
            if (Keyboard.current == null || !Keyboard.current.rKey.wasPressedThisFrame) return;

            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
