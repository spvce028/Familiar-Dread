using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FamiliarDread
{
    /// <summary>Zeigt aufgenommene Gegenstände als Karten mit Symbol und Namen.</summary>
    public class VillaInventoryUI : MonoBehaviour
    {
        public VillaInventory inventory;
        public GameObject panelRoot;
        public Button itemTemplate;
        public Transform itemContainer;

        readonly List<Button> cards = new List<Button>();

        void Start()
        {
            SetOpen(false);
        }

        public void SetOpen(bool open)
        {
            // Eine angeklickte Schaltfläche darf beim erneuten Öffnen nicht ausgewählt bleiben.
            // Unity priorisiert den Auswahlzustand sonst vor dem Hover-Zustand.
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem && panelRoot)
            {
                var selected = eventSystem.currentSelectedGameObject;
                if (selected && selected.transform.IsChildOf(panelRoot.transform))
                    eventSystem.SetSelectedGameObject(null);
            }

            if (panelRoot) panelRoot.SetActive(open);
            if (open) Refresh();
        }

        public void Refresh()
        {
            if (!inventory || !itemTemplate)
                return;

            var items = inventory.Items;

            // Karten wiederverwenden, damit beim Öffnen keine unnötigen Objekte entstehen.
            while (cards.Count < items.Count)
            {
                var card = Instantiate(itemTemplate, itemContainer);
                card.name = "Inventar_Gegenstand";
                cards.Add(card);
            }

            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                bool visible = i < items.Count;
                card.gameObject.SetActive(visible);
                if (!visible) continue;

                var item = items[i];
                var icon = card.transform.Find("Icon").GetComponent<Image>();
                icon.sprite = item.icon;
                icon.enabled = item.icon != null;
                card.transform.Find("Name").GetComponent<TMP_Text>().text = item.displayName;
            }
        }
    }
}
