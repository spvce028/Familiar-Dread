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
                    return Vector3.Distance(transform.localPosition, closedPosition + slideOffset) < 0.12f
                        || Vector3.Distance(transform.localPosition, closedPosition) > 0.12f;
                return Quaternion.Angle(transform.localRotation, closed * Quaternion.Euler(0, angle, 0)) < 35f
                    || Quaternion.Angle(transform.localRotation, closed) > 25f;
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
            if (!aiCanOpen || hideInteractionHint || movement != MovementType.Rotate)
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
            // Geschlossene Tür schneidet das NavMesh; beim Öffnen freigeben, damit der Agent planen/kreuzen kann.
            obstacle.carving = !open;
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
