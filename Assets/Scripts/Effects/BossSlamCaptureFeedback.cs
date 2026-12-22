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

    public static void Play(System.Collections.Generic.List<Piece> pieces, Vector3 center)
    {
        if (pieces.Count == 0) return;
        var prefab = PixelHitEffect.Load(true);
        if (!prefab) return;
        pieces.Sort((a,b) => a.transform.position.x.CompareTo(b.transform.position.x));
        float gap = prefab.Gap(pieces.Count);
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
                    copy=new Flight();
                    copy.Init(source,fx.transform,p.CurrentTile.transform.position-center,i);
                }
                fx.Begin(previous,i*gap,i==0,(pieces.Count-1)*gap,copy);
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
        Vector3 delta, origin;
        float arc, spin;
        public void Init(Renderer source, Transform root, Vector3 radial, int index)
        {
            var anchor=new GameObject("Slam Flight");
            pivot=anchor.transform;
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
            draw.sharedMaterials=source.sharedMaterials;
            var block=new MaterialPropertyBlock();
            source.GetPropertyBlock(block);
            draw.SetPropertyBlock(block);
            draw.sortingLayerName="Piece";
            draw.sortingOrder=14000+index;
            origin=pivot.position;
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
            delta=direction*distance*1.18f;
            arc=distance*(direction.y < -.5f ? .10f : .25f);
            spin=(direction.x<0?1:-1)*Rng.Next(350,570);
        }

        public bool Animate(float t,float duration)
        {
            if (!pivot) return false;
            if (t<=.035f) return true;
            float u=Mathf.Clamp01((t-.035f)/duration);
            pivot.position=origin+delta*u+Vector3.up*(4f*arc*u*(1f-u));
            pivot.rotation=Quaternion.Euler(0,0,spin*u);
            return u<1f;
        }
        public void Dispose()
        {
            if (owned) Object.Destroy(owned);
            owned=null;
        }
    }
}
