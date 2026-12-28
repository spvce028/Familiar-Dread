using UnityEngine;
using UnityEngine.AI;

namespace FamiliarDread
{

    /// <summary>Animiert drehende Türen oder ausziehbare Schubladen. Die E-Eingabe verarbeitet VillaExplorer.</summary>
    public class VillaDoor : MonoBehaviour
    {
        // Inspector: Öffnungszustand und Öffnungswinkel. Das Vorzeichen von angle bestimmt die Drehrichtung.
        public bool open;
        public float angle = 95;

        // Normale Türen drehen sich; Schubladen folgen ihrem lokalen Auszugsweg.
        public enum MovementType { Rotate, Slide }

        [Header("Bewegungsart")]
        public MovementType movement = MovementType.Rotate;
        public Vector3 slideOffset = new Vector3(0, 0, .38f);
        [Min(.01f)] public float slideSpeed = .8f;

        [Tooltip("Bezeichnung im E-Hinweis, beispielsweise Tür oder Schublade.")]
        public string interactionName = "Tür";

        [Header("Killer-KI")]
        [Tooltip("Darf der Killer diese Tür selbst öffnen (nur echte Türen, keine Schubladen/Geheimtüren)?")]
        public bool aiCanOpen = true;

        Vector3 closedPosition;
        NavMeshObstacle obstacle;

        // Geheimtüren verraten ihre Position nicht durch den E-Hinweis. Bedienung bleibt für den Prototyp möglich.
        public bool hideInteractionHint;

        [Header("Spielerinteraktion")]
        public bool playerInteractable = true;
        public bool revealInteractionWithUV;
        public string requiredItemId;
        [TextArea] public string lockedMessage;
        [TextArea] public string unlockedMessage;
        public bool consumeRequiredItem;
        bool unlocked;

        public bool IsLocked => !string.IsNullOrEmpty(requiredItemId) && !unlocked;

        public bool ShouldShowHint(VillaExplorer player) =>
            playerInteractable && (!hideInteractionHint || (revealInteractionWithUV && player && player.IsUVLightOn));

        public bool TryToggle(VillaExplorer player)
        {
            if (!playerInteractable || !isActiveAndEnabled || !player) return false;
            if (IsLocked)
            {
                if (!player.inventory || !player.inventory.Contains(requiredItemId))
                {
                    if (player.puzzleUI)
                        player.puzzleUI.ShowToast(string.IsNullOrEmpty(lockedMessage) ? "Verschlossen" : lockedMessage);
                    return false;
                }
                if (consumeRequiredItem && !player.inventory.RemoveItem(requiredItemId)) return false;
                unlocked = true;
                if (player.puzzleUI && !string.IsNullOrEmpty(unlockedMessage))
                    player.puzzleUI.ShowToast(unlockedMessage);
            }
            SetOpen(!open);
            return true;
        }

        // Ausgangsdrehung beim Spielstart; die Tür muss dafür in ihrer geschlossenen Stellung stehen.
        Quaternion closed;

        public bool IsOpen { get { return open; } }

        /// <summary>True, sobald die Tür weit genug offen ist, damit ein Agent hindurchlaufen kann.</summary>
        public bool IsPassableForAgent
        {
            get
            {
                if (!open) return false;
                if (movement == MovementType.Slide)
                    return Vector3.Distance(transform.localPosition, closedPosition) > 0.10f;
                return Quaternion.Angle(transform.localRotation, closed) > 20f;
            }
        }

        // Die geschlossene Stellung relativ zum übergeordneten Objekt merken.
        void Awake()
        {
            closed = transform.localRotation;
            closedPosition = transform.localPosition;
            obstacle = GetComponent<NavMeshObstacle>();
            if (!obstacle)
                obstacle = GetComponentInChildren<NavMeshObstacle>(true);
            SyncObstacle();
        }

        /// <summary>Wechselt den Zielzustand. Die eigentliche Drehung erfolgt anschließend in Update.</summary>
        public void Toggle(Vector3 playerPosition)
        {
            SetOpen(!open);
        }

        /// <summary>Öffnet die Tür idempotent (für die Killer-KI). Keine Wirkung bei aiCanOpen=false oder Schubladen.</summary>
        public void OpenForAI()
        {
            if (!aiCanOpen || hideInteractionHint || IsLocked || movement != MovementType.Rotate)
                return;
            SetOpen(true);
        }

        void SetOpen(bool value)
        {
            if (open == value)
                return;
            open = value;
            var audio = GetComponent<VillaInteractionAudio>();
            if (audio)
                audio.Play(open);
            SyncObstacle();
        }

        void SyncObstacle()
        {
            if (!obstacle)
                return;
            // Carving bleibt aktiv: geschlossen blockiert die Tür den Durchgang,
            // geöffnet blockiert nur das weggeschwenkte Türblatt (Collider bewegt sich mit).
            // So läuft der Agent nicht in das offene Türblatt hinein.
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
        }

        // Mit 140 Grad pro Sekunde zur Zielstellung drehen, unabhängig von der Bildrate.
        void Update()
        {
            if (movement == MovementType.Slide)
            {
                // Offset und Ausgangsposition sind lokal: Auch gedrehte Möbel öffnen in ihrer eigenen Richtung.
                Vector3 target = closedPosition + (open ? slideOffset : Vector3.zero);
                transform.localPosition = Vector3.MoveTowards(
                    transform.localPosition, target, Mathf.Max(.01f, slideSpeed) * Time.deltaTime);
                return;
            }

            transform.localRotation = Quaternion.RotateTowards(transform.localRotation,
                closed * Quaternion.Euler(0, open ? angle : 0, 0), 140 * Time.deltaTime);
        }
    }
}
