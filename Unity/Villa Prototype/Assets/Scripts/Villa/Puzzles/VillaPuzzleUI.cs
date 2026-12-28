using UnityEngine;
using UnityEngine.InputSystem;

namespace FamiliarDread
{
    /// <summary>Einfache Lese- und PC-Oberfläche ohne Betriebssystemsimulation oder Dateibrowser.</summary>
    public class VillaPuzzleUI : MonoBehaviour
    {
        enum Page { None, Document, Password, Inbox, Mail, Telephone }
        public VillaPuzzleState story;
        public TelephonePuzzle telephone;

        [Header("Schrift für Hinweise und Notizen")]
        public Font hintFont;
        public Font bodyFont;
        public VillaSharpText sharpText;
        public VillaInventory inventory;

        Page page;
        VillaPuzzleObject current;
        VillaCassettePlayer transcriptSource;
        string passwordInput = "", error = "", toast;
        float toastUntil;
        Vector2 scroll;
        bool focusPassword;
        int closedFrame = -1;
        CursorLockMode previousLock;
        bool previousVisible;
        GUIStyle heading, readableHeading, body, button, errorStyle, toastStyle, noteHeading, noteBody;
        Font styledHintFont, styledBodyFont;

        public bool IsOpen { get { return page != Page.None; } }
        // Verhindert, dass dasselbe Escape im Spieler-Update die Maus sofort wieder freigibt.
        public bool BlocksPlayerInput { get { return IsOpen || Time.frameCount == closedFrame; } }
        public string CurrentPage { get { return page.ToString(); } }

        void Begin(VillaPuzzleObject source, Page next)
        {
            if (IsOpen)
                Close();
            previousLock = Cursor.lockState;
            previousVisible = Cursor.visible;
            current = source;
            page = next;
            scroll = Vector2.zero;
            error = "";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void OpenDocument(VillaPuzzleObject source) { Begin(source, Page.Document); }

        public void OpenComputer(VillaPuzzleObject source)
        {
            Begin(source, story.PcUnlocked ? Page.Inbox : Page.Password);
            source.SetComputerPowered(true);
            passwordInput = "";
            focusPassword = true;
        }

        public void OpenTelephone(VillaPuzzleObject source)
        {
            if (!telephone)
            {
                ShowToast("Das Telefon ist nicht verbunden.");
                return;
            }
            Begin(source, Page.Telephone);
            telephone.Open();
        }

        public bool TryLogin(string input)
        {
            if (page != Page.Password)
                return false;
            if (!story.TryUnlock(input))
            {
                error = "Passwort falsch. Prüfe Ort und Jahr auf dem Familienfoto.";
                return false;
            }
            page = Page.Inbox;
            passwordInput = "";
            error = "";
            return true;
        }

        public bool ReadMail()
        {
            if (page != Page.Inbox || !story.ReadMail())
                return false;
            page = Page.Mail;
            scroll = Vector2.zero;
            return true;
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            if (current && current.kind == VillaPuzzleObject.Kind.Computer)
                current.SetComputerPowered(false);
            if (page == Page.Telephone && telephone)
                telephone.Close();
            current = null;
            page = Page.None;
            passwordInput = "";
            error = "";
            closedFrame = Time.frameCount;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
        }

        public void ShowToast(string text)
        {
            toast = text;
            toastUntil = Time.unscaledTime + 7;
        }

        public void ShowTranscript(VillaCassettePlayer source) { transcriptSource = source; }

        void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Close();
        }

        void OnDisable() { Close(); }

        void EnsureStyles()
        {
            // Use one display face and one readable face, also when the SDF overlay is unavailable.
            if (heading != null && heading.fontSize == 36 && body != null && body.fontSize == 26
                && toastStyle != null && noteBody != null && readableHeading != null
                && styledHintFont == hintFont && styledBodyFont == bodyFont)
                return;
            heading = new GUIStyle(GUI.skin.label) { font = hintFont, fontSize = 36, fontStyle = FontStyle.Normal, wordWrap = true };
            heading.normal.textColor = Color.white;
            readableHeading = new GUIStyle(heading) { font = bodyFont, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 26, wordWrap = true, richText = false };
            body.normal.textColor = new Color(.88f, .89f, .85f);
            toastStyle = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, fontSize = 28 };
            noteHeading = new GUIStyle(heading) { fontSize = 44 };
            noteBody = new GUIStyle(body) { fontSize = 28 };
            styledHintFont = hintFont;
            styledBodyFont = bodyFont;
            button = new GUIStyle(GUI.skin.button) { font = bodyFont, fontSize = 26, fixedHeight = 52 };
            button.normal.textColor = Color.white;
            button.hover.textColor = Color.white;
            button.active.textColor = Color.white;
            errorStyle = new GUIStyle(body);
            errorStyle.normal.textColor = new Color(1, .52f, .43f);
        }

        void DrawPanel(Rect rect, Color color)
        {
            if (sharpText && sharpText.IsReady)
            {
                sharpText.DrawPanel("panel:" + rect.x + ":" + rect.y, rect, color);
                return;
            }
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            if (inventory && inventory.IsOpen)
                return;
            EnsureStyles();
            if (sharpText) sharpText.BeginGUI();
            Color oldColor = GUI.color;
            try
            {
                GUI.color = Color.white;
                if (!IsOpen)
                {
                    // Das Transkript blockiert die Bewegung und die E-Stoppfunktion des Rekorders nicht.
                    if (transcriptSource && transcriptSource.IsPlaying && story.TapeCollected)
                    {
                        float w = Mathf.Min(420, Screen.width - 32);
                        Rect area = new Rect(Screen.width - w - 16, 16, w, Mathf.Min(350, Screen.height - 120));
                        DrawPanel(area, new Color(.035f, .045f, .045f, .95f));
                        GUILayout.BeginArea(new Rect(area.x + 16, area.y + 12, area.width - 32, area.height - 24));
                        scroll = GUILayout.BeginScrollView(scroll);
                        GUILayout.Label(story.tapeTranscript, body);
                        GUILayout.EndScrollView();
                        GUILayout.EndArea();
                    }
                    if (Time.unscaledTime < toastUntil)
                    {
                        float toastHeight = Mathf.Max(85, toastStyle.CalcHeight(new GUIContent(toast), Screen.width - 80) + 24);
                        // Unten Platz für die beiden Hinweise zur Luke und Leiter sowie zusätzlichen Abstand lassen.
                        Rect area = new Rect(24, Screen.height - 120 - toastHeight, Screen.width - 48, toastHeight);
                        DrawPanel(area, new Color(.035f, .045f, .045f, .93f));
                        Rect toastRect = new Rect(area.x + 16, area.y + 10, area.width - 32, area.height - 20);
                        if (sharpText && sharpText.IsBodyReady) sharpText.Draw("toast", toastRect, toast, toastStyle, readable: true);
                        else GUI.Label(toastRect, toast, toastStyle);
                    }
                    return;
                }

                DrawPanel(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .65f));
                float width = Mathf.Min(850, Screen.width - 32);
                float height = Mathf.Min(650, Screen.height - 32);
                Rect panel = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
                DrawPanel(panel, new Color(.055f, .07f, .075f, .99f));
                GUILayout.BeginArea(new Rect(panel.x + 24, panel.y + 20, panel.width - 48, panel.height - 40));
                bool pc = current && current.kind == VillaPuzzleObject.Kind.Computer;
                if (page == Page.Document && sharpText && sharpText.IsReady)
                    SharpDocumentLabel(current ? current.title : "Hinweis", noteHeading, "note-title", null);
                else
                    {
                    string title = pc ? "FAMILIEN-PC" : current ? current.title : "Hinweis";
                    GUILayout.Label(title, VillaSharpText.ContainsDigits(title) ? readableHeading : heading);
                }
                GUILayout.Space(12);
                scroll = GUILayout.BeginScrollView(scroll);

                if (page == Page.Document && current)
                {
                    if (current.kind == VillaPuzzleObject.Kind.Photo)
                    {
                        if (story.photo)
                            GUILayout.Label(story.photo, GUILayout.Width(Mathf.Min(440, width - 70)), GUILayout.Height(Mathf.Min(240, height * .43f)));
                        GUILayout.Space(12);
                        SharpDocumentLabel(story.photoCaption, noteBody, "note-body", new Rect(panel.x + 24, panel.y + 80, panel.width - 48, panel.height - 180));
                    }
                    else
                        SharpDocumentLabel(current.DocumentText, noteBody, "note-body", new Rect(panel.x + 24, panel.y + 80, panel.width - 48, panel.height - 180));
                }
                else if (page == Page.Password)
                {
                    GUILayout.Label("Benutzer: Familie", body);
                    GUILayout.Space(16);
                    GUILayout.Label("Passwort", body);
                    GUI.SetNextControlName("PuzzlePassword");
                    passwordInput = GUILayout.PasswordField(passwordInput, '*', 64,
                        new GUIStyle(GUI.skin.textField) { font = bodyFont, fontSize = 26 }, GUILayout.Height(48));
                    GUILayout.Label(story.passwordFormat, body);
                    GUILayout.Space(12);
                    if (GUILayout.Button("Anmelden", button))
                        TryLogin(passwordInput);
                    if (!string.IsNullOrEmpty(error))
                        GUILayout.Label(error, errorStyle);
                    if (focusPassword && Event.current.type == EventType.Repaint)
                    {
                        GUI.FocusControl("PuzzlePassword");
                        focusPassword = false;
                    }
                    if (Event.current.type == EventType.KeyDown &&
                        (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
                    {
                        TryLogin(passwordInput);
                        Event.current.Use();
                    }
                }
                else if (page == Page.Inbox)
                {
                    GUILayout.Label("E-Mails", heading);
                    GUILayout.Space(12);
                    if (GUILayout.Button(story.mailSender + " · " + story.mailSubject, button))
                        ReadMail();
                }
                else if (page == Page.Mail)
                {
                    GUILayout.Label(story.mailSubject, readableHeading);
                    GUILayout.Label("Von: " + story.mailSender, body);
                    GUILayout.Space(12);
                    GUILayout.Label(story.mailBody, body);
                }
                else if (page == Page.Telephone && telephone)
                {
                    GUILayout.Label("Nummer aus Freddys E-Mail wählen", body);
                    GUILayout.Label(telephone.Status, body);
                    GUILayout.Space(8);
                    GUILayout.Label(TelephonePuzzle.Format(telephone.Input), readableHeading);
                    GUILayout.Space(10);
                    string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "←", "0", "OK" };
                    for (int row = 0; row < 4; row++)
                    {
                        GUILayout.BeginHorizontal();
                        for (int col = 0; col < 3; col++)
                        {
                            string key = keys[row * 3 + col];
                            if (GUILayout.Button(key, button, GUILayout.Width(78)))
                            {
                                if (key == "←") telephone.Backspace();
                                else if (key == "OK") telephone.Submit();
                                else telephone.Append(key);
                            }
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.Space(8);
                    if (GUILayout.Button("Anrufen (Enter)", button))
                        telephone.Submit();
                }
                GUILayout.EndScrollView();
                GUILayout.Space(12);
                if (page == Page.Mail && GUILayout.Button("Zurück zu E-Mails", button))
                    page = Page.Inbox;
                if (GUILayout.Button(pc ? "PC ausschalten (Esc)" : "Schließen (Esc)", button))
                    Close();
                GUILayout.EndArea();
            }
            finally { GUI.color = oldColor; }
        }
    

        void SharpDocumentLabel(string text, GUIStyle style, string key, Rect? clip)
        {
            bool readable = key == "note-body" || VillaSharpText.ContainsDigits(text);
            if (readable && key != "note-body") style = readableHeading;
            if (!sharpText || (readable ? !sharpText.IsBodyReady : !sharpText.IsReady))
            {
                GUILayout.Label(text, style);
                return;
            }
            Color saved = GUI.color;
            GUI.color = Color.clear;
            GUILayout.Label(text, style);
            GUI.color = saved;
            sharpText.Draw(key, GUILayoutUtility.GetLastRect(), text, style, clip, readable);
        }
}
}
