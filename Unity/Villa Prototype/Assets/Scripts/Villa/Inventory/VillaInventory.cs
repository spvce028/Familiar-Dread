using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FamiliarDread
{
    /// <summary>Gegenstandsdaten für die Anzeige. Eine ID darf pro Inventar nur einmal vorkommen.</summary>
    [Serializable]
    public class VillaInventoryItem
    {
        public string id;
        public string displayName;
        [TextArea(2, 5)] public string description;
        public Sprite icon;
    }

    /// <summary>Sammelt Gegenstände für den laufenden Spielstart und steuert das Inventarfenster.</summary>
    [DefaultExecutionOrder(-100)]
    public class VillaInventory : MonoBehaviour
    {
        public VillaExplorer explorer;
        public VillaPuzzleUI puzzleUI;
        public VillaInventoryUI ui;
        [Tooltip("Vorhandener Schlüsselstatus. Wird nur gelesen; die Schlüssel- und Killerlogik bleibt zuständig.")]
        public KillerKeyInventory keySource;
        public List<VillaInventoryItem> definitions = new List<VillaInventoryItem>();

        readonly List<VillaInventoryItem> items = new List<VillaInventoryItem>();
        public IReadOnlyList<VillaInventoryItem> Items { get { return items; } }
        public bool IsOpen { get; private set; }
        int closedFrame = -1;
        public bool BlocksPlayerInput { get { return IsOpen || Time.frameCount == closedFrame; } }
        float previousTimeScale;
        CursorLockMode previousLock;
        bool previousCursorVisible;

        void Awake() { items.Clear(); }

        public bool Contains(string id)
        {
            return items.Exists(item => item.id == id);
        }

        public bool AddItem(string id)
        {
            if (Contains(id))
                return false;
            var definition = definitions.Find(item => item != null && item.id == id);
            if (definition == null)
            {
                Debug.LogWarning("Inventargegenstand nicht definiert: " + id, this);
                return false;
            }
            return AddItem(definition);
        }

        public bool AddItem(VillaInventoryItem definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.id)
                || string.IsNullOrWhiteSpace(definition.displayName) || Contains(definition.id))
                return false;
            items.Add(definition);
            if (ui) ui.Refresh();
            return true;
        }

        public bool RemoveItem(string id)
        {
            int removed = items.RemoveAll(item => item.id == id);
            if (removed > 0 && ui) ui.Refresh();
            return removed > 0;
        }

        void Update()
        {
            // Der Schlüssel kann durch bestehende Spiellogik auch wieder verloren gehen.
            if (keySource)
            {
                if (keySource.hatSchluessel && !Contains("front_door_key")) AddItem("front_door_key");
                else if (!keySource.hatSchluessel && Contains("front_door_key")) RemoveItem("front_door_key");
            }

            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (IsOpen)
            {
                if (keyboard.iKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)
                    Close();
            }
            else if (keyboard.iKey.wasPressedThisFrame)
                Open();
        }

        public bool Open()
        {
            // Nicht über Dokumenten, am Telefon, auf der Leiter, während Intro oder Game Over öffnen.
            if (IsOpen || !explorer || !explorer.isActiveAndEnabled || explorer.IsClimbing
                || (puzzleUI && puzzleUI.BlocksPlayerInput) || Time.timeScale <= 0)
                return false;
            previousTimeScale = Time.timeScale;
            previousLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            IsOpen = true;
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (explorer.sharpText) explorer.sharpText.HideAll();
            if (ui) ui.SetOpen(true);
            return true;
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            closedFrame = Time.frameCount;
            if (ui) ui.SetOpen(false);
            Time.timeScale = previousTimeScale;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursorVisible;
        }

        void OnDisable() { Close(); }
    }
}
