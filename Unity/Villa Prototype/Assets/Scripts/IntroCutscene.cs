using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using FamiliarDread;

public class IntroCutscene : MonoBehaviour
{
    [Header("Haupt-Verknüpfungen")]
    
    // Unser Spieler
    public VillaExplorer spielerSteuerung; 
    // Die Spieler Camera
    public Transform spielerKamera;
    // Der Killer
    public KillerPatrol killerPatrol;
    public VillaPuzzleState story;
    // Schwarzes UI-Image mit CanvasGroup für den filmischen Übergang
    public CanvasGroup schwarzBlende;

    [Header("Positionen & Timing")]

    // Wo der Spieler während des Intros steht
    public Transform introStartPunktKind;
    // Wo der Killer am Anfang steht
    public Transform introStartPunktJess;
    // Wohin der Killer nach dem Zucken rennt (random punkt nicht empfehlenswert, sonst sprintet sie ggf über den Küchentisch)
    public Transform jessFluchtZiel;
    public float ruheZeitVorZuckung = 1.5f;
    public float dauerDerZuckung = 4.0f;

    // Variable für Zuck-Geräusche
    public AudioSource zuckungSound;

    [Header("Isaacs Flucht zur Treppe & Zimmer-Rückkehr")]
    // 1–2 Punkte vom Esstisch bis unten vor die Treppe
    public Transform[] sprintZurTreppePunkte;
    public float rennTempoKind = 5.0f;
    public float fadeDauer = 0.8f;
    [TextArea(2, 4)]
    public string zimmerGedanke = "Das ist nicht meine Mama... was soll ich nur tun?";

    private Animator killerAnimator;
    private NavMeshAgent killerAgent;
    private CharacterController charController;
    private Vector3 urspruenglicheZimmerPos;
    private Quaternion urspruenglicheZimmerRot;
    private bool cutsceneLaeuft = true;
    private Coroutine introRoutine;

    void Start()
    {
        if (killerPatrol != null)
        {
            killerAnimator = killerPatrol.GetComponent<Animator>();
            killerAgent = killerPatrol.GetComponent<NavMeshAgent>();
        }

        if (spielerSteuerung != null)
        {
            charController = spielerSteuerung.GetComponent<CharacterController>();
            // Merkt sich die bestehende Start Position oben im Kinderzimmer
            urspruenglicheZimmerPos = spielerSteuerung.transform.position;
            urspruenglicheZimmerRot = spielerSteuerung.transform.rotation;
        }

        // Stellt sicher, dass der Fadeout beim Start nicht sichtbar ist
        if (schwarzBlende != null)
        {
            schwarzBlende.alpha = 0f;
            schwarzBlende.gameObject.SetActive(true);
        }

        introRoutine = StartCoroutine(SpieleIntroSequenz());
    }

    void Update()
    {
        if (!cutsceneLaeuft) return;

        var k = Keyboard.current;
        // Überspringen jederzeit mit Leertaste möglich
        if (k != null && k.spaceKey.wasPressedThisFrame)
        {
            UeberspringeIntro();
        }
    }

    IEnumerator SpieleIntroSequenz()
    {
        // Steuerung & Killer KI pausieren
        if (spielerSteuerung != null) spielerSteuerung.enabled = false;
        if (killerPatrol != null) killerPatrol.enabled = false;

        // Spieler und Killer an ihre exakten Intro-Startpunkte setzen
        if (introStartPunktKind != null)
        {
            TeleportiereKind(introStartPunktKind.position, introStartPunktKind.rotation);
        }

        if (introStartPunktJess != null && killerAgent != null)
        {
            killerAgent.Warp(introStartPunktJess.position);
            killerPatrol.transform.rotation = introStartPunktJess.rotation;
        }

        if (story != null && story.ui != null)
        {
            story.ui.ShowToast("Mama...?   [ Leertaste: Überspringen ]");
        }

        // Kamera auf den Killer richten
        if (spielerKamera != null && killerPatrol != null)
        {
            Vector3 blickZiel = killerPatrol.transform.position + Vector3.up * 1.4f;
            spielerKamera.LookAt(blickZiel);
        }

        yield return new WaitForSeconds(ruheZeitVorZuckung);

        // Twitch Effekt vom Killer
        if (killerAnimator != null) killerAnimator.SetTrigger("TriggerTwitch");
        if (zuckungSound != null) zuckungSound.Play();

        yield return new WaitForSeconds(dauerDerZuckung);

        // Logik fürs Wegrennen nach dem Zucken
        if (jessFluchtZiel != null && killerAgent != null)
        {
            killerAgent.speed = 3.6f;
            killerAgent.SetDestination(jessFluchtZiel.position);
            if (killerAnimator != null) killerAnimator.SetBool("isWalking", true);
        }

        // Kurze Pause, dann rennt Isaac zur Treppe
        yield return new WaitForSeconds(0.5f);

        if (sprintZurTreppePunkte != null && sprintZurTreppePunkte.Length > 0 && spielerSteuerung != null)
        {
            if (charController != null) charController.enabled = false;

            for (int i = 0; i < sprintZurTreppePunkte.Length; i++)
            {
                Transform ziel = sprintZurTreppePunkte[i];
                if (ziel == null) continue;

                while (Vector3.Distance(spielerSteuerung.transform.position, ziel.position) > 0.15f)
                {
                    spielerSteuerung.transform.position = Vector3.MoveTowards(
                        spielerSteuerung.transform.position,
                        ziel.position,
                        rennTempoKind * Time.deltaTime
                    );

                    Vector3 blickRichtung = (ziel.position - spielerSteuerung.transform.position);
                    blickRichtung.y = 0f;
                    if (blickRichtung != Vector3.zero)
                    {
                        spielerSteuerung.transform.rotation = Quaternion.Slerp(
                            spielerSteuerung.transform.rotation,
                            Quaternion.LookRotation(blickRichtung),
                            Time.deltaTime * 8f
                        );
                    }

                    if (spielerKamera != null)
                    {
                        spielerKamera.localRotation = Quaternion.Slerp(
                            spielerKamera.localRotation,
                            Quaternion.identity,
                            Time.deltaTime * 6f
                        );
                    }

                    yield return null;
                }
            }
        }

        // Sanfter Fade-Out zu Schwarz unten an der Treppe
        yield return StartCoroutine(FadeBildschirm(0f, 1f, fadeDauer));

        // Im Dunkeln: Isaac zurück an seine ursprüngliche Kinderzimmer-Position setzen
        TeleportiereKind(urspruenglicheZimmerPos, urspruenglicheZimmerRot);
        if (spielerKamera != null) spielerKamera.localRotation = Quaternion.identity;

        yield return new WaitForSeconds(0.4f);

        // Spiel startet oben im Zimmer & Bildschirm blendet wieder auf
        BeendeIntro(true);
        yield return StartCoroutine(FadeBildschirm(1f, 0f, fadeDauer));
    }

    IEnumerator FadeBildschirm(float startAlpha, float zielAlpha, float dauer)
    {
        if (schwarzBlende == null) yield break;

        float vergangeneZeit = 0f;
        while (vergangeneZeit < dauer)
        {
            vergangeneZeit += Time.deltaTime;
            schwarzBlende.alpha = Mathf.Lerp(startAlpha, zielAlpha, vergangeneZeit / dauer);
            yield return null;
        }
        schwarzBlende.alpha = zielAlpha;
    }

    void UeberspringeIntro()
    {
        if (introRoutine != null) StopCoroutine(introRoutine);

        // Bei Skip den Killer direkt ins Nebenzimmer teleportieren und Isaac zurück ins Kinderzimmer setzen
        if (jessFluchtZiel != null && killerAgent != null)
        {
            killerAgent.Warp(jessFluchtZiel.position);
        }

        TeleportiereKind(urspruenglicheZimmerPos, urspruenglicheZimmerRot);
        if (spielerKamera != null) spielerKamera.localRotation = Quaternion.identity;
        if (schwarzBlende != null) schwarzBlende.alpha = 0f;

        BeendeIntro(true);
    }

    void TeleportiereKind(Vector3 pos, Quaternion rot)
    {
        if (spielerSteuerung == null) return;

        if (charController != null) charController.enabled = false;
        spielerSteuerung.transform.position = pos;
        spielerSteuerung.transform.rotation = rot;
        if (charController != null) charController.enabled = true;
    }

    void BeendeIntro(bool zeigeZimmerGedanke)
    {
        cutsceneLaeuft = false;

        // Spieler-Steuerung und Killer Patrouille wieder einschalten
        if (charController != null) charController.enabled = true;
        if (spielerSteuerung != null) spielerSteuerung.enabled = true;
        if (killerPatrol != null) killerPatrol.enabled = true;

        if (zeigeZimmerGedanke && story != null && story.ui != null && !string.IsNullOrWhiteSpace(zimmerGedanke))
        {
            story.ui.ShowToast(zimmerGedanke);
        }

        // Mauszeiger wieder für die Steuerung sperren
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
