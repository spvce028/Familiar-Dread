using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FamiliarDread
{
    /// <summary>Gemeinsame Darstellung und Eingabesperre fuer beide Spielenden.</summary>
    public static class VillaEndScreen
    {
        public const string RestartHint = "\n<size=26><font=\"LiberationSans SDF\">R - Neustart</font></size>";
        public static string FormatMessage(string title) { return title + RestartHint; }

        public static void Show(GameObject panel, TMP_Text label, string title, VillaExplorer player)
        {
            if (player)
            {
                if (player.inventory)
                {
                    player.inventory.Close();
                    player.inventory.enabled = false;
                    if (player.inventory.ui) player.inventory.ui.SetOpen(false);
                }
                if (player.puzzleUI)
                {
                    player.puzzleUI.Close();
                    player.puzzleUI.enabled = false;
                    HideSharpText(player.puzzleUI.sharpText);
                }
                player.enabled = false;
                HideSharpText(player.sharpText);
            }

            if (label) label.text = FormatMessage(title);
            if (panel) panel.SetActive(true);

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        static void HideSharpText(VillaSharpText sharp)
        {
            if (!sharp) return;
            sharp.HideAll();
            sharp.enabled = false;
        }

        public static void UpdateRestart()
        {
            if (Keyboard.current == null || !Keyboard.current.rKey.wasPressedThisFrame) return;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
