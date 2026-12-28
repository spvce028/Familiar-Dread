using UnityEngine;

namespace FamiliarDread
{
    public abstract class VillaWorldInteractable : MonoBehaviour
    {
        [Range(0, 1)] public float highlightStrength = .3f;
        public abstract string InteractionHint { get; }
        public virtual bool CanTarget(VillaExplorer player) => isActiveAndEnabled;
        public abstract bool TryInteract(VillaExplorer player);

        protected void ShowMessage(VillaExplorer player, string message)
        {
            if (player && player.puzzleUI && !string.IsNullOrEmpty(message))
                player.puzzleUI.ShowToast(message);
        }
    }

    /// <summary>Einmaliger, frei konfigurierbarer Inventargegenstand in der Spielwelt.</summary>
    [DisallowMultipleComponent]
    public class VillaPickupItem : VillaWorldInteractable
    {
        public VillaInventoryItem item = new VillaInventoryItem();
        public VillaDoor container;
        [TextArea] public string pickupMessage;

        Renderer[] visuals;
        Collider[] colliders;
        bool visible;
        bool Accessible => !container || (container.IsOpen && container.IsPassableForAgent);
        public override string InteractionHint => "E - " + item.displayName + " aufnehmen";

        void Awake()
        {
            visuals = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            SetVisible(Accessible);
        }

        void Update()
        {
            if (visible != Accessible) SetVisible(Accessible);
        }

        void SetVisible(bool value)
        {
            visible = value;
            foreach (var visual in visuals) visual.enabled = value;
            foreach (var collider in colliders) collider.enabled = value;
        }

        public override bool CanTarget(VillaExplorer player) =>
            base.CanTarget(player) && Accessible && item != null && !string.IsNullOrEmpty(item.id);

        public override bool TryInteract(VillaExplorer player)
        {
            if (!CanTarget(player) || !player || !player.inventory || !player.inventory.AddItem(item))
                return false;
            ShowMessage(player, string.IsNullOrWhiteSpace(pickupMessage) ? item.displayName + " aufgenommen" : pickupMessage);
            gameObject.SetActive(false);
            return true;
        }
    }
}
