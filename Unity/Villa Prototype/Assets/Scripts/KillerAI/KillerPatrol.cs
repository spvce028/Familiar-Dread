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


    [Header("Status")]
    public bool siehtSpielerGerade = false;
    public bool verfolgtSpieler = false;

    [Header("Geduld & Präsenz")]
    [Range(0f, 1f)] public float geduld = 1f;
    [Tooltip("Die Bar erscheint erst, wenn Jess unruhig wird.")] [Range(0f, 1f)] public float geduldBarAnzeigeAb = .9f;
    public float geduldSichtVerlust = .10f;
    public float geduldLichtBonus = .06f;
    public float geduldNahbereich = .04f;
    public float naeheRadius = 4f;
    public float geduldErholung = .03f;
    public float geduldErholungVersteckt = .06f;
    public float sicherheitsAbstand = 6f;
    public float stufeMittelAb = .65f;
    public float stufeLowAb = .30f;
    public float beobachtungsDauer = 1.6f;
    public float stalkTempo = 2.3f;
    public float stalkAbstand = 1.2f;
    public float suchDauer = 2.5f;
    public float kurzKommenAbstand = .9f;
    public float kurzKommenHaltDauer = 1.2f;
    public float kurzKommenWegDauer = 3.5f;
    public float kurzKommenRueckzug = 2.5f;
    public float kurzKommenCooldown = 7f;
    public float geduldNachKurzKommen = .45f;

    [Header("Fortschritt & tödliche Geduld")]
    [Tooltip("E-Mail gelesen, Kassette angehört, UV-Upgrade, Haustürschlüssel.")]
    public VillaPuzzleState story;
    public KillerKeyInventory spielerInventar;
    public ExitEscalation eskalation;
    [Tooltip("Anfangs senkt Sichtkontakt die Geduld höchstens um diesen Anteil (0.75 = maximal 25 % Abzug).")]
    [Range(0f, 1f)] public float anfangsBoden = .75f;
    [Tooltip("Anzahl Fortschrittsschritte, ab denen die Bar leer werden und bei Kontakt töten darf.")]
    public int toedlichAbSchritten = 3;
    public float toedlicherKontaktAbstand = 1.15f;

    public enum GeduldStufe { Hoch, Mittel, Low }
    public GeduldStufe AktuelleStufe { get; private set; }
    public float Geduld { get { return geduld; } }
    public int FortschrittsSchritte { get; private set; }
    public bool ToedlicheGeduldAktiv { get { return !istAggressiv && toedlichAbSchritten > 0 && FortschrittsSchritte >= toedlichAbSchritten; } }
    public bool ZeigeGeduld { get { return geduld < geduldBarAnzeigeAb && !istAggressiv; } }
    public bool KurzKommenAktiv { get { return kurzPhase != KurzKommenPhase.Keine; } }

    enum KurzKommenPhase { Keine, Hin, Halten, Zurueck }
    KurzKommenPhase kurzPhase = KurzKommenPhase.Keine;
    float kurzTimer;
    float kurzCooldown;
    float beobachtungsTimer;
    Vector3 letzteGesehenePosition;
    bool hatLetztePosition;
    float suchTimer;
    VillaExplorer spielerExplorer;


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
        geduld = Mathf.Clamp01(geduld);
        AktuelleStufe = StufeFuer(geduld);
        kurzPhase = KurzKommenPhase.Keine;
        kurzCooldown = 0f;

        if (!eskalation) eskalation = GetComponent<ExitEscalation>();
        if (!story) story = FindAnyObjectByType<VillaPuzzleState>();
        if (spieler == null && GameObject.FindGameObjectWithTag("Player") != null)
        {
            spieler = GameObject.FindGameObjectWithTag("Player").transform;
        }
        if (spieler)
        {
            spielerExplorer = spieler.GetComponent<VillaExplorer>();
            if (!spielerInventar) spielerInventar = spieler.GetComponent<KillerKeyInventory>();
        }
        if (!spielerInventar) spielerInventar = FindAnyObjectByType<KillerKeyInventory>();
        AktualisiereFortschritt();
        geduld = Mathf.Clamp(geduld, GeduldBoden(), 1f);
        AktuelleStufe = StufeFuer(geduld);

        GeheZuZufaelligemPunkt();
    }


    void Update()
    {
        // Animation synchron zur Bewegung steuern
        bool laeuftGerade = agent.velocity.magnitude > 0.1f;
        animator.SetBool("isWalking", laeuftGerade);

        PruefeSichtlinie();
        AktualisiereFortschritt();
        AktualisiereGeduld();
        if (PruefeGeduldTod()) return;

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

        if (istAggressiv)
        {
            VerfolgeSpieler();
            return;
        }

        if (kurzPhase != KurzKommenPhase.Keine)
        {
            AktualisiereKurzKommen();
            return;
        }

        switch (AktuelleStufe)
        {
            case GeduldStufe.Low:
                if (siehtSpielerGerade && (kurzCooldown <= 0f || (ToedlicheGeduldAktiv && geduld <= 0f)))
                    StarteKurzKommen();
                else
                    StalkeSpieler();
                break;
            case GeduldStufe.Mittel:
                StalkeSpieler();
                break;
            default:
                BeobachteOderPatrouilliere();
                break;
        }
    }

    GeduldStufe StufeFuer(float wert)
    {
        if (wert <= stufeLowAb) return GeduldStufe.Low;
        if (wert <= stufeMittelAb) return GeduldStufe.Mittel;
        return GeduldStufe.Hoch;
    }

    /// <summary>Zählt die erreichten Story-Meilensteine für die Geduld-Schwelle.</summary>
    void AktualisiereFortschritt()
    {
        int schritte = 0;
        if (story && story.MailRead) schritte++;
        if (story && story.TapePlayed) schritte++;
        if (spielerExplorer && spielerExplorer.uvUnlocked) schritte++;
        if (spielerInventar && spielerInventar.hatSchluessel) schritte++;
        FortschrittsSchritte = schritte;
    }

    /// <summary>Untergrenze der Geduld: anfangs max. 25 % Abzug, mit Fortschritt bis 0.</summary>
    float GeduldBoden()
    {
        if (ToedlicheGeduldAktiv) return 0f;
        float anteil = toedlichAbSchritten > 0
            ? Mathf.Clamp01((float)FortschrittsSchritte / toedlichAbSchritten)
            : 1f;
        return Mathf.Lerp(Mathf.Clamp01(anfangsBoden), 0f, anteil);
    }

    /// <summary>Leere Geduld + Sichtkontakt + Nähe beenden das Spiel, sobald genug Fortschritt da ist.</summary>
    bool PruefeGeduldTod()
    {
        if (!ToedlicheGeduldAktiv || geduld > 0f || !siehtSpielerGerade || !spieler ||
            !eskalation || eskalation.IsGameOver)
            return false;
        if (Vector3.Distance(transform.position, spieler.position) > toedlicherKontaktAbstand)
            return false;
        eskalation.LoeseGameOverAus();
        return true;
    }

    /// <summary>Erlaubt anderen Systemen (Türen, Interaktionen), die Geduld punktuell zu senken.</summary>
    public void GeduldSenken(float betrag)
    {
        if (istAggressiv || betrag <= 0f) return;
        geduld = Mathf.Clamp(geduld - betrag, GeduldBoden(), 1f);
        AktuelleStufe = StufeFuer(geduld);
    }

    void AktualisiereGeduld()
    {
        if (istAggressiv)
        {
            geduld = 0f;
            AktuelleStufe = GeduldStufe.Low;
            kurzPhase = KurzKommenPhase.Keine;
            return;
        }
        if (kurzCooldown > 0f)
            kurzCooldown -= Time.deltaTime;
        if (kurzPhase != KurzKommenPhase.Keine)
            return;

        if (!spielerExplorer && spieler)
            spielerExplorer = spieler.GetComponent<VillaExplorer>();

        bool lichtAn = spielerExplorer && spielerExplorer.IsFlashlightOn;
        float distanz = spieler ? Vector3.Distance(transform.position, spieler.position) : float.MaxValue;
        float aenderung = 0f;

        if (siehtSpielerGerade)
            aenderung -= geduldSichtVerlust + (lichtAn ? geduldLichtBonus : 0f);
        if (distanz <= naeheRadius)
            aenderung -= geduldNahbereich;

        if (aenderung >= 0f)
            aenderung = (!siehtSpielerGerade && distanz > sicherheitsAbstand && !lichtAn)
                ? geduldErholungVersteckt : geduldErholung;

        geduld = Mathf.Clamp(geduld + aenderung * Time.deltaTime, GeduldBoden(), 1f);
        AktuelleStufe = StufeFuer(geduld);
    }

    void DreheZuSpieler()
    {
        if (!spieler) return;
        Vector3 richtung = spieler.position - transform.position;
        richtung.y = 0f;
        if (richtung.sqrMagnitude > .0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(richtung), Time.deltaTime * 5f);
    }

    /// <summary>Hohe Geduld: kurz stehen bleiben und anstarren, dann weiter patrouillieren.</summary>
    void BeobachteOderPatrouilliere()
    {
        if (siehtSpielerGerade && spieler)
        {
            if (beobachtungsTimer <= 0f)
            {
                beobachtungsTimer = beobachtungsDauer;
                animator.SetTrigger("TriggerTwitch");
            }
            beobachtungsTimer -= Time.deltaTime;
            agent.ResetPath();
            DreheZuSpieler();
            verfolgtSpieler = false;
            return;
        }
        beobachtungsTimer = 0f;
        verfolgtSpieler = false;
        Patrouilliere();
    }

    /// <summary>Mittlere Geduld: ruhiges Stalking mit kurzer Suche am letzten gesehenen Punkt.</summary>
    void StalkeSpieler()
    {
        agent.speed = stalkTempo;
        agent.stoppingDistance = stalkAbstand;

        if (siehtSpielerGerade && spieler)
        {
            letzteGesehenePosition = spieler.position;
            hatLetztePosition = true;
            suchTimer = suchDauer;
            agent.SetDestination(spieler.position);
            verfolgtSpieler = true;
        }
        else if (hatLetztePosition && suchTimer > 0f)
        {
            suchTimer -= Time.deltaTime;
            agent.SetDestination(letzteGesehenePosition);
            verfolgtSpieler = true;
            if (agent.remainingDistance <= .4f) suchTimer = 0f;
        }
        else
        {
            hatLetztePosition = false;
            suchTimer = 0f;
            verfolgtSpieler = false;
            agent.speed = patrouillenTempo;
            agent.stoppingDistance = .2f;
            Patrouilliere();
            return;
        }

        if (agent.remainingDistance <= agent.stoppingDistance)
            DreheZuSpieler();
    }

    /// <summary>Low-Geduld: bei Sichtkontakt kurz direkt zum Spieler kommen, dann zurückziehen.</summary>
    void StarteKurzKommen()
    {
        kurzPhase = KurzKommenPhase.Hin;
        kurzTimer = kurzKommenWegDauer;
        kurzCooldown = kurzKommenCooldown;
        // Bei tödlich leerer Geduld darf sie nicht wieder auffüllen, bevor sie zugreift.
        if (!ToedlicheGeduldAktiv || geduld > 0f)
            geduld = Mathf.Clamp(Mathf.Max(geduld, geduldNachKurzKommen), GeduldBoden(), 1f);
        AktuelleStufe = StufeFuer(geduld);
        verfolgtSpieler = true;
        hatLetztePosition = false;
        suchTimer = 0f;
        beobachtungsTimer = 0f;
        animator.SetTrigger("TriggerTwitch");
        agent.speed = verfolgungsTempo;
        agent.stoppingDistance = kurzKommenAbstand;
        if (spieler)
            agent.SetDestination(spieler.position);
    }

    void AktualisiereKurzKommen()
    {
        if (!spieler)
        {
            BeendeKurzKommen();
            return;
        }
        kurzTimer -= Time.deltaTime;

        switch (kurzPhase)
        {
            case KurzKommenPhase.Hin:
                agent.speed = verfolgungsTempo;
                agent.stoppingDistance = kurzKommenAbstand;
                agent.SetDestination(spieler.position);
                if (agent.remainingDistance <= kurzKommenAbstand + .25f)
                {
                    kurzPhase = KurzKommenPhase.Halten;
                    kurzTimer = kurzKommenHaltDauer;
                    agent.ResetPath();
                }
                else if (kurzTimer <= 0f)
                    StarteKurzKommenRueckzug();
                break;

            case KurzKommenPhase.Halten:
                agent.ResetPath();
                DreheZuSpieler();
                if (kurzTimer <= 0f)
                    StarteKurzKommenRueckzug();
                break;

            case KurzKommenPhase.Zurueck:
                if (kurzTimer <= 0f || (!agent.pathPending && agent.remainingDistance <= .35f))
                    BeendeKurzKommen();
                break;
        }
    }

    void StarteKurzKommenRueckzug()
    {
        kurzPhase = KurzKommenPhase.Zurueck;
        kurzTimer = 2f;
        agent.speed = patrouillenTempo;
        agent.stoppingDistance = .2f;
        Vector3 weg = transform.position - spieler.position;
        weg.y = 0f;
        if (weg.sqrMagnitude > .001f &&
            NavMesh.SamplePosition(transform.position + weg.normalized * kurzKommenRueckzug, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);
        else
            BeendeKurzKommen();
    }

    void BeendeKurzKommen()
    {
        kurzPhase = KurzKommenPhase.Keine;
        kurzTimer = 0f;
        verfolgtSpieler = false;
        agent.speed = patrouillenTempo;
        agent.stoppingDistance = .2f;
        Patrouilliere();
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
        if (istAggressiv || (verfolgtSpieler && AktuelleStufe != GeduldStufe.Hoch && kurzPhase != KurzKommenPhase.Zurueck))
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
