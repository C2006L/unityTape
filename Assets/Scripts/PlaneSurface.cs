using UnityEngine;

/// <summary>
/// 平面目标：Cube 上离胶布最近的那个面。u 沿面内一条切向走，v 沿另一条切向走。
/// </summary>
public class PlaneSurface : ITapeSurface
{
    Vector3 center;      // 胶布条带的中心（贴面位置）
    Vector3 normal;
    Vector3 lengthDir;   // 长度方向（切平面内）
    Vector3 widthDir;    // 宽度方向（切平面内）
    float length;
    float width;
    Vector3 boxCenter, halfWorld;
    Vector3[] grid, gridNormals;
    Matrix4x4 cachedMatrix;Vector3 cachedProbe,cachedHint;Transform cachedTarget;
    Vector3[] axes = new Vector3[3];

    public float Length { get { return length; } }

    /// <summary>probe：胶布当前位置，用来决定贴在面内的哪一块。</summary>
    public void Setup(Transform cube, Vector3 probe, Vector3 tangentHint, float stripLength, float stripWidth)
    {
        if(grid!=null && cachedTarget==cube && cachedMatrix==cube.localToWorldMatrix && (probe-cachedProbe).sqrMagnitude<1e-10f && (tangentHint-cachedHint).sqrMagnitude<1e-10f && length==stripLength && width==stripWidth)return;
        cachedTarget=cube;cachedMatrix=cube.localToWorldMatrix;cachedProbe=probe;cachedHint=tangentHint;
        length = stripLength;
        width = stripWidth;

        BoxCollider box = cube.GetComponent<BoxCollider>();
        Vector3 half = box != null ? box.size * 0.5f : Vector3.one * 0.5f;
        Vector3 origin = box != null ? box.center : Vector3.zero;
        Vector3 local = cube.InverseTransformPoint(probe) - origin;
        // Coordinates and extents must both be in local space; scaling happens once.
        float rx = Mathf.Abs(local.x) / Mathf.Max(half.x, 1e-4f);
        float ry = Mathf.Abs(local.y) / Mathf.Max(half.y, 1e-4f);
        float rz = Mathf.Abs(local.z) / Mathf.Max(half.z, 1e-4f);
        int axis = rx >= ry && rx >= rz ? 0 : (ry >= rz ? 1 : 2);
        Vector3 nLocal = Vector3.zero;
        nLocal[axis] = local[axis] >= 0f ? 1f : -1f;
        normal = cube.localToWorldMatrix.inverse.transpose.MultiplyVector(nLocal).normalized;
        Vector3 faceCenter = cube.TransformPoint(origin + Vector3.Scale(nLocal, half));

        // 长度方向：取“相机水平方向”在该面上的投影 → 屏幕上看起来是横贴的
        lengthDir = Vector3.ProjectOnPlane(tangentHint, normal);
        if (lengthDir.sqrMagnitude < 0.02f) lengthDir = Vector3.ProjectOnPlane(Vector3.forward, normal);
        if (lengthDir.sqrMagnitude < 0.02f) lengthDir = Vector3.ProjectOnPlane(Vector3.right, normal);
        lengthDir.Normalize();
        widthDir = Vector3.Cross(normal, lengthDir).normalized;

        boxCenter = cube.TransformPoint(origin);
        for(int k=0;k<3;k++) { Vector3 axisVector=Vector3.zero;axisVector[k]=1f;Vector3 axisWorld=cube.TransformVector(axisVector);axes[k]=axisWorld.normalized;halfWorld[k]=half[k]*axisWorld.magnitude; }
        Vector3 anchor=local;
        for(int k=0;k<3;k++) anchor[k]=k==axis?nLocal[k]*half[k]:Mathf.Clamp(anchor[k],-half[k],half[k]);
        center=cube.TransformPoint(origin+anchor);
        BuildContactGrid();
    }

    public float DistanceTo(Vector3 worldPoint)
    {
        Vector3 p = worldPoint - center;
        float n = Vector3.Dot(p, normal);
        float dl = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(p, lengthDir)) - length * 0.5f);
        float dw = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(p, widthDir)) - width * 0.5f);
        return Mathf.Sqrt(n * n + dl * dl + dw * dw);
    }

    /// <summary>返回精确落在平面上的点；离面净距由 TapeShape 统一加。</summary>
    void RawSample(float u, float v, out Vector3 position, out Vector3 normalOut)
    {
        Vector3 delta=lengthDir*((u-0.5f)*length)+widthDir*((v-0.5f)*width);
        float remaining=delta.magnitude;Vector3 direction=remaining>1e-8f?delta/remaining:lengthDir;
        position=center;normalOut=normal;
        for(int step=0;step<12 && remaining>0.000001f;step++)
        {
            float travel=remaining;int edge=-1;float edgeSign=1f;
            for(int k=0;k<3;k++)
            {
                if(Mathf.Abs(Vector3.Dot(axes[k],normalOut))>0.99f)continue;
                float speed=Vector3.Dot(direction,axes[k]);if(Mathf.Abs(speed)<1e-7f)continue;
                float sign=Mathf.Sign(speed);
                float distance=(sign*halfWorld[k]-Vector3.Dot(position-boxCenter,axes[k]))/speed;
                if(distance>=-0.00001f && distance<travel){travel=Mathf.Max(0,distance);edge=k;edgeSign=sign;}
            }
            position+=direction*travel;remaining-=travel;
            if(edge<0)break;
            Vector3 nextNormal=axes[edge]*edgeSign;
            float crossing=Vector3.Dot(direction,nextNormal);
            direction=(direction-nextNormal*crossing-normalOut*crossing).normalized;
            normalOut=nextNormal;
        }
    }
    void BuildContactGrid()
    {
        int nu=TapeStripMesh.SegLength,nv=TapeStripMesh.SegWidth;
        grid=new Vector3[(nu+1)*(nv+1)];gridNormals=new Vector3[grid.Length];
        for(int i=0;i<=nu;i++)for(int j=0;j<=nv;j++)RawSample(i/(float)nu,j/(float)nv,out grid[i*(nv+1)+j],out gridNormals[i*(nv+1)+j]);
        // A triangle straddling a crease is a chord. Give each real render triangle
        // a separating box-face plane; adjusting one coordinate preserves the others.
        for(int pass=0;pass<3;pass++)for(int i=0;i<nu;i++)for(int j=0;j<nv;j++)
        {int a=i*(nv+1)+j,b=a+1,c=a+nv+1,d=c+1;ClearTriangle(a,b,c);ClearTriangle(b,d,c);}
    }
    void ClearTriangle(int a,int b,int c)
    {
        float best=float.MaxValue;int axis=0;float sign=1;
        for(int k=0;k<3;k++)for(int signIndex=0;signIndex<2;signIndex++)
        {
            float side=signIndex==0?-1f:1f;
            float minimum=Mathf.Min(Vector3.Dot(grid[a]-boxCenter,axes[k])*side,Mathf.Min(Vector3.Dot(grid[b]-boxCenter,axes[k])*side,Vector3.Dot(grid[c]-boxCenter,axes[k])*side));
            float required=Mathf.Max(0,halfWorld[k]-minimum);
            if(required<best){best=required;axis=k;sign=side;}
        }
        if(best<0.000001f)return;
        Push(a,axis,sign);Push(b,axis,sign);Push(c,axis,sign);
    }
    void Push(int index,int axis,float sign)
    {float deficit=halfWorld[axis]+0.00015f-Vector3.Dot(grid[index]-boxCenter,axes[axis])*sign;if(deficit>0)grid[index]+=axes[axis]*sign*deficit;}
    public void ConstrainMesh(Vector3[] vertices,Matrix4x4 worldToLocal,int[] triangles)
    {
        Matrix4x4 localToWorld=worldToLocal.inverse;
        Vector3[] saved=grid;grid=vertices;
        for(int i=0;i<vertices.Length;i++)vertices[i]=localToWorld.MultiplyPoint3x4(vertices[i]);
        for(int pass=0;pass<3;pass++)for(int i=0;i<triangles.Length;i+=3)ClearTriangle(triangles[i],triangles[i+1],triangles[i+2]);
        for(int i=0;i<vertices.Length;i++)vertices[i]=worldToLocal.MultiplyPoint3x4(vertices[i]);
        grid=saved;
    }
    public void Sample(float u,float v,out Vector3 position,out Vector3 normalOut)
    {
        int nu=TapeStripMesh.SegLength,nv=TapeStripMesh.SegWidth;
        float x=Mathf.Clamp01(u)*nu,y=Mathf.Clamp01(v)*nv;int i=Mathf.Min((int)x,nu-1),j=Mathf.Min((int)y,nv-1);float s=x-i,t=y-j;
        int a=i*(nv+1)+j,b=a+1,c=a+nv+1,d=c+1;
        position=s+t<=1?grid[a]*(1-s-t)+grid[c]*s+grid[b]*t:grid[d]*(s+t-1)+grid[b]*(1-s)+grid[c]*(1-t);
        normalOut=(s+t<=1?gridNormals[a]*(1-s-t)+gridNormals[c]*s+gridNormals[b]*t:gridNormals[d]*(s+t-1)+gridNormals[b]*(1-s)+gridNormals[c]*(1-t)).normalized;
    }
}
