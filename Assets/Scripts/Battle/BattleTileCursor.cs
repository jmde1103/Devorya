using UnityEngine;

[DefaultExecutionOrder(200)]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class BattleTileCursor : MonoBehaviour
{
    [SerializeField] private Sprite openFrame;
    [SerializeField] private Sprite inFrame;
    [SerializeField] private bool moveCorners = true;
    [SerializeField, Min(0.2f)] private float period = 1.4f;
    [SerializeField, Range(0f, 1f)] private float minimumAlpha = 0.75f;
    [SerializeField] private Vector2 offset;

    private BattleManager owner;
    private SpriteRenderer view, surface;
    private Tile current;
    [SerializeField] private Sprite cornerTop, cornerBottom, cornerLeft, cornerRight;
    [SerializeField] private Vector2 travelPixels = new Vector2(2f, 1f);
    private SpriteRenderer[] corners;

    private void HideCursor()
    {
        if (view != null) view.enabled = false;
        if (corners != null)
            foreach (var corner in corners) corner.enabled = false;
    }

    // Each image retains the full transparent canvas and center pivot.
    private void BuildCorners()
    {
        if (!cornerTop || !cornerBottom || !cornerLeft || !cornerRight) return;
        var sprites = new[] { cornerTop, cornerBottom, cornerLeft, cornerRight };
        corners = new SpriteRenderer[4];
        for (int i = 0; i < corners.Length; i++)
        {
            var part = new GameObject(sprites[i].name);
            part.layer = gameObject.layer;
            part.transform.SetParent(transform, false);
            var r = part.AddComponent<SpriteRenderer>();
            r.enabled = false;
            r.sharedMaterial = view.sharedMaterial;
            r.sprite = sprites[i];
            corners[i] = r;
        }
    }

    // Test the swept corner rectangles, independent of the current pulse.
    internal bool ObscuredBy(Tile tile, Bounds b)
    {
        var sr = tile.GetComponent<SpriteRenderer>();
        if (!sr || !sr.sprite) return false;
        var tr = sr.transform;
        Vector3 c = tr.TransformPoint(sr.sprite.bounds.center + (Vector3)offset);
        float unit = sr.sprite.bounds.size.x / 64f;
        float x = Mathf.Abs(tr.lossyScale.x) * unit;
        float y = Mathf.Abs(tr.lossyScale.y) * unit;
        float dx = moveCorners ? Mathf.Clamp(travelPixels.x, 0, 8) : 0;
        float dy = moveCorners ? Mathf.Clamp(travelPixels.y, 0, 4) : 0;
        bool across = b.min.x < c.x + 8*x && b.max.x > c.x - 8*x;
        bool middle = b.min.y < c.y + 7*y && b.max.y > c.y - 4*y;
        return (across && ((b.max.y > c.y + (7-dy)*y && b.min.y < c.y + 15*y) ||
                           (b.min.y < c.y - (4-dy)*y && b.max.y > c.y - 12*y))) ||
               (middle && ((b.max.x > c.x + (14-dx)*x && b.min.x < c.x + 24*x) ||
                           (b.min.x < c.x - (14-dx)*x && b.max.x > c.x - 24*x)));
    }

    internal void Bind(BattleManager manager)
    {
        owner = manager;
        view = GetComponent<SpriteRenderer>();
        view.enabled = false;
        BuildCorners();
    }

    private void OnDisable()
    {
        HideCursor();
        current = null;
    }

    private void LateUpdate()
    {
        if (view == null) return;
        Tile next = owner != null ? owner.CursorTarget() : null;
        if (next == null || openFrame == null)
        {
            HideCursor();
            current = null;
            return;
        }

        if (current != next)
        {
            current = next;
            surface = next.GetComponent<SpriteRenderer>();
        }
        if (surface == null || !surface.enabled || surface.sprite == null)
        {
            HideCursor();
            return;
        }

        // Track tile translation, the wave and the world-root zoom without
        // parenting to a tile that may be recycled or destroyed.
        Transform tile = surface.transform;
        transform.SetPositionAndRotation(tile.TransformPoint(surface.sprite.bounds.center +
            (Vector3)offset), tile.rotation);
        Vector3 scale = tile.lossyScale;
        Vector3 parent = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        float ratio = surface.sprite.bounds.size.x / openFrame.bounds.size.x;
        transform.localScale = new Vector3(
            Mathf.Abs(scale.x) * ratio / Mathf.Max(.0001f, Mathf.Abs(parent.x)),
            Mathf.Abs(scale.y) * ratio / Mathf.Max(.0001f, Mathf.Abs(parent.y)), 1f);
        view.sortingLayerID = surface.sortingLayerID;
        view.sortingOrder = 100;

        float phase = Time.unscaledTime / Mathf.Max(.2f, period);
        float pulse = .5f - .5f * Mathf.Cos(phase * 2f * Mathf.PI);
        Color tint = new Color(1, 1, 1, Mathf.Lerp(1f, minimumAlpha, pulse));
        if (corners == null)
        {
            view.sprite = openFrame;
            view.color = tint;
            view.enabled = true;
            return;
        }
        view.enabled = false;
        float amount = moveCorners ? pulse / openFrame.pixelsPerUnit : 0f;
        float dx = Mathf.Clamp(travelPixels.x, 0, 8) * amount;
        float dy = Mathf.Clamp(travelPixels.y, 0, 4) * amount;
        for (int i = 0; i < corners.Length; i++)
        {
            var r = corners[i];
            r.transform.localPosition = new Vector3(
                i == 2 ? dx : i == 3 ? -dx : 0f,
                i == 0 ? -dy : i == 1 ? dy : 0f, 0f);
            r.sortingLayerID = view.sortingLayerID;
            r.sortingOrder = view.sortingOrder;
            r.color = tint;
            r.enabled = true;
        }
    }
}
