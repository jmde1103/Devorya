using System.Collections.Generic;
using UnityEngine;

// 구면 삼각망의 쌍대 셀. 육각형 사이의 12개 오각형은 구면을 닫는 연결부입니다.
public static class HexagonalShieldMesh
{
    public static Mesh Build(int subdivisions)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3> { new(-1,t,0),new(1,t,0),new(-1,-t,0),new(1,-t,0),
            new(0,-1,t),new(0,1,t),new(0,-1,-t),new(0,1,-t),new(t,0,-1),new(t,0,1),new(-t,0,-1),new(-t,0,1) };
        for (int i=0;i<v.Count;i++) v[i]=v[i].normalized;
        var f=new List<int> {0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,
            3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
        for(int level=0;level<Mathf.Clamp(subdivisions,1,3);level++)
        {
            var cache=new Dictionary<long,int>(); var next=new List<int>();
            int Mid(int a,int b) { long key=((long)Mathf.Min(a,b)<<32)|(uint)Mathf.Max(a,b);
                if(cache.TryGetValue(key,out int result))return result;
                result=v.Count;v.Add((v[a]+v[b]).normalized);cache.Add(key,result);return result; }
            for(int i=0;i<f.Count;i+=3) {int a=f[i],b=f[i+1],c=f[i+2],ab=Mid(a,b),bc=Mid(b,c),ca=Mid(c,a);
                next.AddRange(new[]{a,ab,ca,b,bc,ab,c,ca,bc,ab,bc,ca});} f=next;
        }
        var cells=new List<Vector3>[v.Count]; for(int i=0;i<v.Count;i++)cells[i]=new List<Vector3>(6);
        for(int i=0;i<f.Count;i+=3) {Vector3 c=(v[f[i]]+v[f[i+1]]+v[f[i+2]]).normalized;
            cells[f[i]].Add(c);cells[f[i+1]].Add(c);cells[f[i+2]].Add(c);}
        var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();
        var centers=new List<Vector4>();var indices=new List<int>();
        for(int i=0;i<v.Count;i++)
        {
            Vector3 n=v[i], tangent=Vector3.Cross(n,Mathf.Abs(n.y)>.9f?Vector3.right:Vector3.up).normalized;
            Vector3 bitangent=Vector3.Cross(n,tangent);var ring=cells[i];
            ring.Sort((a,b)=>Mathf.Atan2(Vector3.Dot(a,bitangent),Vector3.Dot(a,tangent)).CompareTo(
                Mathf.Atan2(Vector3.Dot(b,bitangent),Vector3.Dot(b,tangent))));
            Vector3 center=n;
            void Add(Vector3 position,float edge) {vertices.Add(position.normalized);normals.Add(n);uv.Add(new Vector2(edge,i*.6180339f%1));
                centers.Add(new Vector4(center.x,center.y,center.z,(n.y+1)*.5f));}
            // 적은 패널에서도 둥근 외곽을 유지하도록 각 부채꼴을 구면 위에서 세분합니다.
            for(int j=0;j<ring.Count;j++)
            {
                Vector3 a=center,b=Vector3.Lerp(center,ring[j],.96f).normalized,c=Vector3.Lerp(center,ring[(j+1)%ring.Count],.96f).normalized;
                int first=vertices.Count;
                Add(a,0);Add(b,1);Add(c,1);Add((a+b).normalized,.5f);Add((b+c).normalized,1);Add((c+a).normalized,.5f);
                foreach(int index in new[]{0,3,5,3,1,4,5,4,2,3,4,5})indices.Add(first+index);
            }
        }
        var mesh=new Mesh {name="HexagonalShieldCells"};mesh.SetVertices(vertices);mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);mesh.SetUVs(1,centers);mesh.SetTriangles(indices,0);
        // GPU 파편 이동을 포함하는 보수적 경계. 스케일은 Transform이 담당합니다.
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*12f);return mesh;
    }
}
