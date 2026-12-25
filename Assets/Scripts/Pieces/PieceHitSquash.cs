using UnityEngine;
using Spine.Unity;

public sealed class PieceHitSquash : MonoBehaviour
{
    // false로 변경하면 눌림 기능 전체 비활성화
    public static bool Enabled = true;

    public sealed class Target : System.IDisposable
    {
        static readonly System.Collections.Generic.Dictionary<Piece, Piece> map =
            new System.Collections.Generic.Dictionary<Piece, Piece>();

        readonly Piece attacker;

        public Target(Piece a, Piece victim)
        {
            attacker = a;

            if (a)
                map[a] = victim;
        }

        public void Dispose()
        {
            if (!ReferenceEquals(attacker, null))
                map.Remove(attacker);
        }

        public static void Hit(
            Piece a,
            float width,
            float height,
            float hold,
            bool guard = false)
        {
            if (!Enabled ||
                !a ||
                !map.TryGetValue(a, out var p) ||
                !p ||
                !p.CurrentTile)
                return;

            var src = BossSlamCaptureFeedback.Body(p);

            if (!src || !src.enabled || src.forceRenderingOff)
                return;

            var go = new GameObject("Hit Squash");

            go.transform.SetParent(p.transform.parent, false);
            go.transform.position = src.bounds.center;

            var fx = go.AddComponent<PieceHitSquash>();

            try
            {
                fx.copy.Init(
                    src,
                    go.transform,
                    Vector3.up,
                    0,
                    null,
                    false
                );

                if (!fx.copy.Prepare(
                    src,
                    p.CurrentTile.transform.position))
                {
                    Destroy(go);
                    return;
                }

                fx.copy.Press(width, height);

                fx.hold = hold;
                fx.guard = guard;
                fx.source = src;

                src.forceRenderingOff = true;
            }
            catch (System.Exception e)
            {
                Destroy(go);
                Debug.LogException(e);
            }
        }
    }

    readonly BossSlamCaptureFeedback.Flight copy =
        new BossSlamCaptureFeedback.Flight();

    Renderer source;

    float age;
    float hold;

    bool guard;

    void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        age += Time.unscaledDeltaTime;

        if (age < hold)
            return;

        // 방어 성공 시 원래 형태로 반동 복구
        float u = (age - hold) / .07f;

        if (guard && u < 1f)
        {
            float k =
                Mathf.SmoothStep(0f, 1f, u) +
                .45f * Mathf.Sin(Mathf.PI * u);

            copy.Press(
                .08f * (1f - k) + 1f,
                1f - .10f * (1f - k)
            );

            return;
        }

        Destroy(gameObject);
    }

    void OnDisable()
    {
        if (source)
            source.forceRenderingOff = false;

        source = null;

        copy.Dispose();
    }

    // Spine 복제 메시 변형
    internal sealed class Shape
    {
        Mesh mesh;

        Vector3[] rest;
        Vector3[] work;

        Vector3 foot;

        int first = -1;
        int end;

        internal bool Bind(
            Renderer src,
            Mesh clone,
            Vector3 ground)
        {
            if (!Enabled || !clone)
                return false;

            var anim =
                src.GetComponent<SkeletonAnimation>();

            var sk =
                anim ? anim.Skeleton : null;

            if (sk == null)
                return false;

            // 그림자 본 대소문자 동시 대응
            var shadow =
                sk.FindBone("shadow") ??
                sk.FindBone("Shadow");

            foot = shadow != null
                ? src.transform.InverseTransformPoint(
                    shadow.GetWorldPosition(anim.transform))
                : src.transform.InverseTransformPoint(ground);

            int count = 0;

            foreach (var slot in sk.DrawOrder.AppliedPose)
            {
                if (!slot.Bone.Active ||
                    slot.GetColor().a == 0f)
                    continue;

                var a = slot.AppliedPose.Attachment;

                // 클리핑 메시 오작동 방지
                if (a is Spine.ClippingAttachment)
                    return false;

                int n =
                    a is Spine.RegionAttachment
                        ? 4
                        : a is Spine.MeshAttachment m
                            ? m.WorldVerticesLength / 2
                            : 0;

                // 그림자 정점 범위 기록
                if (slot.Bone == shadow)
                {
                    first = count;
                    end = count + n;
                }

                count += n;
            }

            // 실제 메시와 정점 수가 다르면 변형 생략
            if (count != clone.vertexCount)
                return false;

            mesh = clone;

            rest = mesh.vertices;
            work = new Vector3[rest.Length];

            return true;
        }

        internal void Press(
            float x,
            float y,
            bool flying)
        {
            if (!mesh)
                return;

            for (int i = 0; i < rest.Length; i++)
            {
                // 그림자는 눌리지 않도록 유지
                // 발사 이후에는 그림자를 숨긴다.
                if (i >= first && i < end)
                {
                    work[i] = flying ? foot : rest[i];
                }
                else
                {
                    work[i] =
                        foot +
                        Vector3.Scale(
                            rest[i] - foot,
                            new Vector3(x, y, 1f)
                        );
                }
            }

            mesh.vertices = work;
            mesh.RecalculateBounds();
        }
    }
}
