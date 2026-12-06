using UnityEngine;
using UnityEngine.AI;
using FamiliarDread;

public class KillerPatrol : MonoBehaviour
{

    public bool istAggressiv = false;


    [Header("Patrouille")]
    public Transform[] wegpunkte;
    public float warteZeit = 4f;
    public float patrouillenTempo = 1.4f;


    [Header("Sichtlinie & Verfolgung")]
    public Transform spieler;
    public float verfolgungsAbstand = 1.6f; // Abstand, bei dem sie vor dem Spieler anhält
    public float sichtReichweite = 12f;
    [Range(0, 360)] public float sichtWinkel = 110f;
    public float verfolgungsTempo = 3.2f;
    public float zeitBisAufgabe = 4f; // Sekunden ohne Sichtkontakt, bis sie aufgibt
    public LayerMask hindernisLayer; // Hindernis-Layer für Wände und Türen


    [Header("Status (Für noch zu implementierende Mechaniken)")]
    public bool siehtSpielerGerade = false;
    public bool verfolgtSpieler = false;


    private NavMeshAgent agent;
    private Animator animator;
    private int aktuellerPunkt = 0;
    private float warteTimer = 0f;
    private float verlustTimer = 0f;
    private float stuckTimer = 0f;
    private Vector3 lastStuckCheckPos;
    private float nextStuckCheckTime;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        agent.speed = patrouillenTempo;



        if (spieler == null && GameObject.FindGameObjectWithTag("Player") != null)
        {
            spieler = GameObject.FindGameObjectWithTag("Player").transform;
        }

        GeheZuZufaelligemPunkt();
    }


    void Update()
    {
        // Animation synchron zur Bewegung steuern
        bool laeuftGerade = agent.velocity.magnitude > 0.1f;
        animator.SetBool("isWalking", laeuftGerade);

        // Damit der Killer sich nicht durch den Link zwischen Außen- und Innenbereich teleportiert, wenn sie aus der Tür geht.
        if (agent.isOnOffMeshLink)
        {
            OffMeshLinkData daten = agent.currentOffMeshLinkData;
            VillaDoor linkDoor = TryOpenDoorForLink(daten);

            // Tür erst weit genug öffnen lassen, damit der Agent nicht im Collider stecken bleibt.
            if (linkDoor != null && !linkDoor.IsPassableForAgent)
                return;

            Vector3 zielPos = daten.endPos + Vector3.up * agent.baseOffset;
            transform.position = Vector3.MoveTowards(transform.position, zielPos, agent.speed * Time.deltaTime);

            if (Vector3.Distance(transform.position, zielPos) < 0.05f)
            {
                agent.CompleteOffMeshLink();
            }
            return;
        }

        TryOpenDoorAhead();
        HandleStuckDoors();

        PruefeSichtlinie();

        if (verfolgtSpieler || istAggressiv)
        {
            VerfolgeSpieler();
        }
        else
        {
            Patrouilliere();
        }
    }

    void PruefeSichtlinie()
    {
        if (spieler == null) return;

        siehtSpielerGerade = false;

        // 1. Distanz prüfen (auf unsere Augenhöhe gemessen)
        Vector3 augenPosition = transform.position + Vector3.up * 1.6f;
        Vector3 spielerZiel = spieler.position + Vector3.up * 1.2f;
        Vector3 richtungZumSpieler = spielerZiel - augenPosition;
        float distanz = richtungZumSpieler.magnitude;

        if (distanz <= sichtReichweite)
        {
            // 2. Blickwinkel prüfen
            float winkel = Vector3.Angle(transform.forward, richtungZumSpieler.normalized);
            if (winkel <= sichtWinkel * 0.5f)
            {
                // 3. Raycast prüfen (Ist eine Wand oder Tür dazwischen?)
                if (!Physics.Raycast(augenPosition, richtungZumSpieler.normalized, distanz, hindernisLayer))
                {
                    siehtSpielerGerade = true;
                    verfolgtSpieler = true;
                    verlustTimer = 0f;
                }
            }
        }
    }

    void VerfolgeSpieler()
    {
        agent.speed = verfolgungsTempo;
        agent.stoppingDistance = verfolgungsAbstand;
        agent.SetDestination(spieler.position);

        // Dreht sich im Stehen weiter zum Spieler um, falls sie direkt vor ihm steht
        if (agent.remainingDistance <= agent.stoppingDistance)
        {
            Vector3 blickRichtung = (spieler.position - transform.position).normalized;
            blickRichtung.y = 0; // Verhindert, dass sie sich nach oben/unten neigt
            if (blickRichtung != Vector3.zero)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(blickRichtung), Time.deltaTime * 5f);
            }
        }

        // Wenn kein Sichtkontakt mehr besteht, Timer hochzählen
        if (!siehtSpielerGerade && !istAggressiv)
        {
            verlustTimer += Time.deltaTime;
            if (verlustTimer >= zeitBisAufgabe)
            {
                // Verfolgung abbrechen und zum Startpunkt zurückkehren
                verfolgtSpieler = false;
                agent.speed = patrouillenTempo;
                agent.stoppingDistance = 0.2f;
                aktuellerPunkt = 0;
                if (wegpunkte.Length > 0)
                {
                    agent.SetDestination(wegpunkte[0].position);
                }
            }
        }
    }

    void Patrouilliere()
    {
        if (wegpunkte.Length == 0) return;

        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            warteTimer += Time.deltaTime;
            if (warteTimer >= warteZeit)
            {
                GeheZuZufaelligemPunkt();
                warteTimer = 0f;
            }
        }
    }

    void GeheZuZufaelligemPunkt(){

        if (wegpunkte.Length == 0) return;
        
        if (wegpunkte.Length > 1){

            int naechster = aktuellerPunkt;
            while (naechster == aktuellerPunkt){
                naechster = Random.Range(0, wegpunkte.Length);
            }
            aktuellerPunkt = naechster;
        }
        agent.SetDestination(wegpunkte[aktuellerPunkt].position);
        stuckTimer = 0f;
        lastStuckCheckPos = transform.position;
        }

    /// <summary>Erkennt blockierte Bewegung (z. B. eingesperrt im Raum) und öffnet erreichbare Türen in der Nähe.</summary>
    void HandleStuckDoors()
    {
        if (agent == null || agent.pathPending || agent.isOnOffMeshLink)
            return;

        bool wantsToMove = agent.hasPath && agent.remainingDistance > Mathf.Max(agent.stoppingDistance, 0.25f);
        if (!wantsToMove)
        {
            stuckTimer = 0f;
            lastStuckCheckPos = transform.position;
            return;
        }

        if (Time.time < nextStuckCheckTime)
            return;
        nextStuckCheckTime = Time.time + 0.2f;

        float moved = Vector3.Distance(transform.position, lastStuckCheckPos);
        bool blockedPath = agent.pathStatus != NavMeshPathStatus.PathComplete;
        bool barelyMoving = moved < 0.05f && agent.desiredVelocity.sqrMagnitude > 0.01f;

        if (blockedPath || barelyMoving)
            stuckTimer += 0.2f;
        else
            stuckTimer = 0f;

        lastStuckCheckPos = transform.position;
        if (stuckTimer < 0.6f)
            return;

        stuckTimer = 0f;
        OpenNearbyDoors();

        // Pfad neu berechnen, falls eine gerade geschlossene Tür den Weg blockiert hat.
        if (verfolgtSpieler || istAggressiv)
        {
            if (spieler != null)
                agent.SetDestination(spieler.position);
        }
        else if (wegpunkte.Length > 0)
        {
            agent.SetDestination(wegpunkte[aktuellerPunkt].position);
        }
    }

    void OpenNearbyDoors()
    {
        Vector3 center = transform.position + Vector3.up * 1.0f;
        Collider[] hits = Physics.OverlapSphere(center, 2.0f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            VillaDoor door = hits[i].GetComponentInParent<VillaDoor>();
            if (door != null)
                door.OpenForAI();
        }
    }

    /// <summary>Öffnet eine Tür, wenn der aktuelle OffMeshLink durch sie führt (z. B. Exit_Link).</summary>
    VillaDoor TryOpenDoorForLink(OffMeshLinkData data)
    {
        VillaDoor door = DoorForLink(data);
        if (door != null)
            door.OpenForAI();
        // Nur warten, wenn die Tür wirklich geöffnet wird.
        return (door != null && door.IsOpen) ? door : null;
    }

    /// <summary>Fallback für Jagd/Patrouille: Tür im nächsten Wegabschnitt öffnen, bevor der Agent dagegenläuft.</summary>
    void TryOpenDoorAhead()
    {
        if (agent == null)
            return;

        Vector3 source = transform.position + Vector3.up * 1.0f;
        Vector3 direction = agent.hasPath ? (agent.steeringTarget - transform.position) : agent.desiredVelocity;
        if (direction.sqrMagnitude < 0.0001f)
            direction = transform.forward;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return;

        float distance = Mathf.Clamp(direction.magnitude + 0.35f, 0.9f, 1.6f);
        if (Physics.Raycast(source, direction.normalized, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            VillaDoor door = hit.collider.GetComponentInParent<VillaDoor>();
            if (door != null)
                door.OpenForAI();
        }
    }

    static VillaDoor DoorForLink(OffMeshLinkData data)
    {
        // Unity 6 / AI Navigation: owner ist häufig der NavMeshLink.
        var owner = data.owner as Component;
        if (owner != null)
        {
            VillaDoor linked = owner.GetComponent<VillaDoorNavLink>()?.door;
            if (linked != null && linked.aiCanOpen && !linked.hideInteractionHint && linked.movement == VillaDoor.MovementType.Rotate)
                return linked;
        }

        // Generierter Link (z. B. NavMeshSurface-Link): Tür per Nähe zum Link-Mittelpunkt finden.
        Vector3 middle = (data.startPos + data.endPos) * 0.5f;
        float best = float.MaxValue;
        VillaDoor bestDoor = null;
        foreach (var door in Object.FindObjectsByType<VillaDoor>(FindObjectsSortMode.None))
        {
            if (!door || !door.aiCanOpen || door.hideInteractionHint || door.movement != VillaDoor.MovementType.Rotate || door.IsOpen)
                continue;
            float d = Vector3.Distance(door.transform.position, middle);
            if (d < best)
            {
                best = d;
                bestDoor = door;
            }
        }
        return best <= 2.0f ? bestDoor : null;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = siehtSpielerGerade ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 1.6f, sichtReichweite);

        Vector3 links = Quaternion.Euler(0, -sichtWinkel * 0.5f, 0) * transform.forward;
        Vector3 rechts = Quaternion.Euler(0, sichtWinkel * 0.5f, 0) * transform.forward;

        Gizmos.DrawLine(transform.position + Vector3.up * 1.6f, transform.position + Vector3.up * 1.6f + links * sichtReichweite);
        Gizmos.DrawLine(transform.position + Vector3.up * 1.6f, transform.position + Vector3.up * 1.6f + rechts * sichtReichweite);
    }

}
