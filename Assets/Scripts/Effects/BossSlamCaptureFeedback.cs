using UnityEngine;

// Snapshot only the drawing, never the Piece, input, scripts or board state.
public static class BossSlamCaptureFeedback
{
    static readonly System.Random Rng = new System.Random();

    internal static Renderer Body(Piece p)
    {
        var visual = p.GetComponent<PieceVisualController>();
        return visual ? visual.GetFadeBody(out _) : p.GetComponent<SpriteRenderer>();
    }

    public static void Play(System.Collections.Generic.List<Piece> pieces, Vector3 center, BossBattleController boss)
    {
        if (pieces.Count == 0) return;
        var prefab = PixelHitEffect.Load(true);
        if (!prefab) return;
        pieces.Sort((a,b) => a.transform.position.x.CompareTo(b.transform.position.x));
        float gap = prefab.Gap(pieces.Count);
        var animation = boss ? boss.AnimationController : null;
        var actor = animation ? animation.SkeletonAnimation : null;
        var bossBody = actor ? actor.GetComponent<MeshRenderer>() : null;
        var clock = prefab.NewClock(actor, pieces.Count, gap);
        int[] bag = {0,1,2,3,4};
        int previous = -1;
        for (int i=0; i<pieces.Count; i++)
        {
            if (i%5 == 0)
            {
                for (int j=4; j>0; j--)
                {
                    int k=Rng.Next(j+1);
                    int tmp=bag[j]; bag[j]=bag[k]; bag[k]=tmp;
                }
                if (bag[0]==previous) { bag[0]=bag[1]; bag[1]=previous; }
            }
            previous=bag[i%5];
            PixelHitEffect fx=null;
            Flight copy=null;
            try
            {
                Piece p=pieces[i];
                Renderer source=Body(p);
                Vector3 pos=source ? source.bounds.center : p.transform.position;
                fx=Object.Instantiate(prefab,pos,Quaternion.identity,p.transform.parent);
                fx.transform.localScale=prefab.transform.localScale;
                fx.gameObject.layer=p.gameObject.layer;
                if (source && source.enabled)
                {
                    copy = new Flight();

                    // <변경부분> 출발 타일과 보스 점유 영역 확인
                    var tile = p.CurrentTile;

                    var area =
                        boss != null
                            ? boss.OccupiedArea
                            : default(RectInt);

                    Vector3 radial =
                        tile.transform.position - center;

                    // 다른 크기의 보스는 기존 판정 유지
                    bool front = radial.y < -.0001f;

                    // <변경부분> 3x3 보스 전용 레이어 판정
                    // 앞쪽 3칸과 좌우 측면 2칸은 보스 앞으로
                    // 중앙 및 뒤쪽 3칸은 보스 뒤로 처리한다.
                    if (area.width == 3 &&
                        area.height == 3)
                    {
                        int dx =
                            tile.X - (area.xMin + 1);

                        int dy =
                            tile.Y - (area.yMin + 1);

                        front =
                            dx + dy < 0 ||
                            (dx + dy == 0 && dx != 0);
                    }

                    copy.Init(
      source,
      fx.transform,
      radial,
      i,
      bossBody,
      front
  );

                    // <변경부분> 눌림 중심점 등록
                    copy.Prepare(
                        source,
                        tile.transform.position
                    );
                }
                fx.Begin(previous,i*gap,i==0,(pieces.Count-1)*gap,copy,clock);
            }
            catch (System.Exception ex)
            {
                if (fx) Object.Destroy(fx.gameObject);
                copy?.Dispose();
                Debug.LogException(ex);
            }
        }
    }

    internal sealed class Flight
    {
        Transform pivot;
        Mesh owned;
        Renderer body, bossRenderer;
        int relativeOrder;

        // Decide once from the ground contact, never from the airborne sprite pivot.
        internal void SyncDepth()
        {
            if (!body || !bossRenderer) return;
            body.sortingLayerID = bossRenderer.sortingLayerID;
            body.sortingOrder = Mathf.Clamp(bossRenderer.sortingOrder + relativeOrder, -32768, 32767);
        }
        Vector3 delta, origin;

        float arc, spin;

        // WorldRoot 확대 대응 포물선 높이
        Vector3 localArc;
        public void Init(
     Renderer source,
     Transform root,
     Vector3 radial,
     int index,
     Renderer bossBody,
     bool front)
        {
            var anchor = new GameObject("Slam Flight");
            pivot =anchor.transform;
            pivot.SetParent(root,false);
            var obj=new GameObject("Captured Body");
            obj.layer=source.gameObject.layer;
            var tr=obj.transform;
            tr.SetParent(pivot,false);
            tr.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            Vector3 a=source.transform.lossyScale, b=pivot.lossyScale;
            tr.localScale=new Vector3(a.x/b.x,a.y/b.y,1f);
            Renderer draw;
            if (source is SpriteRenderer sprite)
            {
                var sr=obj.AddComponent<SpriteRenderer>();
                sr.sprite=sprite.sprite;
                sr.flipX=sprite.flipX;
                sr.flipY=sprite.flipY;
                sr.color=sprite.color;
                draw=sr;
            }
            else
            {
                var filter=source.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) { Object.Destroy(anchor); pivot=null; return; }
                owned=Object.Instantiate(filter.sharedMesh);
                obj.AddComponent<MeshFilter>().sharedMesh=owned;
                draw=obj.AddComponent<MeshRenderer>();
            }
            // <변경부분>
            // 원본 기물이 제거되더라도
            // 비행용 머티리얼이 유지되도록 독립 복제한다.

            var originals = source.sharedMaterials;

            ownedMaterials = new Material[originals.Length];

            for (int i = 0; i < originals.Length; i++)
            {
                if (originals[i] != null)
                {
                    ownedMaterials[i] =
                        new Material(originals[i]);
                }
            }

            draw.sharedMaterials = ownedMaterials;

            // 기존 렌더러의 색상 및 셰이더 설정 복사
            var block = new MaterialPropertyBlock();

            source.GetPropertyBlock(block);

            draw.SetPropertyBlock(block);

            // 개별 머티리얼에 적용된 설정도 복사
            for (int i = 0; i < originals.Length; i++)
            {
                source.GetPropertyBlock(block, i);

                if (!block.isEmpty)
                {
                    draw.SetPropertyBlock(block, i);
                }
            }
            body = draw;
            bossRenderer = bossBody;
            draw.sortingLayerID = source.sortingLayerID;
            draw.sortingOrder = source.sortingOrder;

            // <변경부분> 출발 타일에서 결정한
            // 보스 앞뒤 레이어를 비행 종료까지 유지한다.
            relativeOrder =
                front
                    ? index + 1
                    : -(index + 1);

            SyncDepth();

            origin = pivot.position;
            radial.z=0;
            if (radial.sqrMagnitude < .001f)
                radial=Quaternion.Euler(0,0,Rng.Next(-65,66))*Vector3.up;
            Vector3 direction=radial.normalized;
            var cam=Camera.main;
            float distance=12f;
            if (cam && cam.orthographic)
            {
                float h=cam.orthographicSize;
                float w=h*cam.aspect;
                Vector3 rel=origin-cam.transform.position;
                float margin=source.bounds.extents.magnitude+.75f;
                float tx=Mathf.Abs(direction.x)<.001f ? float.PositiveInfinity :
                    (w+margin-Mathf.Sign(direction.x)*rel.x)/Mathf.Abs(direction.x);
                float ty=Mathf.Abs(direction.y)<.001f ? float.PositiveInfinity :
                    (h+margin-Mathf.Sign(direction.y)*rel.y)/Mathf.Abs(direction.y);
                distance=Mathf.Max(1f,Mathf.Min(tx,ty));
            }
            // 확대 이전에 비행 거리와 높이를
            // 타격 이펙트의 로컬 좌표로 변환한다.

            delta =
                pivot.parent.InverseTransformVector(
                    direction * distance * 1.18f
                );

            arc =
                distance *
                (direction.y < -.5f ? .10f : .25f);

            localArc =
                pivot.parent.InverseTransformVector(
                    Vector3.up * arc
                );

            spin =
                (direction.x < 0 ? 1 : -1) *
                Rng.Next(350, 570);
        }

        // <변경부분> 피격 눌림 데이터
        PieceHitSquash.Shape shape;

        Transform spriteBody;

        Vector3 foot;
        Vector3 initial;
        Vector3 size;

        public bool Prepare(
            Renderer src,
            Vector3 ground)
        {
            if (!PieceHitSquash.Enabled || !body)
                return false;

            // 일반 SpriteRenderer 대응
            if (body is SpriteRenderer)
            {
                spriteBody = body.transform;

                foot = pivot.InverseTransformPoint(ground);

                initial = spriteBody.localPosition;
                size = spriteBody.localScale;

                return true;
            }

            // Spine 메시 대응
            var candidate = new PieceHitSquash.Shape();

            if (!candidate.Bind(src, owned, ground))
                return false;

            shape = candidate;

            return true;
        }

        public void Press(
            float x,
            float y,
            bool flying = false)
        {
            shape?.Press(x, y, flying);

            if (!spriteBody)
                return;

            var scale = new Vector3(x, y, 1f);

            spriteBody.localScale =
                Vector3.Scale(size, scale);

            spriteBody.localPosition =
                foot +
                Vector3.Scale(initial - foot, scale);
        }

        public bool Animate(float t, float duration)
        {
            if (!pivot)
                return false;

            // 자신의 타격 순서가 오기 전까지 원래 형태 유지
            if (t < 0f)
                return true;

            // 히트스톱 순간 눌림
            if (t == 0f)
            {
                Press(1.45f, .35f);

                return true;
            }

            // 발사 직후 순간적으로 세로로 늘어남
            // 이후 원래 형태로 복구
            float k =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    t / .08f
                );

            Press(
                Mathf.Lerp(.90f, 1f, k),
                Mathf.Lerp(1.16f, 1f, k),
                true
            );

            // 기존 발사 궤적 유지
            float u = Mathf.Clamp01(t / duration);

            // 타격 이펙트의 자식 원점에서 발사한다.
            // WorldRoot의 확대 및 축소를 함께 추종한다.

            pivot.localPosition =
                delta * u +
                localArc * (4f * u * (1f - u));

            pivot.rotation =
                Quaternion.Euler(0, 0, spin * u);

            return u < 1f;
        }
        // <변경부분> 비행용 전용 머티리얼
        private Material[] ownedMaterials;

        public void Dispose()
        {
            // 복제한 머티리얼만 제거
            if (ownedMaterials != null)
            {
                foreach (var mat in ownedMaterials)
                {
                    if (mat != null)
                    {
                        Object.Destroy(mat);
                    }
                }

                ownedMaterials = null;
            }

            // 기존 복제 메시 제거
            if (owned)
            {
                Object.Destroy(owned);
            }

            owned = null;
        }
    }
}
