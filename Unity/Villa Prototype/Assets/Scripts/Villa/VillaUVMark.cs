using UnityEngine;

namespace FamiliarDread
{
    /// <summary>Markierung, die nur im sichtbaren UV-Lichtkegel erscheint.</summary>
    [DisallowMultipleComponent]
    public class VillaUVMark : MonoBehaviour
    {
        public VillaExplorer player;
        public Renderer[] marks;
        [Min(.1f)] public float maxDistance = 8f;
        [Range(5f, 90f)] public float halfAngle = 25f;
        public bool IsVisible { get; private set; }

        void Awake() => SetVisible(false);
        void OnDisable() => SetVisible(false);

        void Update()
        {
            bool visible = false;
            if (player && player.isActiveAndEnabled && player.view && player.IsUVLightOn)
            {
                var cameraTransform = player.view.transform;
                Vector3 offset = transform.position - cameraTransform.position;
                float distance = offset.magnitude;
                Vector3 direction = offset.normalized;
                visible = distance <= maxDistance && distance > .05f &&
                    Vector3.Angle(cameraTransform.forward, direction) <= halfAngle &&
                    !Physics.Raycast(cameraTransform.position, direction, Mathf.Max(0, distance - .025f),
                        ~0, QueryTriggerInteraction.Ignore);
            }
            if (visible != IsVisible) SetVisible(visible);
        }

        void SetVisible(bool value)
        {
            IsVisible = value;
            if (marks == null) return;
            foreach (var mark in marks)
                if (mark) mark.enabled = value;
        }
    }
}
