using System;
using System.IO;
using System.Text;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
public static class TapeAppearanceChecks
{
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Call(object o,string name,params object[] args){o.GetType().GetMethod(name,Private).Invoke(o,args);}
    [MenuItem("Tape/检查表面明暗与完整回归")]
    public static void Run()
    {
        var report=new StringBuilder();int nu=TapeStripMesh.SegLength+1,nv=TapeStripMesh.SegWidth+1,grid=nu*nv;
        var normals=new Vector3[grid*2+16];var scratch=new Vector3[grid];
        for(int i=0;i<nu;i++)for(int j=0;j<nv;j++)normals[i*nv+j]=(Vector3.right+Vector3.up*(((i/2+j/2)%2==0)?0.15f:-0.15f)).normalized;
        for(int i=grid;i<normals.Length;i++)normals[i]=Vector3.forward;
        float before=Variation(normals,nu,nv);TapeNormals.SmoothFront(normals,scratch,1f);float after=Variation(normals,nu,nv);TapeNormals.SmoothFront(normals,scratch,1f,grid);
        Require(after<before*0.65f,"Normal variation was not reduced");
        for(int i=0;i<grid;i++)Require(Mathf.Abs(normals[i].magnitude-1f)<0.0001f,"Normals not unit length");
        for(int i=grid;i<normals.Length;i++)Require(normals[i]==Vector3.forward,"Thickness normals changed");
        for(int i=0;i<nu;i++)for(int j=0;j<nv;j++)normals[i*nv+j]=i<nu/2?Vector3.right:Vector3.up;
        TapeNormals.SmoothFront(normals,scratch,1f);
        Require(Vector3.Angle(normals[(nu/2-1)*nv+nv/2],Vector3.right)<0.1f&&Vector3.Angle(normals[(nu/2)*nv+nv/2],Vector3.up)<0.1f,"Sharp crease blurred");
        report.AppendLine("PASS front normal variation: "+before.ToString("F2")+" -> "+after.ToString("F2")+"; unit length; separate walls and sharp fold preserved");
        TapeWrapChecks.Run();report.AppendLine("PASS cross-edge/corner, free collision, drag, three-target material/fade/placement regressions");
        string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Validation"));Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"appearance-report.txt"),report.ToString());Debug.Log(report.ToString());
    }
    static float Variation(Vector3[] n,int nu,int nv)
    {float sum=0;for(int i=1;i<nu;i++)for(int j=1;j<nv;j++){int k=i*nv+j;sum+=Vector3.Angle(n[k],n[k-1])+Vector3.Angle(n[k],n[k-nv]);}return sum;}
    public static void Render()
    {
        string clone="Assets/__TapeVisual_"+Guid.NewGuid().ToString("N")+".unity";
        AssetDatabase.CopyAsset("Assets/Scenes/main.unity",clone);Scene original=SceneManager.GetActiveScene(),scene=EditorSceneManager.OpenScene(clone,OpenSceneMode.Additive);SceneManager.SetActiveScene(scene);
        try
        {
            TapeDemoController ctrl=null;Camera camera=null;
            foreach(GameObject root in scene.GetRootGameObjects()){if(ctrl==null)ctrl=root.GetComponentInChildren<TapeDemoController>();if(camera==null)camera=root.GetComponentInChildren<Camera>();}
            ctrl.viewCamera=camera;var switcher=ctrl.materialSwitcher;Call(switcher,"Awake");Call(ctrl,"Awake");
            Vector2[] expected={new Vector2(3,1.125f),new Vector2(2,0.75f),new Vector2(2.5f,0.9375f)};
            for(int i=0;i<3;i++){switcher.SetIndex(i);Require((switcher.CurrentBaseTiling-expected[i]).sqrMagnitude<1e-8f,"Scene material density mismatch");switcher.SetTilingMultiplier(1.5f);Require((switcher.target.sharedMaterial.mainTextureScale-expected[i]*1.5f).sqrMagnitude<1e-8f,"Material multiplier mismatch");}
            switcher.SetTilingMultiplier(1f);switcher.SetIndex(0);
            ctrl.cubeSurface.gameObject.SetActive(false);ctrl.sphereSurface.gameObject.SetActive(false);Physics.SyncTransforms();
            var mc=ctrl.meshSurface.GetComponentInChildren<MeshCollider>();RaycastHit hit;mc.Raycast(new Ray(mc.bounds.center+Vector3.forward*2f,Vector3.back),out hit,4f);
            bool found=false;foreach(float angle in new[]{0f,30f,75f}){ITapeSurface s;if(ctrl.PreparePlacement(hit,angle,out s)){ctrl.AdhereAtHit(hit,angle);found=true;break;}}
            Require(found,"No anchor");Call(ctrl,"TickState",1f);Call(ctrl,"Redraw");switcher.SetAlpha(1);
            camera.transform.position=mc.bounds.center+Vector3.forward*1.1f+Vector3.up*0.07f;camera.transform.LookAt(hit.point);camera.fieldOfView=35;camera.nearClipPlane=0.01f;
            var renderer=ctrl.GetComponent<Renderer>();var mesh=ctrl.GetComponent<MeshFilter>().sharedMesh;var positions=mesh.vertices;var saved=(Vector3[])positions.Clone();var smoothNormals=mesh.normals;var rawNormals=new Vector3[smoothNormals.Length];int[] offsets,list;var tri=mesh.triangles;TapeNormals.Prepare(tri,positions.Length,out offsets,out list);TapeNormals.Apply(positions,tri,offsets,list,rawNormals);
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Validation/appearance-comparison"));Directory.CreateDirectory(dir);
            var current=renderer.sharedMaterial;var old=new Material(current);old.mainTextureScale=new Vector2(10,3.75f);renderer.sharedMaterial=old;mesh.normals=rawNormals;Save(camera,Path.Combine(dir,"01-before.png"));
            renderer.sharedMaterial=current;Save(camera,Path.Combine(dir,"02-density-only.png"));
            mesh.normals=smoothNormals;Save(camera,Path.Combine(dir,"03-after.png"));
            var white=new Material(current);white.mainTexture=Texture2D.whiteTexture;white.SetFloat("_NoiseStrength",0f);renderer.sharedMaterial=white;Save(camera,Path.Combine(dir,"04-white-after.png"));
            var finalPositions=mesh.vertices;
            for(int i=0;i<positions.Length;i++)Require(finalPositions[i]==saved[i],"Appearance treatment moved contact vertices");
            File.WriteAllText(Path.Combine(dir,"info.txt"),"PASS identical vertex positions for before/after; only normals and material tiling differ. Three per-material densities and x1.5 renderer tiling verified.\n");Debug.Log("PASS appearance comparison and material densities");
        }
        finally{SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scene,true);AssetDatabase.DeleteAsset(clone);}
    }
    static void Save(Camera camera,string path)
    {
        var rt=new RenderTexture(1200,900,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1200,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,900),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
    }
}
