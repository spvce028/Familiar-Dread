using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FamiliarDread
{

    /// <summary>Steuert die Spielfigur, Kamera, Taschenlampe sowie Türen, Luke und Leiter.</summary>
    /// <remarks>Die Bewegung läuft auch beim Klettern über den CharacterController, damit Kollisionen erhalten bleiben.</remarks>
    [RequireComponent(typeof(CharacterController))]
    public class VillaExplorer : MonoBehaviour
    {
        // Im Inspector die Spielerkamera zuweisen. climbSpeed ist die Klettergeschwindigkeit in Metern pro Sekunde.
        public Camera view;

        [Tooltip("Schrift für Interaktionshinweise und kurze Meldungen.")]
        public Font hintFont;
        public VillaSharpText sharpText;
        public float climbSpeed = 1.5f;

        [Header("Springen")]
        [Tooltip("Maximale Sprunghöhe in Metern. Absichtlich niedrig gehalten.")]
        public float jumpHeight = 0.5f;

        /// <summary>Wird erst durch das Aufnehmen der Taschenlampe freigeschaltet; kein dauerhafter Spielstand.</summary>
        public bool HasFlashlight { get; private set; }

        /// <summary>Wird erst durch das Durchführen des UV-Upgrades im Werkraum freigeschaltet.</summary>
        [Tooltip("Wird im Erdgeschoss-Werkraum durch das UV-Upgrade auf true gesetzt.")]
        public bool uvUnlocked;

        [Header("Taschenlampe")]
        [Tooltip("Normale Lichtfarbe der Taschenlampe.")]
        public Color normalLightColor = Color.white;
        [Tooltip("Leicht blaues UV-Licht für spätere geheime Spuren.")]
        public Color uvLightColor = new Color(.35f, .45f, 1f, 1f);

        Light flashlightLight;
        bool uvMode;

        /// <summary>True, wenn die Taschenlampe eingeschaltet ist.</summary>
        public bool IsFlashlightOn { get { return flashlightLight && flashlightLight.enabled; } }

        /// <summary>True, wenn die Taschenlampe eingeschaltet ist und aktuell UV-Licht abstrahlt.</summary>
        public bool IsUVLightOn { get { return uvMode && flashlightLight && flashlightLight.enabled; } }

        /// <summary>Freischaltstatus des UV-Lichts nach dem Werkraum-Upgrade.</summary>
        public bool unlocked { get { return uvUnlocked; } }
        public bool UVFlashlightUnlocked { get { return unlocked; } }

        /// <summary>Der UV-Filter liegt von Anfang an im Inventar; das Freischalten erfolgt erst im Werkraum.</summary>
        public bool HasUVUpgrade { get { return inventory && inventory.Contains("uv_upgrade"); } }

        [Header("Rätsel-Oberfläche")]
        public VillaPuzzleUI puzzleUI;
        public VillaInventory inventory;

        [Header("Killer-Präsenz")]
        [Tooltip("Zeigt die Geduldsbar, sobald Jess unruhig wird. Ohne Zuweisung wird sie automatisch gefunden.")]
        public KillerPatrol killer;

        [Header("Interaktions-Highlight")]
        public bool highlightInteractions = true;
        public Color interactionHighlightColor = new Color(1, .8f, .35f, 1);

        // Nur die Darstellung des anvisierten Objekts ändern, niemals sein gemeinsam genutztes Material.
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        readonly List<HighlightState> highlightedRenderers = new List<HighlightState>();
        Transform highlightedTarget;
        Color appliedHighlightColor;

        class HighlightState
        {
            public Renderer renderer;
            public int materialIndex;
            public MaterialPropertyBlock originalProperties;
        }

        // pitch: vertikaler Blickwinkel; fall: vertikale Geschwindigkeit; cooldown: kurze Sperre nach dem Verlassen eines Leiterendes.
        const float Gravity = 20f;
        float pitch, fall, cooldown;
        bool jumpQueued;
        CharacterController body;
        VillaLadder activeLadder;

        // Zwei Übergänge: oben zur Leiter ausrichten bzw. nach dem Aufstieg auf den Dachboden gehen.
        bool enteringFromTop, steppingOff;

        // Kurz eingeblendete Rückmeldung, wenn die Luke durch die Spielfigur blockiert ist.
        string message;
        float messageUntil;

        /// <summary>Gibt an, ob die Figur aktuell an einer Leiter hängt.</summary>
        public bool IsClimbing
        {
            get
            {
                return activeLadder != null;
            }
        }

        // CharacterController holen und die Maus für die Ego-Steuerung einfangen.
        void Start()
        {
            body = GetComponent<CharacterController>();
            if (!killer) killer = FindAnyObjectByType<KillerPatrol>();
            HasFlashlight = false;
            uvUnlocked = false;
            uvMode = false;
            flashlightLight = view ? view.GetComponentInChildren<Light>(true) : null;
            if (flashlightLight)
            {
                flashlightLight.enabled = false;
                flashlightLight.color = normalLightColor;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Schaltet den Besitz frei. Mehrfaches Aufnehmen wird abgefangen.</summary>
        public bool CollectFlashlight()
        {
            if (HasFlashlight)
                return false;
            HasFlashlight = true;
            if (inventory)
                inventory.AddItem("flashlight");
            return true;
        }

        /// <summary>Nimmt den blauen Würfel aus der Garage auf und legt ihn ins Inventar.</summary>
        public bool CollectUVFilter()
        {
            if (!inventory)
                return false;
            inventory.AddItem("uv_upgrade");
            return inventory.Contains("uv_upgrade");
        }

        /// <summary>Führt das UV-Upgrade an der Werkbank aus. Der Filter muss dafür im Inventar liegen.</summary>
        public bool PerformUVUpgrade()
        {
            if (uvUnlocked) return false;
            if (!HasFlashlight || !HasUVUpgrade)
            {
                if (puzzleUI) puzzleUI.ShowToast("Für das Upgrade benötige ich Taschenlampe und UV-Filter.");
                return false;
            }
            if (!inventory.RemoveItem("uv_upgrade")) return false;
            uvUnlocked = true;
            if (puzzleUI)
                puzzleUI.ShowToast("UV-Upgrade durchgeführt, mit V die Lichtfarbe wechseln");
            return true;
        }

        /// <summary>Schaltet ausschließlich die bereits aufgenommene Taschenlampe um.</summary>
        public bool ToggleFlashlight()
        {
            if (!HasFlashlight || !view)
                return false;
            if (!flashlightLight)
                flashlightLight = view.GetComponentInChildren<Light>(true);
            if (!flashlightLight)
                return false;
            flashlightLight.enabled = !flashlightLight.enabled;
            return true;
        }

        /// <summary>Wechselt zwischen weißem Licht und dem freigeschalteten UV-Licht (Taste V).</summary>
        public bool ToggleFlashlightColor()
        {
            if (!HasFlashlight || !uvUnlocked || !view)
                return false;
            if (!flashlightLight)
                flashlightLight = view.GetComponentInChildren<Light>(true);
            if (!flashlightLight)
                return false;

            uvMode = !uvMode;
            flashlightLight.color = uvMode ? uvLightColor : normalLightColor;
            if (puzzleUI)
                puzzleUI.ShowToast(uvMode ? "UV-Licht aktiv" : "Normales Licht aktiv");
            return true;
        }


        // Eingaben des neuen Unity Input Systems lesen. Bei freigegebener Maus pausiert diese Steuerung.
        void Update()
        {
            if (inventory && inventory.BlocksPlayerInput)
                return;
            if (puzzleUI && puzzleUI.BlocksPlayerInput)
                return;

            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null || m == null)
                return;
            if (k.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (m.rightButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
                return;

            // Horizontal dreht sich die Figur, vertikal nur die Kamera. Der Blick bleibt auch beim Klettern steuerbar.
            Vector2 look = m.delta.ReadValue() * .09f;
            transform.Rotate(0, look.x, 0);
            pitch = Mathf.Clamp(pitch - look.y, -85, 85);
            view.transform.localEulerAngles = new Vector3(pitch, 0, 0);

            // E bedient Türen, Luke und Kassettenrekorder unabhängig davon, ob die Figur gerade klettert.
            if (k.eKey.wasPressedThisFrame)
                Interact();

            // X = seitwärts, Y = vorwärts/rückwärts. Diagonale Bewegung wird in StepMovement begrenzt.
            var input = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            if (k.spaceKey.wasPressedThisFrame)
                jumpQueued = true;
            StepMovement(input, Time.deltaTime, k.leftShiftKey.isPressed ? 5 : 3);

            // F funktioniert erst, nachdem die Taschenlampe gefunden und aufgenommen wurde.
            if (k.fKey.wasPressedThisFrame)
                ToggleFlashlight();

            // V wechselt die Lichtfarbe, sobald der UV-Filter im Inventar liegt.
            if (k.vKey.wasPressedThisFrame)
                ToggleFlashlightColor();

            // Um Screenshots im Game-Modus aufzunehmen
            if (k.f12Key.wasPressedThisFrame)
            {
                string filename = $"Screenshot_{System.DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";
                ScreenCapture.CaptureScreenshot(filename);
                Debug.Log($"Screenshot gespeichert: {filename}");
            }
        }

        // Nach Bewegung und Türanimation prüfen, damit die Hervorhebung zum aktuellen Blick passt.
        void LateUpdate()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                ClearInteractionHighlight();
                return;
            }

            UpdateInteractionHighlight();
        }

        /// <summary>Hebt das mit E erreichbare Blickziel hervor; Geheimtüren bleiben unmarkiert.</summary>
        void UpdateInteractionHighlight()
        {
            Transform target = null;
            float highlightStrength = .30f;
            VillaDoor door;
            VillaLadder hatch;
            VillaCassettePlayer cassette;
            VillaLightSwitch lightSwitch;
            VillaPuzzleObject puzzleObject;
            VillaWorldInteractable worldObject;
            if (highlightInteractions && Target(out door, out hatch, out cassette, out lightSwitch, out puzzleObject, out worldObject))
            {
                if (worldObject)
                {
                    target = worldObject.transform;
                    highlightStrength = worldObject.highlightStrength;
                }
                else if (door && door.ShouldShowHint(this))
                    target = door.transform;
                else if (hatch)
                    target = hatch.hatchPivot; // Nur den beweglichen Deckel markieren, nicht die ganze Leiter.
                else if (cassette)
                    target = cassette.transform;
                else if (lightSwitch)
                    target = lightSwitch.transform;
                else if (puzzleObject)
                {
                    target = puzzleObject.transform;
                    highlightStrength = puzzleObject.highlightStrength;
                }
            }

            // Renderer und Ausgangswerte nur bei einem Ziel- oder Farbwechsel neu erfassen.
            if (target == highlightedTarget && appliedHighlightColor == interactionHighlightColor)
                return;

            ClearInteractionHighlight();
            if (!target)
                return;

            highlightedTarget = target;
            appliedHighlightColor = interactionHighlightColor;
            foreach (var renderer in target.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !material.HasProperty(BaseColorId))
                        continue;

                    // Vorhandene individuelle Renderer-Einstellungen nachher exakt wiederherstellen.
                    var original = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(original, i);
                    var highlighted = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(highlighted, i);
                    if (highlighted.isEmpty)
                        renderer.GetPropertyBlock(highlighted);

                    Color originalColor = highlighted.HasColor(BaseColorId)
                        ? highlighted.GetColor(BaseColorId) : material.GetColor(BaseColorId);
                    // Rätselobjekte können bei Bedarf deutlicher hervorgehoben werden.
                    Color tint = Color.Lerp(originalColor, interactionHighlightColor, highlightStrength);
                    tint.a = originalColor.a; // Transparenz des Materials erhalten.
                    highlighted.SetColor(BaseColorId, tint);
                    renderer.SetPropertyBlock(highlighted, i);
                    highlightedRenderers.Add(new HighlightState
                    {
                        renderer = renderer,
                        materialIndex = i,
                        originalProperties = original
                    });
                }
            }
        }

        /// <summary>Entfernt das Highlight bei Zielwechsel, Reichweitenverlust oder deaktivierter Steuerung.</summary>
        void ClearInteractionHighlight()
        {
            foreach (var state in highlightedRenderers)
                if (state.renderer)
                    state.renderer.SetPropertyBlock(state.originalProperties.isEmpty ? null : state.originalProperties,
                        state.materialIndex);

            highlightedRenderers.Clear();
            highlightedTarget = null;
        }

        /// <summary>Führt einen Bewegungsschritt mit Lauf- oder Leitersteuerung aus.</summary>
        /// <param name="input">Lokale Bewegungsachsen: X seitwärts, Y vorwärts/rückwärts.</param>
        /// <param name="dt">Vergangene Zeit in Sekunden; große Zeitschritte werden begrenzt.</param>
        /// <param name="walkSpeed">Gehgeschwindigkeit in Metern pro Sekunde.</param>
        public void StepMovement(Vector2 input, float dt, float walkSpeed = 3)
        {
            if (!body)
                body = GetComponent<CharacterController>();
            if (!body.enabled || !view)
                return;

            dt = Mathf.Clamp(dt, 0, .1f);
            cooldown = Mathf.Max(0, cooldown - dt);

            // Außerhalb der Leiter gelten die normalen, körperbezogenen Bewegungsachsen.
            Vector3 movement = Vector3.ClampMagnitude(
                transform.right * input.x + transform.forward * input.y, 1);

            // Zum Einstieg unten W, oben S drücken. Blick- und Körperausrichtung sind dafür egal.
            if (!activeLadder && cooldown <= 0 && Mathf.Abs(input.y) > .1f)
            {
                foreach (var ladder in VillaLadder.Active)
                {
                    bool fromTop;
                    if (ladder && ladder.CanGrab(transform.position, input.y, out fromTop))
                    {
                        activeLadder = ladder;
                        enteringFromTop = fromTop;
                        steppingOff = false;
                        fall = 0;
                        break;
                    }
                }
            }

            if (activeLadder)
            {
                // Die Figur bleibt bis zu einem Leiterende gebunden. A/D werden vollständig ignoriert.
                // Ohne W/S hält sie ihre Position; die Kamera darf sich weiterhin frei drehen.
                jumpQueued = false;
                fall = 0;
                if (Mathf.Abs(input.y) <= .1f)
                    return;

                var ladder = activeLadder;
                float bottom = ladder.lowerExit.position.y;
                float top = ladder.upperExit.position.y;
                float directionY = Mathf.Sign(input.y); // W positiv = hoch, S negativ = runter.

                Vector3 target = ladder.lowerClimb.position;
                target.y = transform.position.y;
                Vector3 correction = Vector3.ClampMagnitude(target - transform.position, 3 * dt);

                // Ein Richtungswechsel beim oberen Ausstieg führt zuerst zurück über die Leiter.
                // So sinkt die Figur nicht neben der Öffnung gegen die Dachbodenplatte.
                if (steppingOff && directionY < 0)
                {
                    steppingOff = false;
                    enteringFromTop = true;
                }

                // Oben erst über der Leiter ausrichten und danach abwärts klettern.
                if (enteringFromTop)
                {
                    body.Move(correction);
                    Vector3 remaining = target - transform.position;
                    remaining.y = 0;
                    if (remaining.magnitude < .06f)
                        enteringFromTop = false;
                    return;
                }

                if (steppingOff)
                {
                    // W bewegt entlang des festen Austrittswegs, unabhängig vom Kamerablick.
                    // Bis hinter den Rahmen bleibt die Schwerkraft aus, damit niemand zurückfällt.
                    Vector3 exit = ladder.upperExit.position;
                    exit.y = transform.position.y;
                    body.Move(Vector3.ClampMagnitude(exit - transform.position, 3 * dt));

                    Vector3 remaining = exit - transform.position;
                    remaining.y = 0;
                    if (remaining.magnitude <= .12f)
                    {
                        ReleaseLadder();
                        fall = -2;
                    }
                    return;
                }

                float nextY = Mathf.Clamp(
                    transform.position.y + directionY * climbSpeed * dt, bottom, top);

                // Kollisionen bleiben aktiv: Eine geschlossene Luke stoppt den Aufstieg weiterhin.
                body.Move(correction + Vector3.up * (nextY - transform.position.y));

                if (directionY > 0 && transform.position.y >= top - .035f)
                    steppingOff = true;

                // Nur am unteren Ende oder nach dem vollständigen oberen Ausstieg wieder freigeben.
                if (directionY < 0 && transform.position.y <= bottom + .04f)
                {
                    ReleaseLadder();
                    fall = -2;
                }
                return;
            }

            // Normales Gehen: Am Boden startet Leertaste einen niedrigen Sprung,
            // ansonsten sorgt die Schwerkraft (20 m/s²) für das Fallen.
            if (body.isGrounded)
            {
                if (jumpQueued)
                {
                    // v = sqrt(2 * g * h): h ist die im Inspector eingestellte Sprunghöhe.
                    fall = Mathf.Sqrt(2f * Gravity * Mathf.Max(0f, jumpHeight));
                    jumpQueued = false;
                }
                else
                {
                    fall = -2;
                }
            }
            else
            {
                fall -= Gravity * dt;
                jumpQueued = false;
            }

            body.Move((movement * walkSpeed + Vector3.up * fall) * dt);
        }

        // Die kurze Sperre verhindert ein sofortiges erneutes Greifen nach dem Ausstieg an einem Leiterende.
        void ReleaseLadder()
        {
            activeLadder = null;
            enteringFromTop = false;
            steppingOff = false;
            cooldown = .3f;
            fall = 0;
        }

        /// <summary>Sucht im Kamerablick bis zu zwei Meter weit nach Tür, Luke oder Kassettenrekorder.</summary>
        bool Target(out VillaDoor door, out VillaLadder hatch, out VillaCassettePlayer cassette, out VillaLightSwitch lightSwitch, out VillaPuzzleObject puzzleObject, out VillaWorldInteractable worldObject)
        {
            door = null;
            hatch = null;
            cassette = null;
            lightSwitch = null;
            puzzleObject = null;
            worldObject = null;
            if (!view)
                return false;

            // Ein gemeinsamer Blickstrahl für alle Interaktionen; Wände blockieren die Auswahl.
            RaycastHit hit;
            if (!Physics.Raycast(view.transform.position, view.transform.forward, out hit, 2))
                return false;

            worldObject = hit.collider.GetComponentInParent<VillaWorldInteractable>();
            if (worldObject)
            {
                if (worldObject.CanTarget(this)) return true;
                worldObject = null;
                return false;
            }

            puzzleObject = hit.collider.GetComponentInParent<VillaPuzzleObject>();
            if (puzzleObject && puzzleObject.isActiveAndEnabled)
                return true;
            puzzleObject = null;

            door = hit.collider.GetComponentInParent<VillaDoor>();
            if (door && door.isActiveAndEnabled && door.playerInteractable)
                return true;
            door = null;

            cassette = hit.collider.GetComponentInParent<VillaCassettePlayer>();
            if (cassette && cassette.isActiveAndEnabled)
                return true;
            cassette = null;

            lightSwitch = hit.collider.GetComponentInParent<VillaLightSwitch>();
            if (lightSwitch && lightSwitch.isActiveAndEnabled && lightSwitch.HasPower)
                return true;
            lightSwitch = null;

            // Von unten darf der Blickstrahl die Leiter treffen: Bei Blick nach oben und naher Luke wird diese bedienbar.
            var ladder = hit.collider.GetComponentInParent<VillaLadder>();
            if (ladder
                && (ladder.IsHatch(hit.collider)
                || (view.transform.forward.y > .25f
                && Vector3.Distance(view.transform.position, ladder.ClosedHatchCenter) < 2)))
            {
                hatch = ladder;
                return true;
            }

            return false;
        }

        /// <summary>Bedient das anvisierte Ziel. Liefert false, wenn kein Ziel gefunden oder die Luke blockiert wird.</summary>
        public bool Interact()
        {
            if (inventory && inventory.BlocksPlayerInput)
                return false;
            if (puzzleUI && puzzleUI.IsOpen)
                return false;

            VillaDoor door;
            VillaLadder hatch;
            VillaCassettePlayer cassette;
            VillaLightSwitch lightSwitch;
            VillaPuzzleObject puzzleObject;
            VillaWorldInteractable worldObject;
            if (!Target(out door, out hatch, out cassette, out lightSwitch, out puzzleObject, out worldObject))
                return false;
            if (worldObject)
                return worldObject.TryInteract(this);
            if (puzzleObject)
                return puzzleObject.TryInteract();

            if (door)
                return door.TryToggle(this);

            if (cassette)
            {
                if (cassette.TryToggle())
                    return true;

                message = cassette.UnavailableMessage;
                messageUntil = Time.unscaledTime + 2.5f;
                return false;
            }

            if (lightSwitch)
                return lightSwitch.TryToggle();

            if (hatch.TryToggleHatch())
                return true;
            message = "Luke blockiert – erst den Durchstieg freimachen";
            messageUntil = Time.unscaledTime + 1.5f;
            return false;
        }

        // Auch beim Abschalten der Komponente oder Beenden des Spielmodus die Maus wieder freigeben.
        void OnDisable()
        {
            ClearInteractionHighlight();
            ReleaseLadder();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Einfache Prototyp-Anzeige: Steuerung, Fadenkreuz und Hinweise passend zum anvisierten Objekt.
        void OnGUI()
        {
            if (inventory && inventory.IsOpen)
                return;
            if (puzzleUI && puzzleUI.IsOpen)
                return;

            GUI.color = Color.white;
            if (sharpText) sharpText.BeginGUI();
            GUI.Label(new Rect(Screen.width / 2 - 4, Screen.height / 2 - 10, 15, 25), "+");
            string hint = null;
            VillaDoor door;
            VillaLadder hatch;
            VillaCassettePlayer cassette;
            VillaLightSwitch lightSwitch;
            VillaPuzzleObject puzzleObject;
            VillaWorldInteractable worldObject;

            // Versteckte Türen zeigen erst im UV-Licht einen Hinweis.
            if (Target(out door, out hatch, out cassette, out lightSwitch, out puzzleObject, out worldObject) && (!door || door.ShouldShowHint(this)))
            {
                if (worldObject)
                    hint = worldObject.InteractionHint;
                else if (door)
                    hint = "E · " + door.interactionName + (door.open ? " schließen" : " öffnen");
                else if (hatch)
                    hint = hatch.IsOpen ? "E · Luke schließen" : "E · Luke öffnen";
                else if (cassette)
                    hint = cassette.InteractionHint;
                else if (lightSwitch)
                    hint = lightSwitch.IsOn ? "E · Licht ausschalten" : "E · Licht einschalten";
                else if (puzzleObject)
                    hint = puzzleObject.InteractionHint;
            }

            // Die kurzzeitige Fehlermeldung hat Vorrang vor dem normalen Interaktionshinweis.
            if (Time.unscaledTime < messageUntil)
                hint = message;

            var centeredStyle = new GUIStyle(GUI.skin.label);
            centeredStyle.alignment = TextAnchor.MiddleCenter;
            centeredStyle.font = hintFont;
            centeredStyle.fontSize = 30;
            float hintWidth = Mathf.Min(900, Screen.width - 48);

            if (hint != null)
                {
                Rect rect = new Rect((Screen.width - hintWidth) / 2, Screen.height - 110, hintWidth, 50);
                if (sharpText && sharpText.IsReady) sharpText.Draw("interaction", rect, hint, centeredStyle);
                else GUI.Label(rect, hint, centeredStyle);
            }
            if (activeLadder)
                {
                Rect rect = new Rect((Screen.width - hintWidth) / 2, Screen.height - 60, hintWidth, 48);
                if (sharpText && sharpText.IsReady) sharpText.Draw("ladder", rect, "Leiter: W hoch · S runter", centeredStyle);
                else GUI.Label(rect, "Leiter: W hoch · S runter", centeredStyle);
            }
            if (HasFlashlight)
            {
                string lightHint = uvUnlocked
                    ? "F Taschenlampe · V Lichtfarbe (" + (uvMode ? "UV" : "Weiss") + ")"
                    : "F Taschenlampe";
                Rect rect = new Rect(20, Screen.height - 42, 560, 30);
                var smallStyle = new GUIStyle(GUI.skin.label);
                smallStyle.font = hintFont;
                smallStyle.fontSize = 18;
                if (sharpText && sharpText.IsReady) sharpText.Draw("light", rect, lightHint, smallStyle);
                else GUI.Label(rect, lightHint, smallStyle);
            }
            DrawPatienceBar();
        }

        // Dezente Geduldsbar links oben: erscheint erst, wenn Jess unruhig wird.
        void DrawPatienceBar()
        {
            if (!killer || !killer.enabled || killer.istAggressiv || !killer.ZeigeGeduld)
                return;

            float wert = Mathf.Clamp01(killer.Geduld);
            Rect track = new Rect(24, 24, 260, 10);
            Color fuellfarbe = Color.Lerp(new Color(.9f, .16f, .12f, .95f), new Color(.82f, .72f, .48f, .85f), wert);
            Rect fuellung = new Rect(track.x + 1, track.y + 1, (track.width - 2) * wert, track.height - 2);
            var style = new GUIStyle(GUI.skin.label) { font = hintFont, fontSize = 15 };
            style.normal.textColor = fuellfarbe;

            if (sharpText && sharpText.IsReady)
            {
                sharpText.DrawPanel("patience-bg", track, new Color(.04f, .04f, .05f, .7f));
                if (fuellung.width > .5f) sharpText.DrawPanel("patience-fill", fuellung, fuellfarbe);
                sharpText.Draw("patience-label", new Rect(track.x, track.y - 22, track.width, 22), "Jess' Geduld", style);
            }
            else
            {
                GUI.color = new Color(.04f, .04f, .05f, .7f);
                GUI.DrawTexture(track, Texture2D.whiteTexture);
                if (fuellung.width > .5f)
                {
                    GUI.color = fuellfarbe;
                    GUI.DrawTexture(fuellung, Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
                GUI.Label(new Rect(track.x, track.y - 22, track.width, 22), "Jess' Geduld", style);
            }
        }
    }
}
