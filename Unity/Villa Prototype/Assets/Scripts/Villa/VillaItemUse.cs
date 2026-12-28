using UnityEngine;

namespace FamiliarDread
{
    /// <summary>Ein einmaliger Einsatz eines Inventargegenstands an einem Weltobjekt.</summary>
    [DisallowMultipleComponent]
    public class VillaItemUse : VillaWorldInteractable
    {
        public string requiredItemId;
        public string hint = "E - Gegenstand einsetzen";
        [TextArea] public string missingMessage;
        [TextArea] public string successMessage;
        public bool consumeItem = true;
        public VillaLightSwitch powerSwitch;
        public bool Completed { get; private set; }
        public override string InteractionHint => hint;

        void Awake()
        {
            if (powerSwitch) powerSwitch.SetPowerAvailable(false);
        }

        public override bool CanTarget(VillaExplorer player) => base.CanTarget(player) && !Completed;

        public override bool TryInteract(VillaExplorer player)
        {
            if (!CanTarget(player) || !player || !player.inventory) return false;
            if (string.IsNullOrEmpty(requiredItemId) || !player.inventory.Contains(requiredItemId))
            {
                ShowMessage(player, missingMessage);
                return false;
            }

            if (consumeItem && !player.inventory.RemoveItem(requiredItemId)) return false;
            Completed = true;
            if (powerSwitch) powerSwitch.SetPowerAvailable(true);
            ShowMessage(player, successMessage);
            return true;
        }
    }
}
