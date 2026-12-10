using System;
using System.IO;
using System.Text;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

// Loads a temporary additive copy of the real scene; never saves or replaces the user's scene.
public static class TapeAcceptanceChecks
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static StringBuilder report;
    static int geometryChecks, blockedRequests;
    static object Read(object o,string name) { return o.GetType().GetField(name,Private).GetValue(o); }
    static void Call(object o,string name,params object[] args) { o.GetType().GetMethod(name,Private).Invoke(o,args); }
    static void Require(bool condition,string message) { if(!condition) throw new Exception(message); }
    static void Frame(TapeDemoController ctrl,float dt)
    {
        bool draw=(bool)ctrl.GetType().GetMethod("TickState",Private).Invoke(ctrl,new object[]{dt});
        if(draw) { if(ctrl.CanDrag) Call(ctrl,"UpdateFreePose"); Call(ctrl,"Redraw"); }
        ctrl.materialSwitcher.SetAlpha((float)Read(ctrl,"alpha"));
    }
    static void Advance(TapeDemoController ctrl,float seconds) { for(int i=0;i<Mathf.CeilToInt(seconds/0.02f);i++) Frame(ctrl,0.02f); }
    static T Find<T>(Scene scene) where T:Component
    {
        foreach(GameObject root in scene.GetRootGameObjects())
        { var item=root.GetComponentInChildren<T>(true);if(item!=null)return item; }
        throw new Exception("Missing scene component "+typeof(T).Name);
    }
    [MenuItem("Tape/运行完整验收检查（三类物体）")]
    public static void Run()
    {
        if(EditorApplication.isPlaying) { Debug.LogError("请退出 Play 后运行验收检查");return; }
        report=new StringBuilder("Tape acceptance checks - "+DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm:ss zzz")+"\n");
        geometryChecks=blockedRequests=0;
        Scene scene=default(Scene);string clonePath="Assets/__TapeAcceptance_"+Guid.NewGuid().ToString("N")+".unity";Mesh generated=null;TapeMaterialSwitcher switcher=null;
        try
        {
            // Retain the existing independent surface checks, including rejected irregular locations.
            TapeSurfaceRegression.Run();
            Require(AssetDatabase.CopyAsset("Assets/Scenes/main.unity",clonePath),"Could not copy main scene");
            scene=EditorSceneManager.OpenScene(clonePath,OpenSceneMode.Additive);
            var ctrl=Find<TapeDemoController>(scene);switcher=ctrl.GetComponent<TapeMaterialSwitcher>();
            ctrl.viewCamera=Find<Camera>(scene);Call(switcher,"Awake");Call(ctrl,"Awake");
            generated=ctrl.GetComponent<MeshFilter>().sharedMesh;
            var ui=Find<TapeUiPanel>(scene);Call(ui,"Awake");Call(ui,"Start");
            Physics.SyncTransforms();
            Require(switcher.Count>=3,"Need three scene materials");
            for(int i=0;i<3;i++)
            {
                Require(switcher.materials[i]!=null && switcher.materials[i].mainTexture!=null,"Missing material texture");
                Require(switcher.materials[i].mainTexture.wrapMode==TextureWrapMode.Repeat,"Texture must repeat");
            }
            report.AppendLine("PASS real scene: controller, camera, UI, three textured Repeat materials wired");
            RaycastHit[] hits=new RaycastHit[3];float[] angles=new float[3];
            Transform[] roots={ctrl.cubeSurface,ctrl.sphereSurface,ctrl.meshSurface};
            for(int target=0;target<3;target++)
            {
                Require(roots[target]!=null,"Required target missing: "+target);
                Collider collider=roots[target].GetComponentInChildren<Collider>();
                if(target==2) collider=roots[target].GetComponentInChildren<MeshCollider>();
                Require(collider!=null,"Collider missing: "+target);
                Require(FindPlacement(ctrl,collider,target,out hits[target],out angles[target]),"No valid placement on target "+target);
            }
            for(int target=0;target<3;target++)
            {
                string name=target==0?"Cube":target==1?"Sphere":"Irregular";
                for(int material=0;material<3;material++)
                {
                    switcher.SetIndex(material);CheckMaterial(switcher,material);
                    Vector3 initialCenter=Vector3.zero;
                    if(material==0) ctrl.AdhereAtHit(hits[target],angles[target]);else ctrl.AdhereTape();
                    Require(ctrl.IsAnimating,"Paste did not start: "+name);
                    Require((float)Read(ctrl,"alpha")==0f,"Paste must begin transparent");
                    CheckControls(ui,ctrl);
                    float previousAlpha=0f;
                    for(int f=0;f<40;f++)
                    {
                        Frame(ctrl,0.02f);
                        float alpha=(float)Read(ctrl,"alpha");Require(alpha>=previousAlpha-0.0001f,"Adhesion alpha regressed");previousAlpha=alpha;
                        if(f==9)
                        {
                            BlockConflicts(ctrl,hits[(target+1)%3],angles[(target+1)%3]);
                            // Changing actual dropdown material during a fade must retain alpha and geometry.
                            ui.dropdown.onValueChanged.Invoke((material+1)%3);CheckMaterial(switcher,(material+1)%3);
                            Require(Mathf.Abs(switcher.target.sharedMaterial.color.a-alpha)<0.0001f,"Material swap reset fade");
                            switcher.SetIndex(material);
                        }
                        if(f==9||f==19||f==39) CheckContact(ctrl,roots[target].GetComponentInChildren<Collider>(),hits[target].normal,name+" adhere "+f);
                    }
                    // Avoid a rounding-dependent extra frame at duration boundary.
                    if(ctrl.IsAnimating) Frame(ctrl,0.02f);
                    Require(ctrl.CanDetach && (float)Read(ctrl,"alpha")>0.999f,"Paste not complete");CheckControls(ui,ctrl);
                    var surface=(ITapeSurface)Read(ctrl,"target");Vector3 p,n;surface.Sample(0.5f,0.5f,out p,out n);initialCenter=p;
                    ctrl.SwitchTarget();ctrl.SelectTarget((target+1)%3);
                    Require(Vector3.Distance(SampleCenter(ctrl),initialCenter)<0.00001f,"Attached strip changed target");
                    // Material changes and all tiling buttons must update the real renderer immediately.
                    for(int m=0;m<3;m++){ui.dropdown.onValueChanged.Invoke(m);CheckMaterial(switcher,m);}
                    ui.tiling15.onClick.Invoke();Require(Mathf.Abs(switcher.TilingMultiplier-1.5f)<0.001f,"Tiling UI failed");
                    ui.tiling1.onClick.Invoke();switcher.SetIndex(material);
                    ctrl.DetachTape();Require(ctrl.IsAnimating,"Detach did not start");CheckControls(ui,ctrl);
                    previousAlpha=1f;
                    for(int f=0;f<40;f++)
                    {
                        Frame(ctrl,0.02f);
                        float alpha=(float)Read(ctrl,"alpha");Require(alpha<=previousAlpha+0.0001f,"Detach alpha increased");previousAlpha=alpha;
                        if(f==4)BlockConflicts(ctrl,hits[(target+1)%3],angles[(target+1)%3]);
                        if(f==9||f==24)CheckContact(ctrl,roots[target].GetComponentInChildren<Collider>(),hits[target].normal,name+" detach "+f);
                    }
                    if(ctrl.IsAnimating)Frame(ctrl,0.02f);
                    Require(ctrl.CanPaste && (float)Read(ctrl,"alpha")==0f,"Detached strip must disappear");
                    Advance(ctrl,0.7f);
                    Require(ctrl.CanDrag && (float)Read(ctrl,"alpha")>0.999f,"New strip did not respawn");CheckControls(ui,ctrl);
                    Require(Vector3.Distance(SampleCenter(ctrl),initialCenter)<0.0001f,"Repeat anchor drift");
                    report.AppendLine("PASS "+name+" material="+material+": fade, contact, 3 material swaps, tiling, detach, respawn, repeat-ready");
                }
                ctrl.SelectTarget((target+1)%3);Require(ctrl.selectedIndex==(target+1)%3,"Idle target selection failed");
            }
            // Box edge must be rejected rather than moving the confirmed anchor silently.
            var box=ctrl.cubeSurface.GetComponent<Collider>();RaycastHit edge;
            Vector3 corner=ctrl.cubeSurface.TransformPoint(new Vector3(0.49f,0.49f,0.5f));
            Vector3 outward=ctrl.cubeSurface.forward;
            Require(box.Raycast(new Ray(corner+outward,-outward),out edge,2f),"Edge test ray missed");
            ITapeSurface preview;Require(ctrl.PreparePlacement(edge,0,out preview),"Box edge wrap rejected");
            report.AppendLine("PASS box edge wraps across faces; unsafe irregular regions checked by surface regression");
            report.AppendLine("PASS total: 3 required targets x 3 material cycles; blocked requests="+blockedRequests+"; geometry checkpoints="+geometryChecks);
            report.AppendLine("Checks use actual scene assets and 20 ms state steps. Visual screenshots are a separate check; no claim of exhaustive arbitrary-surface support.");
            Save();Debug.Log(report.ToString());
        }
        catch(Exception e){report.AppendLine("FAIL "+e);Save();Debug.LogError(report.ToString());throw;}
        finally
        {
            if(switcher!=null){var material=Read(switcher,"current") as Material;if(material!=null)UnityEngine.Object.DestroyImmediate(material);}
            if(scene.IsValid())EditorSceneManager.CloseScene(scene,true);
            AssetDatabase.DeleteAsset(clonePath);
            if(generated!=null)UnityEngine.Object.DestroyImmediate(generated);
        }
    }
    static Vector3 SampleCenter(TapeDemoController ctrl){Vector3 p,n;((ITapeSurface)Read(ctrl,"target")).Sample(0.5f,0.5f,out p,out n);return p;}
    static void Save(){string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Validation"));Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"acceptance-report.txt"),report.ToString());}
    static bool FindPlacement(TapeDemoController ctrl,Collider collider,int target,out RaycastHit chosen,out float angle)
    {
        chosen=default(RaycastHit);angle=0f;
        Vector3[] dirs=target==2?new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right,Vector3.up}:new[]{Vector3.forward,Vector3.right,Vector3.up};
        foreach(Vector3 dir in dirs)
        {
            RaycastHit hit;if(!collider.Raycast(new Ray(collider.bounds.center+dir*2f,-dir),out hit,4f))continue;
            foreach(float a in new[]{0f,30f,75f}){ITapeSurface s;if(ctrl.PreparePlacement(hit,a,out s)){chosen=hit;angle=a;return true;}}
        }
        return false;
    }
    static void CheckMaterial(TapeMaterialSwitcher s,int index)
    {
        Require(s.Index==index,"Material index did not change");Require(s.target.sharedMaterial.mainTexture==s.materials[index].mainTexture,"Renderer texture not updated");
        Vector2 tiling=Vector2.Scale(s.baseTiling,Vector2.one*s.TilingMultiplier);
        Require((s.target.sharedMaterial.mainTextureScale-tiling).sqrMagnitude<0.00001f,"Tiling not applied");
    }
    static void CheckControls(TapeUiPanel ui,TapeDemoController ctrl)
    {
        Call(ui,"LateUpdate");var paste=(Button)Read(ui,"pasteButton");var detach=(Button)Read(ui,"detachButton");
        Require(paste!=null&&detach!=null&&ui.switchTarget!=null,"Missing action button wiring");
        Require(paste.interactable==ctrl.CanPaste&&detach.interactable==ctrl.CanDetach&&ui.switchTarget.interactable==ctrl.CanSwitchTarget,"Button permissions mismatch state");
    }
    static void BlockConflicts(TapeDemoController ctrl,RaycastHit other,float angle)
    {
        object state=Read(ctrl,"state"),target=Read(ctrl,"target");int index=ctrl.selectedIndex;
        float timer=(float)Read(ctrl,"timer"),progress=(float)Read(ctrl,"progress");Vector3 position=ctrl.transform.position;
        var before=ctrl.GetComponent<MeshFilter>().sharedMesh.vertices;
        for(int i=0;i<10;i++)
        {
            ctrl.SwitchTarget();ctrl.SelectTarget((index+1)%3);ctrl.AdhereTape();ctrl.DetachTape();
            ctrl.AdhereAtHit(other,angle);ctrl.AdhereAt(other.point);ctrl.AdhereAtUV((index+1)%3,0.5f,0.5f);ctrl.StartAutoDemo();blockedRequests+=8;
        }
        Require(state.Equals(Read(ctrl,"state"))&&ReferenceEquals(target,Read(ctrl,"target"))&&index==ctrl.selectedIndex,"Busy input changed target/state");
        Require(timer==(float)Read(ctrl,"timer")&&progress==(float)Read(ctrl,"progress")&&position==ctrl.transform.position,"Busy input restarted/moved strip");
        var after=ctrl.GetComponent<MeshFilter>().sharedMesh.vertices;
        for(int i=0;i<before.Length;i++)Require(before[i]==after[i],"Busy input changed geometry");
    }
    static void CheckContact(TapeDemoController ctrl,Collider collider,Vector3 normal,string label)
    {
        Mesh mesh=ctrl.GetComponent<MeshFilter>().sharedMesh;Vector3[] vertices=mesh.vertices;int[] tris=mesh.triangles;
        int grid=(TapeStripMesh.SegLength+1)*(TapeStripMesh.SegWidth+1);float min=100f;
        for(int i=0;i<tris.Length;i+=3)
        {
            int a=tris[i],b=tris[i+1],c=tris[i+2];if(a<grid||a>=grid*2||b<grid||b>=grid*2||c<grid||c>=grid*2)continue;
            // Interior and edge samples on final world triangles, independent of surface solver lattice.
            for(int j=0;j<4;j++)
            {
                Vector3 local=j==0?(vertices[a]+vertices[b]+vertices[c])/3f:j==1?(vertices[a]+vertices[b])*0.5f:j==2?(vertices[b]+vertices[c])*0.5f:(vertices[c]+vertices[a])*0.5f;
                Vector3 p=ctrl.transform.TransformPoint(local);RaycastHit hit;
                if(collider is MeshCollider)normal=(p-collider.bounds.center).normalized;
                Require(collider.Raycast(new Ray(p+normal*2f,-normal),out hit,4f),"Contact projection missed: "+label);
                min=Mathf.Min(min,Vector3.Dot(p-hit.point,normal));
            }
        }
        Require(min>=-0.0001f,"Residual penetration: "+label+" "+min);geometryChecks++;
    }
    [MenuItem("Tape/导出三类物体验收截图")]
    public static void RenderVisuals()
    {
        if(EditorApplication.isPlaying){Debug.LogError("请退出 Play 后导出截图");return;}
        Scene original=SceneManager.GetActiveScene(),scene=default(Scene);
        string clonePath="Assets/__TapeVisual_"+Guid.NewGuid().ToString("N")+".unity";
        Mesh mesh=null;TapeMaterialSwitcher switcher=null;RenderTexture rt=null;
        try
        {
            Require(AssetDatabase.CopyAsset("Assets/Scenes/main.unity",clonePath),"Scene copy failed");
            scene=EditorSceneManager.OpenScene(clonePath,OpenSceneMode.Additive);SceneManager.SetActiveScene(scene);
            var ctrl=Find<TapeDemoController>(scene);switcher=ctrl.GetComponent<TapeMaterialSwitcher>();
            Camera camera=Find<Camera>(scene);ctrl.viewCamera=camera;
            Vector3 initialPosition=camera.transform.position;Quaternion initialRotation=camera.transform.rotation;
            Call(switcher,"Awake");Call(ctrl,"Awake");mesh=ctrl.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            GameObject fill=new GameObject("ValidationFill");SceneManager.MoveGameObjectToScene(fill,scene);
            Light light=fill.AddComponent<Light>();light.type=LightType.Directional;light.intensity=0.7f;
            camera.nearClipPlane=0.01f;camera.fieldOfView=42f;
            rt=new RenderTexture(1100,800,24);camera.targetTexture=rt;
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Validation/acceptance-visuals"));Directory.CreateDirectory(dir);
            Transform[] roots={ctrl.cubeSurface,ctrl.sphereSurface,ctrl.meshSurface};
            for(int target=0;target<3;target++)
            {
                string name=target==0?"cube":target==1?"sphere":"irregular";
                // Isolate each validation target so neighbouring objects cannot occlude the strip.
                for(int r=0;r<roots.Length;r++) foreach(Renderer renderer in roots[r].GetComponentsInChildren<Renderer>()) renderer.enabled=r==target;
                Collider collider=roots[target].GetComponentInChildren<Collider>();
                camera.transform.SetPositionAndRotation(initialPosition,initialRotation);
                RaycastHit hit;float angle;
                Require(FindPlacement(ctrl,collider,target,out hit,out angle),"No visual placement: "+name);
                for(int material=0;material<3;material++)
                {
                    switcher.SetIndex(material);
                    if(material==0)ctrl.AdhereAtHit(hit,angle);else ctrl.AdhereTape();
                    Require(ctrl.IsAnimating,"Visual adhesion failed: "+name);
                    Bounds b=collider.bounds;
                    Vector3 side=Vector3.Cross(hit.normal,Vector3.up).normalized;
                    camera.transform.position=b.center+hit.normal*(b.extents.magnitude*2.5f)+side*(b.extents.magnitude*0.9f)+Vector3.up*(b.extents.magnitude*0.4f);
                    camera.transform.LookAt(b.center);
                    light.transform.rotation=Quaternion.LookRotation(-hit.normal+Vector3.right*0.2f-Vector3.up*0.3f);
                    for(int f=0;f<40;f++)
                    {
                        Frame(ctrl,0.02f);
                        if(material==0 && (f==9||f==19))SaveFrame(camera,rt,Path.Combine(dir,name+"-adhere-"+(f==9?"25":"50")+".png"));
                    }
                    if(ctrl.IsAnimating)Frame(ctrl,0.02f);
                    SaveFrame(camera,rt,Path.Combine(dir,name+"-material-"+material+".png"));
                    ctrl.DetachTape();
                    for(int f=0;f<40;f++)
                    {
                        Frame(ctrl,0.02f);
                        if(material==0&&(f==9||f==24))SaveFrame(camera,rt,Path.Combine(dir,name+"-peel-"+(f==9?"25":"63")+".png"));
                    }
                    if(ctrl.IsAnimating)Frame(ctrl,0.02f);Advance(ctrl,0.7f);
                }
            }
            File.WriteAllText(Path.Combine(dir,"README.txt"),"Real main-scene assets; focused validation camera and supplementary fill light. 9 final material images + 6 adhesion frames + 6 peeling frames. UI interaction is checked separately in acceptance-report.txt.\n");
            Debug.Log("PASS acceptance visual export: 21 images");
        }
        finally
        {
            if(rt!=null){RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(rt);}
            if(switcher!=null){var material=Read(switcher,"current") as Material;if(material!=null)UnityEngine.Object.DestroyImmediate(material);}
            if(original.IsValid())SceneManager.SetActiveScene(original);
            if(scene.IsValid())EditorSceneManager.CloseScene(scene,true);
            AssetDatabase.DeleteAsset(clonePath);
            if(mesh!=null)UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
    static void SaveFrame(Camera camera,RenderTexture rt,string path)
    {
        camera.Render();RenderTexture previous=RenderTexture.active;RenderTexture.active=rt;
        Texture2D image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try{image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
        finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
    }
}
