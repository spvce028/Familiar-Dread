using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace FamiliarDread
{
    /// <summary>
    /// Kurze, dezente Lichtreflexe an auffindbaren Inventargegenstaenden.
    /// Rein visuell: keine Collider, Lichter oder Aenderungen am Interaktions-Highlight.
    /// </summary>
    [RequireComponent(typeof(VillaExplorer))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class VillaItemGlint : MonoBehaviour
    {
        [Header("Sichtbarkeit")]
        [Min(.1f)] public float maxDistance = 5f;
        [Min(.01f)] public float itemSize = .115f;
        [Min(.01f)] public float containerSize = .095f;
        [Range(0f, 1f)] public float itemOpacity = .95f;
        [Range(0f, 1f)] public float containerOpacity = .75f;
        public Color tint = new Color(1f, .94f, .80f, 1f);

        [Header("Glitzern")]
        [Min(.1f)] public float intervalMin = 1f;
        [Min(.1f)] public float intervalMax = 3f;
        [Min(.1f)] public float pulseDuration = .55f;
        [Range(3, 4)] public int spotsPerItem = 4;

        [Header("Raetsel")]
        [Tooltip("Die geschlossene Kassettenkiste erst nach dem Lesen des Kassettenhinweises markieren.")]
        [FormerlySerializedAs("requireMailForTapeContainer")]
        public bool requireTapeHintForContainer = true;

        // Jeder Punkt bleibt relativ zur jeweiligen Oberflaeche, auch wenn sich eine Schublade bewegt.
        sealed class Spot
        {
            public Renderer renderer;
            public Vector3 localPoint;
            public Vector3 Position => renderer.transform.TransformPoint(localPoint);
        }

        sealed class Entry
        {
            public VillaPickupItem pickup;
            public VillaPuzzleObject puzzle;
            public VillaPuzzleObject crate;
            public VillaDoor puzzleContainer;
            public Renderer itemAnchor;
            public Renderer containerAnchor;
            public Renderer currentAnchor;
            public List<Spot> itemSpots;
            public List<Spot> containerSpots;
            public int lastSpot = -1;
            public int activeSpot = -1;
            public float pulseScale = 1f;
            public float pulseAngle;
            public SpriteRenderer glint;
            public float nextPulse = -1f;
            public float pulseStart = -1f;
        }

        VillaExplorer player;
        Texture2D texture;
        Sprite sprite;
        readonly List<Entry> entries = new List<Entry>();
        readonly RaycastHit[] hits = new RaycastHit[32];
        // Eigener Zufallsgenerator: beeinflusst niemals die Zufallsentscheidungen der Gegner-KI.
        readonly System.Random random = new System.Random();

        void Start()
        {
            player = GetComponent<VillaExplorer>();
            CreateSprite();

            foreach (var pickup in FindObjectsByType<VillaPickupItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (pickup.gameObject.scene != gameObject.scene || pickup.item == null
                    || string.IsNullOrWhiteSpace(pickup.item.id)) continue;
                AddEntry(new Entry
                {
                    pickup = pickup,
                    itemAnchor = FindAnchor(pickup.transform),
                    containerAnchor = pickup.container ? FindHandle(pickup.container.transform, pickup.transform) : null
                }, pickup.name);
            }

            var puzzles = FindObjectsByType<VillaPuzzleObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var containedTapes = new HashSet<VillaPuzzleObject>();
            foreach (var crate in puzzles)
            {
                if (crate.gameObject.scene != gameObject.scene || crate.kind != VillaPuzzleObject.Kind.Crate
                    || !crate.tapeObject) continue;
                var tape = crate.tapeObject.GetComponentInChildren<VillaPuzzleObject>(true);
                if (!tape || tape.kind != VillaPuzzleObject.Kind.Tape) continue;
                containedTapes.Add(tape);
                AddEntry(new Entry
                {
                    puzzle = tape,
                    crate = crate,
                    itemAnchor = FindAnchor(tape.transform),
                    containerAnchor = FindNamedRenderer(crate.transform, "Blauer_Streifen", tape.transform)
                                      ?? (crate.lid ? FindAnchor(crate.lid) : FindAnchor(crate.transform, tape.transform))
                }, tape.name);
            }

            foreach (var puzzle in puzzles)
            {
                if (puzzle.gameObject.scene != gameObject.scene || containedTapes.Contains(puzzle)) continue;
                switch (puzzle.kind)
                {
                    case VillaPuzzleObject.Kind.Key:
                    case VillaPuzzleObject.Kind.Flashlight:
                    case VillaPuzzleObject.Kind.UVFilter:
                    case VillaPuzzleObject.Kind.Tape:
                        var door = puzzle.GetComponentInParent<VillaDoor>();
                        AddEntry(new Entry
                        {
                            puzzle = puzzle,
                            puzzleContainer = door,
                            itemAnchor = FindAnchor(puzzle.transform),
                            containerAnchor = door ? FindHandle(door.transform, puzzle.transform) : null
                        }, puzzle.name);
                        break;
                }
            }
        }

        void AddEntry(Entry entry, string itemName)
        {
            if (!entry.itemAnchor && !entry.containerAnchor) return;
            int count = Mathf.Clamp(spotsPerItem, 3, 4);
            Transform itemRoot = entry.pickup ? entry.pickup.transform : entry.puzzle.transform;
            entry.itemSpots = BuildItemSpots(itemRoot, entry.itemAnchor, count);
            entry.containerSpots = entry.crate
                ? BuildCrateSpots(entry.crate, entry.puzzle.transform, entry.containerAnchor, count)
                : BuildRendererSpots(entry.containerAnchor, count);
            var obj = new GameObject("Glint_" + itemName);
            obj.transform.SetParent(transform, false);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.clear;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            entry.glint = renderer;
            entries.Add(entry);
        }

        static Renderer FindNamedRenderer(Transform root, string namePart, Transform exclude = null)
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (exclude && renderer.transform.IsChildOf(exclude)) continue;
                if (renderer.name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0)
                    return renderer;
            }
            return null;
        }

        static Renderer FindHandle(Transform root, Transform exclude)
        {
            return FindNamedRenderer(root, "Schubladengriff", exclude)
                ?? FindNamedRenderer(root, "griff", exclude)
                ?? FindAnchor(root, exclude);
        }

        static Renderer FindAnchor(Transform root, Transform exclude = null)
        {
            Renderer best = null;
            float bestSize = -1f;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (exclude && renderer.transform.IsChildOf(exclude)) continue;
                float size = renderer.bounds.size.sqrMagnitude;
                if (size <= bestSize) continue;
                best = renderer;
                bestSize = size;
            }
            return best;
        }

        static Bounds MeshBounds(Renderer renderer)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            return filter && filter.sharedMesh ? filter.sharedMesh.bounds : renderer.localBounds;
        }

        static List<Spot> BuildRendererSpots(Renderer renderer, int count)
        {
            var result = new List<Spot>(count);
            if (!renderer || count <= 0) return result;
            Bounds bounds = MeshBounds(renderer);
            Vector3 scale = renderer.transform.lossyScale;
            Vector3 size = Vector3.Scale(bounds.size,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int first = 0;
            for (int i = 1; i < 3; i++)
                if (size[i] > size[first]) first = i;
            int second = (first + 1) % 3;
            for (int i = 0; i < 3; i++)
                if (i != first && size[i] > size[second]) second = i;
            bool twoAxes = count >= 3 && size[second] > size[first] * .55f;

            for (int i = 0; i < count; i++)
            {
                Vector3 p = bounds.center;
                if (twoAxes)
                {
                    p[first] += ((i % 2 == 0) ? -.6f : .6f) * bounds.extents[first];
                    p[second] += ((i / 2 == 0) ? -.6f : .6f) * bounds.extents[second];
                }
                else
                {
                    float t = count > 1 ? Mathf.Lerp(-.75f, .75f, i / (float)(count - 1)) : 0f;
                    p[first] += t * bounds.extents[first];
                }
                result.Add(new Spot { renderer = renderer, localPoint = p });
            }
            return result;
        }

        static List<Spot> BuildItemSpots(Transform root, Renderer primary, int count)
        {
            var selected = new List<Spot>(count);
            if (!primary) return selected;
            var candidates = new List<Spot>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                candidates.Add(new Spot { renderer = renderer, localPoint = MeshBounds(renderer).center });
                candidates.AddRange(BuildRendererSpots(renderer, count));
            }

            // Verteilte Punkte auf verschiedenen Bauteilen statt mehrerer Reflexe am selben Mittelpunkt.
            selected.Add(new Spot { renderer = primary, localPoint = MeshBounds(primary).center });
            while (selected.Count < count && candidates.Count > 0)
            {
                int best = -1;
                float bestDistance = .0000001f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Vector3 p = candidates[i].Position;
                    float nearest = float.PositiveInfinity;
                    foreach (var chosen in selected)
                        nearest = Mathf.Min(nearest, (chosen.Position - p).sqrMagnitude);
                    if (nearest <= bestDistance) continue;
                    bestDistance = nearest;
                    best = i;
                }
                if (best < 0) break;
                selected.Add(candidates[best]);
                candidates.RemoveAt(best);
            }
            return selected;
        }

        static List<Spot> BuildCrateSpots(VillaPuzzleObject crate, Transform tape, Renderer top, int count)
        {
            // Der Deckel ist bei einem niedrigen Kamerawinkel nicht immer sichtbar.
            // Auch das vordere Etikett kann den Reflex tragen, ohne durch die Kiste zu scheinen.
            Renderer front = FindNamedRenderer(crate.transform, "Etikett", tape);
            if (!front || front == top) return BuildRendererSpots(top, count);
            var result = BuildRendererSpots(top, count / 2);
            result.AddRange(BuildRendererSpots(front, count - result.Count));
            return result;
        }

        bool TryResolve(Entry entry, out Renderer anchor, out Transform owner, out bool container)
        {
            anchor = null;
            owner = null;
            container = false;
            if (entry.pickup)
            {
                var pickup = entry.pickup;
                if (!pickup.isActiveAndEnabled || pickup.item == null || string.IsNullOrEmpty(pickup.item.id)
                    || (player.inventory && player.inventory.Contains(pickup.item.id))) return false;
                var door = pickup.container;
                if (door && !(door.IsOpen && door.IsPassableForAgent))
                {
                    if (door.IsOpen || !door.isActiveAndEnabled || !door.ShouldShowHint(player)) return false;
                    // Verschlossene Schubladen mit einem Key-Item bleiben als Suchziel erkennbar.
                    anchor = entry.containerAnchor;
                    owner = door.transform;
                    container = true;
                }
                else
                {
                    anchor = entry.itemAnchor;
                    owner = pickup.transform;
                }
            }
            else if (entry.puzzle)
            {
                var puzzle = entry.puzzle;
                if (entry.crate)
                {
                    var crate = entry.crate;
                    if (!crate.isActiveAndEnabled || !crate.story || crate.story.TapeCollected) return false;
                    if (!crate.IsCrateOpen)
                    {
                        if (requireTapeHintForContainer && !crate.story.TapeHintRead) return false;
                        anchor = entry.containerAnchor;
                        owner = crate.transform;
                        container = true;
                    }
                    else
                    {
                        if (!puzzle.isActiveAndEnabled) return false;
                        anchor = entry.itemAnchor;
                        owner = puzzle.transform;
                    }
                }
                else
                {
                    if (!puzzle.isActiveAndEnabled) return false;
                    if (puzzle.kind == VillaPuzzleObject.Kind.Tape && puzzle.story && puzzle.story.TapeCollected)
                        return false;
                    if (puzzle.kind == VillaPuzzleObject.Kind.Flashlight && player.HasFlashlight) return false;
                    if (puzzle.kind == VillaPuzzleObject.Kind.UVFilter && player.inventory
                        && player.inventory.Contains("uv_upgrade")) return false;
                    var door = entry.puzzleContainer;
                    if (door && !(door.IsOpen && door.IsPassableForAgent))
                    {
                        if (door.IsOpen || !door.isActiveAndEnabled || !door.ShouldShowHint(player)) return false;
                        anchor = entry.containerAnchor;
                        owner = door.transform;
                        container = true;
                    }
                    else
                    {
                        anchor = entry.itemAnchor;
                        owner = puzzle.transform;
                    }
                }
            }
            // Der alte Hausturschluessel bleibt aktiv, seine Renderer werden beim Pickup deaktiviert.
            return anchor && owner && anchor.enabled && anchor.gameObject.activeInHierarchy;
        }

        void LateUpdate()
        {
            if (!player || !player.isActiveAndEnabled || !player.view || !player.view.isActiveAndEnabled
                || Time.timeScale <= 0f || (player.inventory && player.inventory.BlocksPlayerInput)
                || (player.puzzleUI && player.puzzleUI.BlocksPlayerInput))
            {
                HideAll();
                return;
            }

            Camera camera = player.view;
            Vector3 eye = camera.transform.position;
            float now = Time.time;
            foreach (var entry in entries)
            {
                if (!TryResolve(entry, out var anchor, out var owner, out bool inContainer))
                {
                    Reset(entry);
                    continue;
                }

                var spots = inContainer ? entry.containerSpots : entry.itemSpots;
                bool inView = false;
                foreach (var spot in spots)
                {
                    if (!IsInView(spot, camera, eye, out _)) continue;
                    inView = true;
                    break;
                }
                if (!inView)
                {
                    Reset(entry);
                    continue;
                }

                if (entry.currentAnchor != anchor || entry.nextPulse < 0f)
                {
                    Reset(entry);
                    entry.currentAnchor = anchor;
                    entry.nextPulse = now + RandomRange(.20f, .50f);
                }

                if (now < entry.nextPulse && entry.pulseStart < 0f)
                {
                    Hide(entry);
                    continue;
                }

                Vector3 point = default;
                float distance = 0f;
                if (entry.pulseStart < 0f)
                {
                    // Punkte zyklisch durchlaufen; verdeckte Punkte ueberspringen.
                    entry.activeSpot = -1;
                    for (int i = 1; i <= spots.Count; i++)
                    {
                        int index = (entry.lastSpot + i) % spots.Count;
                        if (!TrySpot(spots[index], owner, camera, eye, out point, out distance)) continue;
                        entry.activeSpot = index;
                        entry.lastSpot = index;
                        break;
                    }
                    if (entry.activeSpot < 0)
                    {
                        Hide(entry);
                        entry.nextPulse = now + .2f;
                        continue;
                    }
                    entry.pulseStart = now;
                    entry.pulseScale = RandomRange(.88f, 1.08f);
                    entry.pulseAngle = RandomRange(-15f, 15f);
                }
                else if (entry.activeSpot < 0 || entry.activeSpot >= spots.Count
                    || !TrySpot(spots[entry.activeSpot], owner, camera, eye, out point, out distance))
                {
                    Hide(entry);
                    entry.pulseStart = -1f;
                    entry.nextPulse = now + .2f;
                    continue;
                }

                float t = (now - entry.pulseStart) / Mathf.Max(.1f, pulseDuration);
                if (t >= 1f)
                {
                    Hide(entry);
                    float min = Mathf.Max(.1f, intervalMin);
                    entry.nextPulse = Mathf.Max(now + .1f,
                        entry.pulseStart + RandomRange(min, Mathf.Max(min, intervalMax)));
                    entry.pulseStart = -1f;
                    continue;
                }

                float pulse = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)), 1.6f);
                float distanceFade = Mathf.Clamp01((maxDistance - distance) / .7f);
                float size = Mathf.Min(inContainer ? containerSize : itemSize, distance * .05f);
                var glint = entry.glint;
                glint.transform.SetPositionAndRotation(point,
                    camera.transform.rotation * Quaternion.Euler(0f, 0f, entry.pulseAngle + Mathf.Lerp(-9f, 9f, t)));
                // Einheitliche Weltgroesse auch bei skalierter Spielerhierarchie.
                Vector3 parentScale = transform.lossyScale;
                float scale = size * entry.pulseScale * Mathf.Lerp(.55f, 1.05f, pulse);
                glint.transform.localScale = new Vector3(scale / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
                    scale / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), scale / Mathf.Max(.001f, Mathf.Abs(parentScale.z)));
                Color color = tint;
                color.a *= (inContainer ? containerOpacity : itemOpacity) * pulse * distanceFade;
                glint.color = color;
                glint.enabled = color.a > .01f;
            }
        }

        bool IsInView(Spot spot, Camera camera, Vector3 eye, out float distance)
        {
            distance = 0f;
            if (!spot.renderer || !spot.renderer.enabled || !spot.renderer.gameObject.activeInHierarchy)
                return false;
            Vector3 target = spot.Position;
            distance = Vector3.Distance(target, eye);
            if (distance > maxDistance || distance < .08f) return false;
            Vector3 screen = camera.WorldToViewportPoint(target);
            return screen.z > 0f && screen.x >= 0f && screen.x <= 1f && screen.y >= 0f && screen.y <= 1f;
        }

        bool TrySpot(Spot spot, Transform owner, Camera camera, Vector3 eye, out Vector3 point, out float distance)
        {
            point = default;
            if (!IsInView(spot, camera, eye, out distance)) return false;
            Renderer anchor = spot.renderer;
            Vector3 direction = (spot.Position - eye) / distance;
            var ray = new Ray(eye, direction);
            if (!anchor.bounds.IntersectRay(ray, out float surfaceDistance)) return false;

            int count = Physics.RaycastNonAlloc(ray, hits, distance - .002f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            float nearest = float.PositiveInfinity;
            Collider blocker = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(player.transform)) continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    blocker = hit.collider;
                }
            }

            if (blocker && (!blocker.transform.IsChildOf(owner) || nearest < surfaceDistance - .12f))
                return false;

            // Nicht als schwebendes Symbol zeichnen, sondern unmittelbar an der sichtbaren Oberflaeche.
            point = ray.GetPoint(Mathf.Max(.03f, surfaceDistance - .012f));
            return true;
        }

        float RandomRange(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        static void Hide(Entry entry)
        {
            if (entry.glint) entry.glint.enabled = false;
        }

        static void Reset(Entry entry)
        {
            Hide(entry);
            entry.currentAnchor = null;
            entry.lastSpot = -1;
            entry.activeSpot = -1;
            entry.nextPulse = -1f;
            entry.pulseStart = -1f;
        }

        void HideAll()
        {
            foreach (var entry in entries) Reset(entry);
        }

        void OnDisable() => HideAll();

        void OnDestroy()
        {
            foreach (var entry in entries)
                if (entry.glint) Destroy(entry.glint.gameObject);
            if (sprite) Destroy(sprite);
            if (texture) Destroy(texture);
        }

        void CreateSprite()
        {
            const int resolution = 96;
            texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                name = "ItemGlint_Procedural",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[resolution * resolution];
            for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                float px = Mathf.Abs((x + .5f) / resolution * 2f - 1f);
                float py = Mathf.Abs((y + .5f) / resolution * 2f - 1f);
                float r2 = px * px + py * py;
                float halo = .28f * Mathf.Exp(-r2 * 8f);
                float core = .96f * Mathf.Exp(-r2 * 65f);
                float h = .95f * Mathf.Exp(-py * py * 180f) * Mathf.Pow(Mathf.Max(0f, 1f - px), 1.6f);
                float v = .85f * Mathf.Exp(-px * px * 160f) * Mathf.Pow(Mathf.Max(0f, 1f - py), 2.1f);
                float edge = Mathf.Clamp01((1f - Mathf.Sqrt(r2)) * 6f);
                float alpha = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(h, v)) + halo) * edge;
                pixels[y * resolution + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, resolution, resolution), new Vector2(.5f, .5f),
                resolution, 0, SpriteMeshType.FullRect);
            sprite.name = "ItemGlint";
        }
    }
}
