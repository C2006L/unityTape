using System;
using System.IO;
using System.Text;
using System.Reflection;
using UnityEngine;
using UnityEditor;
public static class TapeWrapChecks
{
    [MenuItem("Tape/检查跨棱贴合与完整回归")]
    public static void Run()
    {
        var log=new StringBuilder();var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);Mesh mesh=null;
        try
        {
            cube.transform.position=new Vector3(30,20,10);cube.transform.rotation=Quaternion.Euler(17,31,9);cube.transform.localScale=new Vector3(1.1f,0.8f,1.2f);
            mesh=TapeStripMesh.Build(0.4f,0.15f,0f);var uv=mesh.uv;var tri=mesh.triangles;int grid=(TapeStripMesh.SegLength+1)*(TapeStripMesh.SegWidth+1),cases=0;
            float[] us=new float[uv.Length],vs=new float[uv.Length],xs=new float[uv.Length];var originalVertices=mesh.vertices;
            for(int i=0;i<uv.Length;i++){us[i]=uv[i].x;vs[i]=uv[i].y;xs[i]=originalVertices[i].x;}
            for(int face=0;face<6;face++)for(int location=0;location<4;location++)foreach(float angle in new[]{0f,45f,90f})
            {
                int axis=face/2,b=(axis+1)%3,c=(axis+2)%3;Vector3 anchor=Vector3.zero;anchor[axis]=face%2==0?0.5f:-0.5f;
                anchor[b]=location%2==0?0.49f:-0.49f;anchor[c]=location>=2?0.49f:0f;
                Vector3 n=Vector3.zero;n[axis]=Mathf.Sign(anchor[axis]);n=cube.transform.TransformDirection(n);
                Vector3 t=Vector3.zero;t[b]=1;t=Quaternion.AngleAxis(angle,n)*cube.transform.TransformDirection(t);
                var surface=new PlaneSurface();surface.Setup(cube.transform,cube.transform.TransformPoint(anchor)+n*0.0001f,t,0.4f,0.15f);
                Vector3[] points=new Vector3[uv.Length];bool across=false;
                for(int i=0;i<uv.Length;i++){Vector3 p,outward;surface.Sample(uv[i].x,uv[i].y,out p,out outward);points[i]=p+outward*0.0008f;if(Vector3.Dot(outward,n)<0.5f)across=true;}
                Vector3[] free=new Vector3[points.Length];
                for(int i=0;i<free.Length;i++){Vector3 p,n1;surface.Sample(us[i],vs[i],out p,out n1);free[i]=p+n1*(0.025f+0.05f*us[i]+xs[i]);}
                foreach(float progress in new[]{0.25f,0.5f,1f})
                {
                TapeShape.Apply(mesh,Matrix4x4.identity,surface,free,us,vs,xs,points,0.0008f,0.16f,progress,0,0,0.4f,0.15f,0,new TapeDetail(),tri);
                if(!across)throw new Exception("Did not cross edge "+face+" "+location+" "+angle);
                for(int i=0;i<tri.Length;i+=3)
                {
                    int a=tri[i],bb=tri[i+1],cc=tri[i+2];if(a>=grid||bb>=grid||cc>=grid)continue;
                    for(int j=0;j<4;j++)
                    {
                        Vector3 p=j==0?(points[a]+points[bb]+points[cc])/3f:j==1?(points[a]+points[bb])*0.5f:j==2?(points[a]+points[cc])*0.5f:(points[bb]+points[cc])*0.5f;
                        Vector3 q=cube.transform.InverseTransformPoint(p);
                        float outside=Mathf.Max(Mathf.Abs(q.x)-0.5f,Mathf.Max(Mathf.Abs(q.y)-0.5f,Mathf.Abs(q.z)-0.5f));
                        if(outside< -0.0001f)throw new Exception("Edge triangle penetrates "+outside+" face="+face+" location="+location+" angle="+angle);
                    }
                }
                }
                cases++;
            }
            var tape=new GameObject("FreeCollisionTest");var cameraObject=new GameObject("FreeCollisionCamera");Mesh freeMesh=null;
            try
            {
                var camera=cameraObject.AddComponent<Camera>();camera.transform.position=cube.transform.position+cube.transform.forward*3f;camera.transform.LookAt(cube.transform.position);
                tape.transform.position=cube.transform.position+cube.transform.forward*0.56f;
                var ctrl=tape.AddComponent<TapeDemoController>();ctrl.cubeSurface=cube.transform;ctrl.viewCamera=camera;
                Physics.SyncTransforms();
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(TapeDemoController).GetMethod("Awake",flags).Invoke(ctrl,null);freeMesh=tape.GetComponent<MeshFilter>().sharedMesh;
                var free=(Vector3[])typeof(TapeDemoController).GetField("freeWorld",flags).GetValue(ctrl);
                foreach(Vector3 point in free)
                {
                    Vector3 q=cube.transform.InverseTransformPoint(point);
                    if(Mathf.Abs(q.x)<0.4999f&&Mathf.Abs(q.y)<0.4999f&&Mathf.Abs(q.z)<0.4999f)throw new Exception("Free strip still inside box");
                }
                log.AppendLine("PASS free strip collision: actual curled vertices moved outside box before adhesion");
            }
            finally{UnityEngine.Object.DestroyImmediate(tape);UnityEngine.Object.DestroyImmediate(cameraObject);if(freeMesh!=null)UnityEngine.Object.DestroyImmediate(freeMesh);}
            log.AppendLine("PASS "+cases+" rotated/nonuniform box edge and corner placements at 0/45/90 degrees; three adhesion phases, triangle centroids and edges outside solid");
        }
        catch(Exception e){log.AppendLine("FAIL "+e);Save(log);throw;}
        finally{UnityEngine.Object.DestroyImmediate(cube);if(mesh!=null)UnityEngine.Object.DestroyImmediate(mesh);}
        TapeDragMotionChecks.Run();log.AppendLine("PASS drag and full three-target regression");Save(log);Debug.Log(log.ToString());
    }
    static void Save(StringBuilder log){string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Validation"));Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"wrap-report.txt"),log.ToString());}
}
