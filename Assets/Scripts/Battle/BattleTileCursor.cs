using UnityEngine;

[DefaultExecutionOrder(200)]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class BattleTileCursor : MonoBehaviour
{
    [SerializeField] private Sprite openFrame;
    [SerializeField] private Sprite inFrame;
    [SerializeField] private bool moveCorners = true;
    [SerializeField, Min(0.2f)] private float period = 1.44f;
    [SerializeField, Range(0f, 1f)] private float minimumAlpha = 0.7f;
    [SerializeField] private Vector2 offset;

    private BattleManager owner;
    private SpriteRenderer view, surface;
    private Tile current;
    private float start;

    internal void Bind(BattleManager manager)
    {
        owner = manager;
        view = GetComponent<SpriteRenderer>();
        view.enabled = false;
    }

    private void OnDisable()
    {
        if (view != null) view.enabled = false;
        current = null;
    }

    private void LateUpdate()
    {
        if (view == null) return;
        Tile next = owner != null ? owner.CursorTarget() : null;
        if (next == null || openFrame == null)
        {
            view.enabled = false;
            current = null;
            return;
        }

        if (current != next)
        {
            current = next;
            surface = next.GetComponent<SpriteRenderer>();
            start = Time.unscaledTime;
        }
        if (surface == null || !surface.enabled || surface.sprite == null)
        {
            view.enabled = false;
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

        float phase = (Time.unscaledTime - start) / Mathf.Max(.2f, period);
        float pulse = .5f - .5f * Mathf.Cos(phase * 2f * Mathf.PI);
        view.sprite = moveCorners && inFrame != null && pulse > .5f ? inFrame : openFrame;
        view.color = new Color(1, 1, 1, Mathf.Lerp(1f, minimumAlpha, pulse));
        view.enabled = true;
    }
}
