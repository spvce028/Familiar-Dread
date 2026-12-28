using UnityEngine;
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


        bool won;

        void OnTriggerEnter(Collider other)
        {
            if (won || !other.CompareTag("Player")) return;
            gewonnen();
        }

        public void gewonnen()
        {
            if (won || (escalation && escalation.IsGameOver)) return;
            won = true;

            // Jagd und Game Over duerfen nach dem Ziel nicht mehr greifen.
            if (escalation) escalation.enabled = false;
            if (killer) killer.enabled = false;
            if (gameOverPanel) gameOverPanel.SetActive(false);

            var player = escalation && escalation.spielerInventar
                ? escalation.spielerInventar.GetComponent<VillaExplorer>()
                : FindFirstObjectByType<VillaExplorer>();
            VillaEndScreen.Show(winPanel, winText, "Y O U   E S C A P E D", player);
        }

        void Update()
        {
            if (won) VillaEndScreen.UpdateRestart();
        }
    }
}
