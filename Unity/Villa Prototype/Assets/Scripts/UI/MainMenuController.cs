using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FamiliarDread
{
    /// <summary>Steuert das Hauptmenü. Laden und Einstellungen sind zunächst deaktivierte Platzhalter.</summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Spielstart")]
        [Tooltip("Name der Spielszene aus der Szenenliste des Builds.")]
        public string gameplayScene = "VillaPrototype";
        public Button newGameButton;
        public Button loadGameButton;
        public Button settingsButton;

        [Header("Hintergrund")]
        [Tooltip("Optionales Menübild. Ohne Sprite bleibt der Hintergrund schwarz.")]
        public Sprite backgroundSprite;
        public Image backgroundImage;

        [Header("Rückmeldung")]
        public TMP_Text errorLabel;
        bool starting;

        void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (backgroundImage)
            {
                backgroundImage.sprite = backgroundSprite;
                backgroundImage.color = backgroundSprite ? Color.white : Color.black;
                backgroundImage.raycastTarget = false;
            }
            if (loadGameButton)
                loadGameButton.interactable = false;
            if (settingsButton)
                settingsButton.interactable = false;
            if (errorLabel)
                errorLabel.gameObject.SetActive(false);
        }

        void Start()
        {
            // Der Spielstart lässt sich dadurch auch mit Tastatur oder Controller auswählen.
            if (EventSystem.current && newGameButton)
                EventSystem.current.SetSelectedGameObject(newGameButton.gameObject);
        }

        /// <summary>Lädt die Spielszene frisch; vorhandene Rätselzustände starten damit neu.</summary>
        public void StartNewGame()
        {
            if (starting)
                return;
            if (!Application.CanStreamedLevelBeLoaded(gameplayScene))
            {
                ShowStartError();
                return;
            }

            starting = true;
            if (newGameButton)
                newGameButton.interactable = false;
            Time.timeScale = 1f;
            try
            {
                SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                starting = false;
                if (newGameButton)
                    newGameButton.interactable = true;
                Debug.LogException(exception, this);
                ShowStartError();
            }
        }

        void ShowStartError()
        {
            if (errorLabel)
            {
                errorLabel.text = "Das Spiel konnte nicht gestartet werden.";
                errorLabel.gameObject.SetActive(true);
            }
            Debug.LogError("Hauptmenü: Spielszene nicht ladbar: " + gameplayScene, this);
        }
    }
}
